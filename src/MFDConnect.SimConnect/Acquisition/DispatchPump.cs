using MFDConnect.Shared.Models.Telemetry;
using System.Buffers.Binary;

namespace MFDConnect.SimConnect.Acquisition;

internal readonly record struct Reception(int Generation, long Tick, DateTimeOffset Utc);

// On the native owner only: wait for a new position observation and sample it at
// most once per 175 ms. Rearming requires fresh coordinates and skips the old cadence.
internal struct AirportPositionSampler(TimeProvider time)
{
    private long _since, _version, _afterVersion;
    private long? _last;

    internal void Rearm(NativeAcquisition? native, Reception now)
    {
        _since = now.Tick;
        _version = _afterVersion = native?.AirportPositionVersion ?? 0;
        _last = null;
    }

    internal bool TryRead(NativeAcquisition native, Reception now, out double lat, out double lon)
    {
        lat = lon = double.NaN;
        long version = native.AirportPositionVersion;
        if (version == _version || _last is { } last &&
            time.GetElapsedTime(last, now.Tick) < TimeSpan.FromMilliseconds(175))
            return false;
        _version = version;
        if (!native.TryAirportPosition(now, _since, out lat, out lon, _afterVersion)) return false;
        _last = now.Tick;
        return true;
    }
}

internal interface IAcquisitionPlan
{
    void Reset(ISimConnectTransport transport, Reception now);
    void Tick(ISimConnectTransport transport, Reception now);
    void Receive(ReadOnlySpan<byte> packet, Reception now);
    void Fault(uint code, uint send, uint index, Reception now);
    void Pause(bool paused, Reception now);
}

