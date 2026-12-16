using System.Runtime.InteropServices;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;
using NavaidProbe;

namespace MFDConnect.SimConnect.Acquisition;

// Runs on the existing native owner. The ABI below was verified against MSFS 2024 x64
// during the Windows probe. Packet sizes/types/coordinates remain validated by Scan.
internal sealed class NavaidAcquisition(TimeProvider clock,IMapNavigationFeed feed)
{
    private readonly Scan scan=new(Abi.Parse("19 20 28 29 19 20 80 44 40"),true,900000000);
    private const uint VorDef=900000001,NdbDef=900000002;
    private readonly Queue<uint> sentOrder=new();
    private readonly HashSet<uint> sent=new();
    private Dictionary<Key,Station>? previous;
    private int epoch=-1;
    private bool active,defined,failed;
    private long next,deadline,nextPublish,revalidate;
    private int lastPublished=-1;
    private string stage="idle";
    private long Ms(Reception now)=>(long)clock.GetElapsedTime(0,now.Tick).TotalMilliseconds;

    internal void Reset(int generation)
    {
        _=generation;
        scan.Stop(); previous=null; active=false; next=0; revalidate=0; lastPublished=-1;
        epoch=feed.DemandEpoch;
        feed.PostNavigation(null,false,epoch);
        NavaidTrace.Write($"reset generation={generation} epoch={epoch} demand={feed.IsRequested}");
    }

    private void Remember(uint packet)
    {
        if (sent.Add(packet)) sentOrder.Enqueue(packet);
        while (sentOrder.Count>2048) sent.Remove(sentOrder.Dequeue());
    }

    private void Fail()
    {
        failed=true; scan.Stop(); previous=null; active=false;
        feed.PostNavigation(null,false,epoch);
    }

    internal bool Fault(uint packet,uint code)
    {
        if (!sent.Contains(packet)) return false;
        NavaidTrace.Write($"facility exception code={code} send={packet} stage={stage}");
        System.Diagnostics.Trace.TraceWarning("NAVAID SimConnect facility error {0}",code);
        Fail(); return true;
    }

    private void Define(ISimConnectTransport api)
    {
        foreach (var f in new[]{"OPEN VOR","VOR_LATITUDE","VOR_LONGITUDE","FREQUENCY","TYPE","IS_NAV",
            "IS_DME","IS_TACAN","TACAN_LATITUDE","TACAN_LONGITUDE","CLOSE VOR"})
            Remember(api.FacilityDefinition(VorDef,f));
        foreach (var f in new[]{"OPEN NDB","LATITUDE","LONGITUDE","FREQUENCY","CLOSE NDB"})
            Remember(api.FacilityDefinition(NdbDef,f));
        defined=true;
    }

    internal void Receive(ReadOnlySpan<byte> packet,Reception now)
    {
        if (!active || failed || !feed.IsRequested || feed.DemandEpoch!=epoch) return;
        try
        {
            if (NavaidTrace.Enabled && packet.Length>=28)
            {
                uint kind=System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(packet[8..]);
                if (kind is 19 or 20)
                    NavaidTrace.Write($"list rx kind={kind} bytes={packet.Length} count={System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(packet[16..])}");
            }
            scan.Receive(packet,now.Generation,Ms(now));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or
            InvalidDataException or OverflowException)
        {
            NavaidTrace.Write($"packet rejected type={ex.GetType().Name}");
            System.Diagnostics.Trace.TraceWarning("NAVAID packet rejected: {0}",ex.GetType().Name);
            Fail();
        }
    }

    internal void Tick(ISimConnectTransport api,Reception now)
    {
        if (epoch!=feed.DemandEpoch || (!feed.IsRequested && active)) Reset(now.Generation);
        if (!feed.IsRequested || failed) return;
        long ms=Ms(now);
        try
        {
            if (!active)
            {
                if (ms<next) return;
                stage="define";
                if (!defined) Define(api);
                if (ms>=revalidate) { previous=null; revalidate=ms+600000; }
                var ids=scan.Start(now.Generation,ms,previous);
                active=true; deadline=ms+180000; nextPublish=ms; lastPublished=-1;
                stage="list";
                NavaidTrace.Write($"scan start generation={now.Generation} epoch={epoch} reused={previous?.Count??0}");
                Remember(api.FacilityList(3,ids.Vor));
                Remember(api.FacilityList(2,ids.Ndb));
            }
            if (scan.Tick(ms) is { } work)
            {
                stage="detail";
                Remember(api.FacilityDetail(work.Key.Kind=='V'?VorDef:NdbDef,work.Id,
                    work.Key.Ident,work.Key.Region,(byte)work.Key.Kind));
            }
            bool final=scan.Done || ms>=deadline;
            if (final || ms>=nextPublish)
            {
                nextPublish=ms+1000;
                var features=scan.Cache.Values.Select(s=>s.ToRuntimeFeature(now.Utc))
                    .OfType<MapNavigationFeature>().ToArray();
                if (final || (features.Length>0 && features.Length!=lastPublished))
                {
                    bool partial=!scan.Done || scan.CompleteLists!=2 || scan.Invalid!=0 ||
                        scan.Timeouts!=0 || features.Length!=scan.Cache.Count ||
                        scan.Cache.Values.Any(s=>s.Matching==null || s.HasTacan);
                    if (features.Length>0) feed.PostNavigation(features,partial,epoch);
                    else if (final)
                        feed.PostNavigation(scan.Status=="EMPTY"?[]:null,false,epoch);
                    lastPublished=features.Length;
                }
            }
            if (!final) return;
            NavaidTrace.Write($"scan end status={scan.Status} lists={scan.CompleteLists} stations={scan.Cache.Count} details={scan.Details} invalid={scan.Invalid} timeout={scan.Timeouts} late={scan.Late}");
            previous=scan.CompleteLists==2 && scan.Invalid==0 ?
                new Dictionary<Key,Station>(scan.Cache) : null;
            scan.Stop(); active=false; next=ms+20000;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or
            ArgumentException or NotSupportedException or EntryPointNotFoundException or IOException)
        {
            // Optional facility API must not take down motion/engine telemetry.
            NavaidTrace.Write($"optional acquisition error stage={stage} type={ex.GetType().Name} hr=0x{ex.HResult:X8}");
            System.Diagnostics.Trace.TraceWarning("NAVAID optional acquisition unavailable: {0}",ex.GetType().Name);
            Fail();
        }
    }
}
