using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Text;
using MFDConnect.Shared.Models.Map;

namespace NavaidProbe;

// No default wire schema. Require values from the local x64 header check.
internal record Abi(int Vor,int Ndb,int Data,int End,int VorType,int NdbType,int VorSize,int NdbSize,int Offset)
{
    internal static Abi Parse(string line)
    {
        var n=line.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
        if (n.Length!=9 || n.Take(4).Distinct().Count()!=4 || n.Take(4).Any(x=>x<=12) ||
            n[4]==n[5] || n[6] is <48 or >128 || n[7]!=44 || n[8] is <37 or >40)
            throw new InvalidDataException("Unsupported SDK layout");
        return new(n[0],n[1],n[2],n[3],n[4],n[5],n[6],n[7],n[8]);
    }
}
internal readonly record struct Key(char Kind,string Ident,string Region);
internal record Station(Key Key,double Lat,double Lon,uint ListRaw,uint? DetailRaw=null,string? Classification=null,double? TacanLat=null,double? TacanLon=null,uint Flags=0)
{
    // Candidate Hz interpretation for LOCAL comparison only. Never infer a scale.
    internal string? Candidate(uint raw) => Key.Kind switch
    {
        'V' when raw is >=108000000 and <=117950000 && raw%50000==0 =>
            FormattableString.Invariant($"{raw/1000000m:F2} MHz"),
        'N' when raw is >=190000 and <=1750000 =>
            FormattableString.Invariant($"{raw/1000m:0.###} kHz"),
        _ => null
    };

    internal string? Matching => Classification=="TACAN" ? null :
        DetailRaw is uint d && (ListRaw==0 || ListRaw==d) ? Candidate(d) : null;
    // The raw station frequency has not been proven to encode the TACAN channel.
    internal bool HasTacan => Classification is "TACAN" or "VORTAC";
    // Standard VHF/DME channel pairing. MSFS-specific TACAN interpretation has not yet been validated.
    internal static string? PairedChannel(uint hz)
    {
        if (hz is <108000000 or >117950000 || hz%50000!=0) return null;
        uint step=(hz-108000000)/50000;
        uint channel=17+step/2+(step>=86?10u:0u);
        return FormattableString.Invariant($"{channel}{(step%2==0?'X':'Y')}");
    }
    internal string? ChannelCandidate => HasTacan && DetailRaw is uint d &&
        (ListRaw==0 || ListRaw==d) ? PairedChannel(d) : null;

    internal MapNavigationFeature? ToRuntimeFeature(DateTimeOffset now)
    {
        if (DetailRaw==null || (Key.Kind=='V' && Classification==null)) return null;
        var kind=Key.Kind=='N' ? MapNavigationAidKind.Ndb : Classification switch
        {
            "VOR" => MapNavigationAidKind.Vor,
            "VOR/DME" => MapNavigationAidKind.VorDme,
            "TACAN" => MapNavigationAidKind.Tacan,
            "VORTAC" => MapNavigationAidKind.Vortac,
            _ => MapNavigationAidKind.Generic
        };
        if (kind==MapNavigationAidKind.Generic) return null;
        double lat=kind==MapNavigationAidKind.Tacan ? TacanLat??double.NaN : Lat;
        double lon=kind==MapNavigationAidKind.Tacan ? TacanLon??double.NaN : Lon;
        if (!(Math.Abs(lat)<=90 && Math.Abs(lon)<=180) || (lat==0 && lon==0)) return null;
        string type=Key.Kind=='N'?"NDB":Classification!;
        string name=$"{Key.Ident} {type}";
        if (Matching is string frequency) name+="\n"+frequency;
        if (HasTacan) name+="\n"+(ChannelCandidate is string channel ? $"CH {channel}?" : "CH N/A");
        var props=ImmutableDictionary<string,string>.Empty.Add("name",name).Add("ident",Key.Ident)
            .Add("region",Key.Region).Add("type",type);
        if (ChannelCandidate is string candidate) props=props.Add("channelCandidate",candidate);
        return new($"NAV:{Key.Kind}:{Key.Region}:{Key.Ident}",kind,"Point",[[lon,lat]],props,now);
    }

    // Preview only. Caller must independently verify units before requesting the label.
    internal MapNavigationFeature Preview(bool verified)
    {
        var type=Key.Kind=='V' ? "VOR" : "NDB";
        string name=$"{Key.Ident} {type}";
        if (verified && Matching is string frequency) name+="\n"+frequency;
        return new($"{type}:{Key.Region}:{Key.Ident}",Key.Kind=='V'?MapNavigationAidKind.Vor:MapNavigationAidKind.Ndb,
            "Point",[[Lon,Lat]],ImmutableDictionary<string,string>.Empty.Add("name",name));
    }
}

