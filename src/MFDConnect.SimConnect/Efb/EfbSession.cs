using System.Runtime.InteropServices;
using MFDConnect.Shared.Contracts;

namespace MFDConnect.SimConnect.Efb;

public sealed class EfbSession(IEfbMapSink sink, Action<string> log) : IEfbStatus
{
    private volatile string _summary = "NO SOURCE";
    public string Summary => _summary;
    public void Run(CancellationToken token)
    {
        int delay = 1;
        while (!token.IsCancellationRequested)
        {
            var inbox = new RouteInbox(sink,TimeProvider.System);
            try
            {
                var layout = Abi.Load();
                using var connection = new EfbConnection(log);
                connection.Pump(layout,inbox,token,s => { _summary = s; delay = 1; });
            }
            catch (Exception e)
            {
                _summary = e is FileNotFoundException or DirectoryNotFoundException ? "NO SOURCE · ABI unavailable" : "DISCONNECTED";
                log($"status={Summary} error={e.GetType().Name} hr={e.HResult:X8}");
                if (e is FileNotFoundException or DirectoryNotFoundException or PlatformNotSupportedException) return;
            }
            finally { inbox.Clear("DISCONNECTED"); }
            if (token.WaitHandle.WaitOne(delay*1000)) break;
            delay = Math.Min(30,delay*2);
        }
        _summary = "DISCONNECTED";
    }
}

