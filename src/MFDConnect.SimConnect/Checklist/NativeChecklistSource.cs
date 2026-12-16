using System.Runtime.InteropServices;
using System.Text;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Checklist;
using MFDConnect.Shared.Models.Session;
using MFDConnect.SimConnect.Efb;

namespace MFDConnect.SimConnect.Checklist;

/// <summary>Experimental, independent, demand-started native handle. All engine writes are marshaled to UI.</summary>
public sealed class NativeChecklistSource : INativeChecklistSource, IDisposable
{
    private readonly ILauncherSessionOrchestrator _owner;
    private readonly IChecklistEngine _engine;
    private readonly IUiThreadMarshaler _ui;
    private readonly IRuntimeDiagnosticLog _log;
    private readonly object _gate=new();
    private CancellationTokenSource? _active;
    private Task _worker=Task.CompletedTask;
    private int _generation;
    private bool _disposed;
    private readonly HashSet<object> _requesters=new(ReferenceEqualityComparer.Instance);
    private sealed record CheckCommand(string Token,string Group,int Page,int Step,bool Value);
    private CheckCommand? _command;
    private bool _commandTaken;
    private volatile string _status="N/A";
    public string Status=>_status;

    public NativeChecklistSource(ILauncherSessionOrchestrator owner,IChecklistEngine engine,
        IUiThreadMarshaler ui,IRuntimeDiagnosticLog log)
    { _owner=owner;_engine=engine;_ui=ui;_log=log;_owner.StateChanged+=Changed; }

    public void Request(object requester)
    {
        lock(_gate)
        {
            if(_disposed) return;
            _requesters.Add(requester);
            StartLocked();
        }
    }
    public void Release(object requester)
    { lock(_gate) _requesters.Remove(requester); }
    private bool Demanded() { lock(_gate) return _requesters.Count>0; }

    public bool SetCurrentStepChecked(bool? value=null)
    {
        lock(_gate)
        {
            var definition=_engine.SelectedDefinition;
            var session=_engine.Session;
            var catalog=_engine.Catalog;
            if(_disposed||_active is null||_requesters.Count==0||_command!=null||
                catalog.Version!="2"||catalog.NativeToken is null||definition is null||session is null||
                session.ActiveStepIndex<0||session.ActiveStepIndex>=definition.Steps.Count)return false;
            var step=definition.Steps[session.ActiveStepIndex];
            if(step.NativeChecked is null||step.NativeSkipped)return false;
            bool desired=value??!step.NativeChecked.Value;
            if(desired==step.NativeChecked.Value)return false;
            var parts=definition.Id.Split(':');
            if(parts.Length!=3||parts[0]!="msfs"||parts[1].Length is <1 or >64||
                parts[1].Any(c=>!(c is >= 'A' and <= 'Z' or '_'))||
                !int.TryParse(parts[2],out int page)||page<0||!int.TryParse(step.Id,out int row)||row<0)return false;
            _command=new(catalog.NativeToken,parts[1],page,row,desired);
            _commandTaken=false;_status="WAIT MSFS";
            return true;
        }
    }
    private CheckCommand? Take(int generation)
    {
        lock(_gate)
        {
            if(_disposed||generation!=_generation||_commandTaken)return null;
            _commandTaken=true;
            if(_command is null){_commandTaken=false;return null;}
            return _command;
        }
    }
    private void Changed(object? sender,EventArgs args)
    {
        lock(_gate)
        {
            if(_disposed) return;
            if(_owner.State==SessionState.Running){StartLocked();return;}
            _requesters.Clear();
            CancelLocked();
            Publish(_generation,Empty("N/A"));
        }
    }
    private void StartLocked()
    {
        if(_requesters.Count==0||_active!=null||_owner.State!=SessionState.Running) return;
        var cts=_active=new CancellationTokenSource();
        int generation=++_generation;
        Publish(generation,Empty("LOADING"));
        _worker=_worker.ContinueWith(_=>
        {
            try {Run(generation,cts.Token);}
            finally
            {
                lock(_gate)
                {
                    if(_active==cts) _active=null;
                    cts.Dispose();
                }
            }
        },CancellationToken.None,TaskContinuationOptions.None,TaskScheduler.Default);
    }
    private void CancelLocked()
    { ++_generation;_active?.Cancel();_active=null;_command=null;_commandTaken=false; }