internal sealed class Scan(Abi abi,bool extended=false,uint initialRequestId=1000)
{
    private sealed class ListState(char kind)
    {
        internal readonly char Kind=kind;
        internal readonly Dictionary<Key,Station> Rows=[];
        internal readonly HashSet<uint> Parts=[];
        internal uint Total;
        internal int Count;
    }
    private sealed class Pending(Station station,long start,int attempt)
    {
        internal readonly Station Row=station;
        internal readonly long Start=start;
        internal readonly int Attempt=attempt;
        internal uint? Value;
        internal string? Classification;
        internal double? TacanLat,TacanLon;
        internal bool Invalid;
    }
    private readonly Dictionary<uint,ListState> lists=[];
    private readonly Dictionary<uint,Pending> active=[];
    private readonly Queue<(Station Row,int Attempt)> queue=[];
    internal readonly Dictionary<Key,Station> Cache=[];
    private uint nextId=initialRequestId;
    private IReadOnlyDictionary<Key,Station>? previous;
    internal int CompleteLists => complete;
    private int generation,complete;
    private long started,nextSend;
    internal int Invalid,Timeouts,Late,Details,Excluded,Duplicates;
    internal long MaxDelay,MaxListDelay;
    internal int InFlight=>active.Count;
    internal bool Done=>lists.Count==0 && active.Count==0 && queue.Count==0;
    internal string Status=>!Done?"LOADING":complete==0?"UNAVAILABLE":
        complete!=2 || Invalid!=0 || Cache.Values.Any(x=>x.Matching==null)?"PARTIAL":
        Cache.Count==0?"EMPTY":"CANDIDATES";

    internal void Stop()
    {
        lists.Clear(); active.Clear(); queue.Clear(); Cache.Clear(); previous=null;
        complete=Invalid=Timeouts=Late=Details=Excluded=Duplicates=0;
        MaxDelay=MaxListDelay=0;
    }
    internal (uint Vor,uint Ndb) Start(int epoch,long now,IReadOnlyDictionary<Key,Station>? reuse=null)
    {
        Stop();
        generation=epoch; started=nextSend=now; previous=reuse;
        uint v=++nextId,n=++nextId;
        lists.Add(v,new('V')); lists.Add(n,new('N'));
        return (v,n);
    }
    internal (uint Id,Key Key)? Tick(long now)
    {
        if (lists.Count>0 && now-started>=5000) { Timeouts+=lists.Count; lists.Clear(); }
        foreach (var (id,p) in active.ToArray())
        {
            if (now-p.Start<3000) continue;
            active.Remove(id); Timeouts++;
            if (p.Attempt==0) queue.Enqueue((p.Row,1));
        }
        if (active.Count>=4 || now<nextSend || !queue.TryDequeue(out var work)) return null;
        nextSend=now+250;
        active.Add(++nextId,new(work.Row,now,work.Attempt));
        return (nextId,work.Row.Key);
    }
    private static uint U(ReadOnlySpan<byte> b,int i)=>BinaryPrimitives.ReadUInt32LittleEndian(b[i..]);
    private static double F(ReadOnlySpan<byte> b,int i)=>BinaryPrimitives.ReadDoubleLittleEndian(b[i..]);
    private static string? Code(ReadOnlySpan<byte> b)
    {
        int n=b.IndexOf((byte)0);
        if (n<=0) return null;
        string s=Encoding.ASCII.GetString(b[..n]);
        return s.All(char.IsAsciiLetterOrDigit)?s:null;
    }