internal sealed partial class EfbConnection(Action<string> log) : IDisposable
{
    private const string Dll = "SimConnect.dll";
    private nint _handle;
    private readonly Dictionary<uint,string> _sent = [];
    [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_Open(out nint h,string name,nint hwnd,uint msg,nint signal,uint config);
    [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_Close(nint h);
    [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_GetLastSentPacketID(nint h,out uint packet);
    [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_GetNextDispatch(nint h,out nint data,out uint size);
    [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_SubscribeToCommBusEvent(nint h,uint id,string name);
    [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_SubscribeToSystemEvent(nint h,uint id,string name);
    [DllImport(Dll,ExactSpelling=true,CharSet=CharSet.Ansi)]
    static extern int SimConnect_CallCommBusEvent(nint h,string name,uint flags,uint size,byte[] data);

    private void Sent(int hr,string op)
    {
        Marshal.ThrowExceptionForHR(hr);
        Marshal.ThrowExceptionForHR(SimConnect_GetLastSentPacketID(_handle,out var id));
        if (_sent.Count >= 128) _sent.Remove(_sent.Keys.First());
        _sent[id] = op;
    }

    internal void Pump(Abi abi,RouteInbox inbox,CancellationToken cancel,Action<string> report)
    {
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
            throw new PlatformNotSupportedException();
        Marshal.ThrowExceptionForHR(SimConnect_Open(out _handle,"MFDConnect EFB",0,0,0,0));
        Sent(SimConnect_SubscribeToCommBusEvent(_handle,1,"mfd.efb.v1.data"),"subscribe");
        Sent(SimConnect_SubscribeToCommBusEvent(_handle,2,"mfd.efb.v1.changed"),"subscribe");
        string[] events = ["FlightLoaded","AircraftLoaded","SimStop","SimStart"];
        for (int i=0;i<events.Length;i++)
            Sent(SimConnect_SubscribeToSystemEvent(_handle,(uint)i+3,events[i]),events[i]);
        var frames = new BusFrames();
        bool active = true;
        long next = 0, lastChange = -500, lastLog = -30000;
        int reads=0, misses=0, baseline=0;
        bool tryV3=true;
        string? outstanding = null, previous = null;
        var buffer = new byte[65536];
        do
        {
            long now = Environment.TickCount64;
            inbox.Tick();
            for (int i=0;i<128;i++)
            {
                int hr = SimConnect_GetNextDispatch(_handle,out var ptr,out var size);
                if (hr == unchecked((int)0x80004005)) break;
                Marshal.ThrowExceptionForHR(hr);
                if (ptr==0 || size<12 || size>buffer.Length || Marshal.ReadInt32(ptr)!=size)
                    throw new InvalidDataException();
                Marshal.Copy(ptr,buffer,0,(int)size);
                int Word(int offset) => offset+4<=size ? BitConverter.ToInt32(buffer,offset) : throw new InvalidDataException();
                int kind=Word(8);
                if (kind==3) return;
                if (kind==1)
                {
                    uint packet=(uint)Word(16);
                    var op=_sent.GetValueOrDefault(packet,"unknown");
                    log($"exception={Word(12)} packet={packet} op={op}");
                    if (op.StartsWith("facility:") && int.TryParse(op.AsSpan(9),out var failed))
                        inbox.Resolver.Complete(failed,true);
                    if (op=="subscribe") throw new IOException("subscription");
                }
                else if (kind is 4 or 6 && Word(16) is >=3 and <=6)
                {
                    int id=Word(16);
                    if (id>=5) active=id==6;
                    inbox.Clear("NO SOURCE");
                    inbox.Resolver.Reset();
                    outstanding=null;
                    frames=new();
                    next=misses=0;
                    tryV3=true;
                }
                else if (kind==abi.Facility && size>=abi.Payload+16)
                    inbox.Resolver.Item(Word(12),new(BitConverter.ToDouble(buffer,abi.Payload),BitConverter.ToDouble(buffer,abi.Payload+8),
                        size==abi.Payload+24 && double.IsFinite(BitConverter.ToDouble(buffer,abi.Payload+16))
                        ? BitConverter.ToDouble(buffer,abi.Payload+16)/0.3048 : null));
                else if (kind==abi.Conflict) inbox.Resolver.Complete(Word(12),true);
                else if (kind==abi.End && inbox.Resolver.Complete(Word(12))) inbox.Refresh();
                else if (kind==abi.Bus && size>abi.Data)
                {
                    int id=Word(abi.EventId);
                    if (id==2 && now-lastChange>=500)
                    {
                        lastChange=now;
                        next=now+100;
                    }
                    if (id==1 && frames.Push(Word(abi.Index),Word(abi.Total),buffer.AsSpan(abi.Data,(int)size-abi.Data)) is string data)
                        inbox.Accept(data);
                }
            }

            if (active) inbox.Resolver.Dispatch(now,(id,fix)=>
            {
                try { Request(id,fix); }
                catch (Exception ex) when (ex is COMException or EntryPointNotFoundException or ArgumentException)
                {
                    inbox.Resolver.Complete(id,true);
                    log($"facility={id} hr={ex.HResult:X8}");
                }
            });
            if (outstanding!=null && inbox.Pending==null)
            {
                if (inbox.Responses==baseline)
                {
                    misses++;
                    if(tryV3) { tryV3=false; next=now; } // installed v2 module ignores the extended request
                }
                else misses=0;
                if (misses>1) next=now+Math.Min(30000,3000L*misses);
                outstanding=null;
            }
            if (active && now>=next && inbox.Pending==null)
            {
                baseline=inbox.Responses;
                var bytes=RouteInbox.Encode(outstanding=inbox.Begin(),tryV3);
                Sent(SimConnect_CallCommBusEvent(_handle,"mfd.efb.v1.read",2,(uint)bytes.Length,bytes),"read");
                reads++;
                next=now+3000;
            }
            var status=$"{inbox.Status} · v{inbox.Version ?? "?"}{(inbox.Version=="1" ? " UPDATE REQUIRED" : "")}";
            if (previous!=status || now-lastLog>=30000)
            {
                report(status);
                log($"status={status} pending={inbox.Pending!=null} replies={inbox.Responses}/{reads} legs={inbox.Legs} resolved={inbox.Resolved} gaps={inbox.Gaps} age={inbox.Age:F1}");
                previous=status;
                lastLog=now;
            }
            if (misses>=6) return;
        } while (!cancel.WaitHandle.WaitOne(50));
    }
    public void Dispose()
    {
        if (_handle!=0) Marshal.ThrowExceptionForHR(SimConnect_Close(_handle));
    }
}