    private static ChecklistCatalog Empty(string source)=>new("msfs.native","MSFS native",source,[]);
    private void Publish(int generation,ChecklistCatalog catalog,string? status=null,bool clearCommand=false)
    {
        _ui.Post(()=>
        {
            lock(_gate)
            {
                if(_disposed||generation!=_generation) return;
                if(clearCommand||catalog.Definitions.Count==0){_command=null;_commandTaken=false;}
                _status=_command is not null ? "WAIT MSFS" : status??catalog.SourceLabel;
                // Do not reset manual progress repeatedly while waiting on an unavailable source.
                if(catalog.Definitions.Count==0&&_engine.Catalog.Definitions.Count==0&&
                    _engine.Catalog.SourceLabel==catalog.SourceLabel) return;
                if(catalog.Version=="2"&&catalog.Definitions.Count>0)_engine.ApplyNativeSnapshot(catalog);
                else _engine.LoadCatalog(catalog);
            }
        });
    }
    private void Run(int generation,CancellationToken cancel)
    {
        while(!cancel.IsCancellationRequested)
        {
            try
            {
                using var connection=new ChecklistConnection();
                connection.Run(cancel,(catalog,status,clear)=>Publish(generation,catalog,status,clear),
                    ()=>Take(generation),Demanded,message=>_log.Append("CHK","Info",message));
            }
            catch(Exception e)
            {
                _log.Append("CHK","Warning",$"transport={e.GetType().Name} hr={e.HResult:X8}");
                if(e is PlatformNotSupportedException or DllNotFoundException or EntryPointNotFoundException)
                { Publish(generation,Empty("N/A"));return; }
            }
            if(cancel.IsCancellationRequested) break;
            Publish(generation,Empty("N/A"));
            if(cancel.WaitHandle.WaitOne(5000)) break;
        }
    }
    public void Dispose()
    {
        lock(_gate)
        {
            if(_disposed)return;
            _disposed=true;_owner.StateChanged-=Changed;CancelLocked();
        }
    }
    private sealed class ChecklistConnection : IDisposable
    {
        private const string Dll="SimConnect.dll";
        // SDK layout verified by live x64 receiver: 43 28 20 24 32 1.
        private const int BusKind=43, EventOffset=28, IndexOffset=20, TotalOffset=24, DataOffset=32;
        private const uint BroadcastToJs=1;
        private nint _handle;
        [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_Open(out nint h,string name,nint hwnd,uint msg,nint signal,uint config);
        [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_Close(nint h);
        [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_GetNextDispatch(nint h,out nint data,out uint size);
        [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_SubscribeToCommBusEvent(nint h,uint id,string name);
        [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_SubscribeToSystemEvent(nint h,uint id,string name);
        [DllImport(Dll,ExactSpelling=true,CharSet=CharSet.Ansi)]
        static extern int SimConnect_CallCommBusEvent(nint h,string name,uint flags,uint size,byte[] data);

        internal void Run(CancellationToken cancel,Action<ChecklistCatalog,string,bool> publish,
            Func<CheckCommand?> take,Func<bool> demanded,Action<string> log)
        {
            if(!OperatingSystem.IsWindows()||RuntimeInformation.ProcessArchitecture!=Architecture.X64)
                throw new PlatformNotSupportedException();
            Marshal.ThrowExceptionForHR(SimConnect_Open(out _handle,"MFDConnect CHK",0,0,0,0));
            Marshal.ThrowExceptionForHR(SimConnect_SubscribeToCommBusEvent(_handle,1,"mfd.chk.v2.data"));
            Marshal.ThrowExceptionForHR(SimConnect_SubscribeToCommBusEvent(_handle,2,"mfd.chk.v2.changed"));
            string[] events=["FlightLoaded","AircraftLoaded","SimStop","SimStart"];
            for(int i=0;i<events.Length;i++)
                Marshal.ThrowExceptionForHR(SimConnect_SubscribeToSystemEvent(_handle,(uint)i+3,events[i]));
            var inbox=new ChecklistInbox();
            var frames=new BusFrames();
            var buffer=new byte[65536];
            bool active=true,loaded=false,reset=true,dirty=false;
            string? token=null;
            CheckCommand? sent=null;
            int misses=0;
            long next=Environment.TickCount64+1000,deadline=0,lastSend=0;
            void Retry(long now)
            {
                inbox.Clear();frames=new();loaded=false;token=null;sent=null;misses=Math.Min(15,misses+1);
                next=now+Math.Min(30000,2000L*misses);
                publish(Empty("N/A"),"N/A",true);
            }
            while(!cancel.IsCancellationRequested)
            {
                long now=Environment.TickCount64;
                for(int i=0;i<128;i++)
                {
                    int hr=SimConnect_GetNextDispatch(_handle,out var ptr,out var size);
                    if(hr==unchecked((int)0x80004005))break;
                    Marshal.ThrowExceptionForHR(hr);
                    if(ptr==0||size<12||size>buffer.Length||Marshal.ReadInt32(ptr)!=size)
                        throw new InvalidDataException("CHK packet");
                    Marshal.Copy(ptr,buffer,0,(int)size);
                    int Word(int offset)=>offset+4<=size?BitConverter.ToInt32(buffer,offset):throw new InvalidDataException("CHK offset");
                    int kind=Word(8);
                    if(kind==3)return;
                    if(kind==1){log($"exception={Word(12)}");throw new IOException("CHK native exception");}
                    if(kind is 4 or 6 && Word(16) is >=3 and <=6)
                    {
                        int id=Word(16);
                        if(id>=5)active=id==6;
                        inbox.Clear();frames=new();loaded=false;misses=0;next=now+1500;
                        reset=true;dirty=false;token=null;sent=null;
                        publish(Empty(active?"LOADING":"N/A"),active?"LOADING":"N/A",true);
                        continue;
                    }
                    if(kind!=BusKind||size<=DataOffset)continue;
                    if(Word(EventOffset)==2){dirty=true;continue;}
                    if(Word(EventOffset)!=1||inbox.Pending is null)continue;
                    var frame=frames.Push(Word(IndexOffset),Word(TotalOffset),buffer.AsSpan(DataOffset,(int)size-DataOffset));
                    if(frame is null)continue;
                    try
                    {
                        var catalog=inbox.Accept(frame);
                        if(catalog is null)continue;
                        if(catalog.Version!="2")throw new InvalidDataException("CHK version");
                        bool first=!loaded;
                        loaded=catalog.Definitions.Count>0;
                        if(loaded)
                        {
                            misses=0;token=catalog.NativeToken;reset=false;next=now+5000;
                            string status=sent is null?"SYNC":catalog.NativeCommandStatus=="NONE"?"NOT CONFIRMED":catalog.NativeCommandStatus;
                            publish(catalog,status,sent is not null);
                            if(first||sent is not null)log($"pages={catalog.Definitions.Count} checkpoints={catalog.Definitions.Sum(d=>d.Steps.Count)} status={status}");
                            if(sent is not null)
                            {
                                string id=$"msfs:{sent.Group}:{sent.Page}";
                                var observed=catalog.Definitions.FirstOrDefault(d=>d.Id==id)?.Steps.FirstOrDefault(r=>r.Id==sent.Step.ToString(System.Globalization.CultureInfo.InvariantCulture))?.NativeChecked;
                                log($"write page={sent.Page} step={sent.Step} desired={sent.Value} observed={observed?.ToString()??"UNKNOWN"} status={status}");
                            }
                            sent=null;
                        }
                        else Retry(now);
                    }
                    catch(Exception ex) when(ex is System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException or FormatException or InvalidDataException)
                    {log($"rejected={ex.GetType().Name}");Retry(now);}
                }
                if(inbox.Pending!=null&&now>=deadline){log("read timeout");Retry(now);}
                if(active&&inbox.Pending==null&&demanded()&&now-lastSend>=1000)
                {
                    var command=loaded?take():null;
                    if(command is not null||now>=next||loaded&&dirty)
                    {
                        string nonce=inbox.Begin();
                        // Never send a stale command to a replacement catalogue. Refresh instead.
                        sent=command;
                        bool write=command is not null&&command.Token==token;
                        string request=write
                            ? $"{nonce}|{command!.Token}|{command.Group}|{command.Page}|{command.Step}|{(command.Value?1:0)}"
                            : nonce+(reset?"|reset":"");
                        if(command is not null&&!write)log("stale command discarded");
                        var bytes=Encoding.ASCII.GetBytes(request+"\0");
                        frames=new();dirty=false;
                        Marshal.ThrowExceptionForHR(SimConnect_CallCommBusEvent(_handle,"mfd.chk.v2.read",BroadcastToJs,(uint)bytes.Length,bytes));
                        lastSend=now;deadline=now+12000;
                    }
                }
                if(cancel.WaitHandle.WaitOne(50))break;
            }
        }
        public void Dispose(){if(_handle!=0)SimConnect_Close(_handle);}
    }
}