    internal void Receive(ReadOnlySpan<byte> b,int epoch,long now)
    {
        if (epoch!=generation || b.Length<16) { Late++; return; }
        uint kind=U(b,8),id=U(b,12);
        if (kind!=abi.Vor && kind!=abi.Ndb && kind!=abi.Data && kind!=abi.End) return;
        if (lists.TryGetValue(id,out var list))
        {
            if (now-started>=5000) { Late++; return; }
            if (U(b,0)!=b.Length || !Append(list,b,kind))
            {
                Invalid++; lists.Remove(id); return;
            }
            if (list.Parts.Count!=list.Total) return;
            lists.Remove(id); complete++; MaxListDelay=Math.Max(MaxListDelay,now-started);
            foreach (var row in list.Rows.Values)
            {
                // Reuse only detail-validated metadata for a station still present in the new list.
                // Changed coordinates, flags, frequency or an unknown value trigger a new detail.
                if (previous!=null && previous.TryGetValue(row.Key,out var old) &&
                    old.Lat==row.Lat && old.Lon==row.Lon && old.Flags==row.Flags &&
                    old.ListRaw==row.ListRaw && old.ListRaw!=0 && old.DetailRaw==row.ListRaw &&
                    (row.Key.Kind=='N' || old.Classification!=null) &&
                    (old.Matching!=null || old.ChannelCandidate!=null))
                    Cache.Add(row.Key,old);
                else
                {
                    Cache.Add(row.Key,row);
                    queue.Enqueue((row,0));
                }
            }
            return;
        }
        if (!active.TryGetValue(id,out var p) || now-p.Start>=3000) { Late++; return; }
        bool vor=p.Row.Key.Kind=='V';
        if (kind==abi.End)
        {
            active.Remove(id);
            if (p.Invalid || p.Value==null || b.Length!=16 || U(b,0)!=16) { Invalid++; return; }
            Details++; MaxDelay=Math.Max(MaxDelay,now-p.Start);
            if (p.Classification=="EXCLUDED")
            {
                Cache.Remove(p.Row.Key); Excluded++; return;
            }
            Cache[p.Row.Key]=p.Row with {DetailRaw=p.Value,Classification=p.Classification,
                TacanLat=p.TacanLat,TacanLon=p.TacanLon};
            return;
        }
        if (kind!=abi.Data || U(b,0)!=b.Length || p.Value!=null ||
            b.Length!=abi.Offset+(vor?(extended?52:28):20) || U(b,24)!=(vor?abi.VorType:abi.NdbType) || b[28]!=0)
        { p.Invalid=true; return; }
        var data=b[abi.Offset..];
        p.Value=U(data,16);
        bool Near(double lat,double lon) =>
            Math.Abs(lat-p.Row.Lat)<=0.001 && Math.Abs(lon-p.Row.Lon)<=0.001;
        if (!vor || !extended)
        {
            if (!Near(F(data,0),F(data,8)) ||
                (vor && (U(data,20) is <1 or >3 || U(data,24)!=1))) p.Invalid=true;
            return;
        }
        // Extended VOR details: legacy fields, IS_DME, IS_TACAN, TACAN_LATITUDE/LONGITUDE.
        uint type=U(data,20),nav=U(data,24),dme=U(data,28),tacan=U(data,32);
        if (type>5 || nav>1 || dme>1 || tacan>1) { p.Invalid=true; return; }
        if (type is 4 or 5 || (nav==0 && tacan==0))
        {
            p.Classification="EXCLUDED"; return;
        }
        if (nav==1 && (type is <1 or >3 || !Near(F(data,0),F(data,8))))
        { p.Invalid=true; return; }
        if (tacan==1)
        {
            double lat=F(data,36),lon=F(data,44);
            if (!(Math.Abs(lat)<=90 && Math.Abs(lon)<=180) || (lat==0 && lon==0) ||
                (nav==0 && !Near(lat,lon)))
            { p.Invalid=true; return; }
            p.TacanLat=lat; p.TacanLon=lon;
        }
        p.Classification=tacan==1 ? (nav==1?"VORTAC":"TACAN") :
            dme==1?"VOR/DME":"VOR";
    }

    private bool Append(ListState s,ReadOnlySpan<byte> b,uint kind)
    {
        bool vor=s.Kind=='V';
        if (kind!=(vor?abi.Vor:abi.Ndb) || b.Length<28) return false;
        int stride=vor?abi.VorSize:abi.NdbSize;
        uint count=U(b,16),index=U(b,20),total=U(b,24);
        if (total is 0 or >16 || index>=total || (s.Total!=0 && s.Total!=total) ||
            count>256-s.Count || (b.Length!=28+count*stride && b.Length!=28+(count+1)*stride) || !s.Parts.Add(index) ||
            (count==0 && total!=1)) return false;
        s.Total=total; s.Count+=(int)count;
        for (int i=0;i<count;i++)
        {
            var r=b.Slice(28+i*stride,stride);
            var ident=Code(r[..9]); var region=Code(r[9..12]);
            double lat=F(r,12),lon=F(r,20);
            if (ident==null || region==null || !(Math.Abs(lat)<=90 && Math.Abs(lon)<=180))
            { Invalid++; continue; }
            if (vor && (extended ? (U(r,44)&6)!=0 : (U(r,44)&7)!=1)) { Excluded++; continue; }
            var key=new Key(s.Kind,ident,region);
            var row=new Station(key,lat,lon,U(r,40),Flags:vor?U(r,44):0);
            if (!s.Rows.TryAdd(key,row))
            {
                if (s.Rows[key]!=row) return false;
                Duplicates++;
            }
        }
        return true;
    }
}
