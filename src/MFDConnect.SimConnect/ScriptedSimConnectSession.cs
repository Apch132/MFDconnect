namespace MFDConnect.SimConnect;

/// <summary>Deterministic session for unit tests — no MSFS, no native SimConnect.</summary>
internal sealed class ScriptedSimConnectSession : ISimConnectSession
{
    private readonly Func<CancellationToken, Task<bool>>? _connect;
    private readonly Func<CancellationToken, Task<SimConnectAircraftSample?>>? _read;
    private int _disposed;
    private bool _connected;

    public ScriptedSimConnectSession(
        Func<CancellationToken, Task<bool>>? connect = null,
        Func<CancellationToken, Task<SimConnectAircraftSample?>>? read = null)
    {
        _connect = connect;
        _read = read;
    }

    public bool FailNextConnect { get; set; }

    public Exception? ConnectException { get; set; }

    public Exception? ReadException { get; set; }

    public TimeSpan? ConnectDelay { get; set; }

    public bool IsConnected => _connected;

    public event EventHandler? Disconnected;

    public event EventHandler<string>? TransportError;

    public Queue<SimConnectAircraftSample> Samples { get; } = new();

    public Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        if (_connect is not null)
        {
            return ConnectCoreAsync(cancellationToken);
        }

        if (ConnectDelay is { } delay)
        {
            return ConnectWithDelayAsync(delay, cancellationToken);
        }

        if (ConnectException is not null)
        {
            var ex = ConnectException;
            ConnectException = null;
            return Task.FromException(ex);
        }

        if (FailNextConnect)
        {
            FailNextConnect = false;
            return Task.FromException(new InvalidOperationException("SimConnect endpoint unavailable (scripted)."));
        }

        _connected = true;
        return Task.CompletedTask;
    }

    public Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var was = _connected;
        _connected = false;
        if (was)
        {
            Disconnected?.Invoke(this, EventArgs.Empty);
        }

        return Task.CompletedTask;
    }

    public Task<SimConnectAircraftSample?> TryReadSampleAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        if (!_connected)
        {
            return Task.FromResult<SimConnectAircraftSample?>(null);
        }

        if (ReadException is not null)
        {
            var ex = ReadException;
            ReadException = null;
            TransportError?.Invoke(this, ex.Message);
            return Task.FromException<SimConnectAircraftSample?>(ex);
        }

        if (_read is not null)
        {
            return _read(cancellationToken);
        }

        if (Samples.Count > 0)
        {
            return Task.FromResult<SimConnectAircraftSample?>(Samples.Dequeue());
        }

        return Task.FromResult<SimConnectAircraftSample?>(CreateDefaultSample());
    }

    public void SimulateDisconnect()
    {
        if (!_connected)
        {
            return;
        }

        _connected = false;
        Disconnected?.Invoke(this, EventArgs.Empty);
    }

    public void RaiseTransportError(string message) =>
        TransportError?.Invoke(this, message);

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return ValueTask.CompletedTask;
        }

        _connected = false;
        return ValueTask.CompletedTask;
    }

    private async Task ConnectCoreAsync(CancellationToken cancellationToken)
    {
        var ok = await _connect!(cancellationToken).ConfigureAwait(false);
        _connected = ok;
        if (!ok)
        {
            throw new InvalidOperationException("SimConnect endpoint unavailable (scripted).");
        }
    }

    private async Task ConnectWithDelayAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        _connected = true;
    }

    private void ThrowIfDisposed()
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            throw new ObjectDisposedException(nameof(ScriptedSimConnectSession));
        }
    }

    internal static SimConnectAircraftSample CreateDefaultSample(DateTimeOffset? at = null) =>
        new(
            CapturedAtUtc: at ?? DateTimeOffset.UtcNow,
            Title: "Scripted C172",
            AtcId: "N12345",
            LatitudeDegrees: 47.45,
            LongitudeDegrees: -122.3,
            AltitudeFeet: 3000,
            PitchDegrees: 0,
            BankDegrees: 0,
            HeadingTrueDegrees: 90,
            HeadingMagneticDegrees: 75,
            IndicatedAirspeedKnots: 100,
            TrueAirspeedKnots: 105,
            GroundSpeedKnots: 98,
            VerticalSpeedFeetPerMinute: 0,
            IndicatedAltitudeFeet: 3000,
            RadioAltitudeFeet: 2800,
            AmbientTemperatureCelsius: 15,
            SeaLevelPressureMillibars: 1013.25,
            OnGround: false,
            ThrottleNormalized: 0.6,
            ElevatorNormalized: 0,
            AileronNormalized: 0,
            RudderNormalized: 0,
            ElevatorTrimNormalized: 0,
            EngineCount: 1,
            EngineType: 0,
            EngineGroupLabel: "engine-kernel:piston",
            Engines:
            [
                new SimConnectEngineSample(
                    PowerNormalized: 0.55,
                    ThrottleNormalized: 0.6,
                    Combustion: 1.0),
            ],
            LastEngineSimVarFault: null);
}

/// <summary>Factory that throws on Create — covers constructor / factory failures.</summary>
internal sealed class ThrowingSimConnectSessionFactory(Exception exception) : ISimConnectSessionFactory
{
    public ISimConnectSession Create(SimConnectTelemetryOptions options) => throw exception;
}