// Single writer. No thread-pool continuation or page can access the handle.
// Bound each turn so a full dispatch queue cannot starve lifecycle checks.
internal sealed class DispatchPump(ISimConnectTransport transport, IAcquisitionPlan plan, TimeProvider time,
    string name, int generation, Action<Exception> lost, Action<int,string,string,string?>? log = null, TrafficScan? traffic = null,NavaidAcquisition? navaids=null,AirportAcquisition? airports=null)
{
    internal const uint PauseId = 81001, AircraftId = 81002, SimId = 81003, FlightId = 81004;
    private readonly TaskCompletionSource _opened = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile bool _stopping;
    private int _started;
    private long _messages;
    private volatile bool _paused = true;
    private int _generation = generation;
    private const uint ComEvent=910000002;
    private const string TuneCommand="civil.com1.standby.hz";
    private sealed record Radio(uint Hertz,int Generation,long Queued,CancellationToken Token,
        TaskCompletionSource<SimulatorCommandResult> Done);
    private Radio? _radio;
    private bool _radioMapped;
    private uint _mapPacket,_radioPacket;
    private long _radioSent;
    private Radio? _inFlight;
    internal Task<SimulatorCommandResult> Tune(uint hz,CancellationToken token)
    {
        if(token.IsCancellationRequested || !Connected || _stopping || _paused)
            return Task.FromResult(SimulatorCommandResult.Rejected(TuneCommand,"Simulator not ready"));
        var cmd=new Radio(hz,Generation,time.GetTimestamp(),token,new(TaskCreationOptions.RunContinuationsAsynchronously));
        if(Interlocked.CompareExchange(ref _radio,cmd,null)!=null)
            return Task.FromResult(SimulatorCommandResult.Rejected(TuneCommand,"Radio command busy"));
        // Race with shutdown after enqueue: the caller must never wait indefinitely.
        return AwaitTune(cmd);
    }
    private static async Task<SimulatorCommandResult> AwaitTune(Radio cmd)
    {
        try { return await cmd.Done.Task.WaitAsync(TimeSpan.FromSeconds(2),cmd.Token).ConfigureAwait(false); }
        catch(TimeoutException) { return SimulatorCommandResult.Failed(TuneCommand,"Radio confirmation timeout"); }
        catch(OperationCanceledException) { return SimulatorCommandResult.Cancelled(TuneCommand); }
    }
    private void ResetRadio()
    {
        Interlocked.Exchange(ref _radio,null)?.Done.TrySetResult(SimulatorCommandResult.Rejected(TuneCommand,"Session changed"));
        _inFlight?.Done.TrySetResult(SimulatorCommandResult.Rejected(TuneCommand,"Session changed"));
        _inFlight=null;
    }
    private bool RadioFault(uint packet)
    {
        if(packet==0 || packet!=_mapPacket && packet!=_radioPacket) return false;
        if(packet==_mapPacket) _radioMapped=false;
        _inFlight?.Done.TrySetResult(SimulatorCommandResult.Failed(TuneCommand,"Simulator rejected radio event"));
        _inFlight=null;
        return true;
    }
    private void RadioTick(ISimConnectTransport api,Reception now)
    {
        if(_inFlight!=null)
        {
            if(time.GetElapsedTime(_radioSent,now.Tick)<TimeSpan.FromMilliseconds(350)) return;
            _inFlight.Done.TrySetResult(SimulatorCommandResult.Accepted(TuneCommand,"Event sent; check COM1 standby telemetry"));
            _inFlight=null;
        }
        var cmd=Interlocked.Exchange(ref _radio,null);
        if(cmd==null) return;
        if(cmd.Generation!=now.Generation || cmd.Token.IsCancellationRequested || _paused ||
            time.GetElapsedTime(cmd.Queued,now.Tick)>TimeSpan.FromSeconds(1) ||
            cmd.Done.Task.IsCompleted)
        {
            cmd.Done.TrySetResult(SimulatorCommandResult.Cancelled(TuneCommand)); return;
        }
        try
        {
            _inFlight=cmd;
            if(!_radioMapped)
            {
                _mapPacket=api.MapClientEvent(ComEvent,"COM_STBY_RADIO_SET_HZ");
                _radioMapped=true;
            }
            _radioPacket=api.Transmit(ComEvent,cmd.Hertz);
            _radioSent=now.Tick;
        }
        catch(Exception ex) when(ex is System.Runtime.InteropServices.COMException or IOException or
            InvalidOperationException or NotSupportedException or EntryPointNotFoundException)
        {
            cmd.Done.TrySetResult(SimulatorCommandResult.Failed(TuneCommand,"Radio command unavailable"));
            _inFlight=null; _radioMapped=false;
        }
    }
    internal bool Paused => _paused;
    internal long Messages => Interlocked.Read(ref _messages);
    internal bool Connected => _opened.Task.IsCompletedSuccessfully && !_ended.Task.IsCompleted;
    internal int Generation => Volatile.Read(ref _generation);
    internal async Task StartAsync(CancellationToken token)
    {
        if (Interlocked.Exchange(ref _started, 1) != 0) throw new InvalidOperationException("Pump already started");
        new Thread(Run) { IsBackground = true, Name = "MFDConnect SimConnect x64" }.Start();
        try { await _opened.Task.WaitAsync(token).ConfigureAwait(false); }
        catch { await StopAsync().ConfigureAwait(false); throw; }
    }

    internal Task StopAsync()
    {
        _stopping = true;
        return _ended.Task;
    }

    private Reception Now() => new(_generation, time.GetTimestamp(), time.GetUtcNow());
    private static uint Read(ReadOnlySpan<byte> data, int offset) =>
        BinaryPrimitives.ReadUInt32LittleEndian(data[offset..]);

    private void Run()
    {
        Exception? error = null;
        try
        {
            using var api = transport;
            api.Open(name);
            var buffer = new byte[65536];
            bool opened = false, probed = false;
            bool? paused = null, running = null;
            var native = plan as NativeAcquisition;
            var airportPosition = new AirportPositionSampler(time);
            void Invalidate()
            {
                Interlocked.Increment(ref _generation); ResetRadio();
                var now = Now();
                plan.Reset(api, now);
                airportPosition.Rearm(native, now);
                traffic?.Reset(_generation);
                navaids?.Reset(_generation); airports?.Reset();
                if (_paused) plan.Pause(true, Now());
            }
            long last = time.GetTimestamp(), started = last;
            var events = new Dictionary<uint,string>();
            long previousTurn = started;
            while (!_stopping)
            {
                bool empty = false;
                for (int n = 0; n < 128 && !_stopping; n++)
                {
                    int length = api.Next(buffer);
                    if (length == 0) { empty = true; break; }
                    var packet = buffer.AsSpan(0, length);
                    var now = Now();
                    last = now.Tick;
                    probed = false;
                    Interlocked.Increment(ref _messages);
                    switch (Read(packet, 8))
                    {
                        case 2 when !opened:
                            events[api.Event(PauseId, "Pause_EX1")] = "Pause";
                            events[api.Event(AircraftId, "AircraftLoaded")] = "AircraftLoaded";
                            events[api.Event(SimId, "Sim")] = "Sim";
                            events[api.Event(FlightId, "FlightLoaded")] = "FlightLoaded";
                            plan.Reset(api, now);
                            airportPosition.Rearm(native, now);
                            traffic?.Reset(_generation);
                            navaids?.Reset(_generation); airports?.Reset();
                            opened = true;
                            _opened.TrySetResult();
                            break;
                        case 3: throw new EndOfStreamException("SimConnect QUIT");
                        case 1 when length >= 24:
                            var send = Read(packet, 16);
                            if (events.TryGetValue(send, out var evt))
                                throw new IOException($"SimConnect event {evt} rejected: {Read(packet,12)}");
                            if (!RadioFault(send) && airports?.Fault(send,Read(packet,12),now) != true && navaids?.Fault(send,Read(packet,12)) != true && traffic?.Fault(send,Read(packet,12)) != true) plan.Fault(Read(packet,12), send, Read(packet,20), now);
                            break;
                        case 4 when opened && length >= 24:
                            bool wasRunning = running == true;
                            switch (Read(packet,16))
                            {
                                case PauseId: paused = Read(packet,20) != 0; break;
                                case SimId: running = Read(packet,20) != 0; break;
                            }
                            // Both events send an initial value. Never start discovery in the shell.
                            bool blocked = paused != false || running != true;
                            if (_paused != blocked)
                            {
                                _paused = blocked;
                                airportPosition.Rearm(native, now);
                                plan.Pause(blocked, now);
                                if (blocked)
                                {
                                    ResetRadio();
                                    traffic?.Reset(_generation);
                                    navaids?.Reset(_generation); airports?.Reset();
                                }
                            }
                            if (wasRunning && running == false) Invalidate();
                            break;
                        case 6 when opened && length >= 24 && Read(packet,16) is AircraftId or FlightId:
                            Invalidate();
                            break;
                        case 5 or 9 when opened && !_paused: traffic?.Receive(packet, now); break;
                        case 8 when opened && !_paused: plan.Receive(packet, now); break;
                        case AirportAcquisition.AirportList or AirportAcquisition.FacilityConflict when opened && !_paused:
                            airports?.Receive(packet,now); break;
                        case 19 or 20 when opened && !_paused: navaids?.Receive(packet,now); break;
                        case AirportAcquisition.FacilityData or AirportAcquisition.FacilityEnd when opened && !_paused:
                            navaids?.Receive(packet,now); airports?.Receive(packet,now); break;
                    }
                }
                var stamp = Now();
                if (log != null)
                {
                    double turnMs = time.GetElapsedTime(previousTurn, stamp.Tick).TotalMilliseconds;
                    if (turnMs >= 50) log(_generation, "dispatch", "long_turn", FormattableString.Invariant($"ms={turnMs:F3}"));
                    if (!empty && !_stopping) log(_generation, "dispatch", "batch_limit", "128");
                    previousTurn = stamp.Tick;
                }
                if (opened && !_paused) plan.Tick(api, stamp);
                if (opened && !_paused) traffic?.Tick(api, stamp);
                if (opened && !_paused) navaids?.Tick(api,stamp);
                if (opened && !_paused && airports != null)
                {
                    if (native != null && airportPosition.TryRead(native, stamp, out var lat, out var lon))
                        airports.Position(lat, lon);
                    airports.Tick(api,stamp);
                }
                if (opened && !_paused) RadioTick(api,stamp);
                if (opened && (!paused.HasValue || !running.HasValue) &&
                    time.GetElapsedTime(started, stamp.Tick) > TimeSpan.FromSeconds(10))
                    throw new TimeoutException("Missing initial Sim or Pause_EX1 state");
                var silence = time.GetElapsedTime(opened ? last : started, stamp.Tick);
                // Paused simulation has no regular telemetry. Probe only a quiet connection.
                // A system-state reply is transport activity, never a data receipt.
                if (opened && _paused && !probed && silence >= TimeSpan.FromSeconds(3))
                {
                    api.CheckConnection();
                    probed = true;
                }
                if (silence > TimeSpan.FromSeconds(opened ? 10 : 5))
                    throw new TimeoutException(opened ? "SimConnect transport silent" : "No SimConnect OPEN");
                if (empty) Thread.Sleep(1);
            }
        }
        catch (Exception ex) { error = ex; }
        finally
        {
            ResetRadio();
            traffic?.Reset(_generation);
            navaids?.Reset(_generation); airports?.Reset();
            bool notify = _opened.Task.IsCompletedSuccessfully && !_stopping;
            if (error is null) _opened.TrySetCanceled();
            else _opened.TrySetException(error);
            _ended.TrySetResult();
            if (notify && error is not null) lost(error);
        }
    }
}
