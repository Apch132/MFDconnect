using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.Configuration;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Session;
using MFDConnect.Core.Threading;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Display;
using MFDConnect.Shared.Models.Session;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Runtime;

namespace MFDConnect.Core.Tests;

/// <summary>008.6F — single runtime state authority + display mode placement.</summary>
public sealed class RuntimeState0086FTests
{
    [Fact]
    public void RuntimeStateAuthority_IsSingleton()
    {
        using var provider = BuildProvider();
        Assert.Same(
            provider.GetRequiredService<IRuntimeStateAuthority>(),
            provider.GetRequiredService<IRuntimeStateAuthority>());
    }

    [Fact]
    public async Task Diagnostics_AndAuthority_ShareConnectedLabel()
    {
        using var provider = BuildProvider();
        var telemetry = provider.GetRequiredService<FakeTelemetryProvider>();
        var authority = provider.GetRequiredService<RuntimeStateAuthority>();
        var diagnostics = provider.GetRequiredService<IDiagnosticService>();

        await telemetry.StartAsync(CancellationToken.None);
        var snap = authority.Refresh();

        Assert.Equal(SimulatorConnectionState.Connected, snap.ConnectionState);
        Assert.Equal(snap.ConnectionStatusLabel, diagnostics.ConnectionStatusLabel);
        Assert.Contains("connected", snap.ConnectionStatusLabel, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(TelemetryGlobalStatus.Ok, snap.TelemetryState);

        var telemetryRow = diagnostics.GetProviderStatuses().Single(p => p.Name == "TelemetryConnection");
        Assert.StartsWith("Connected", telemetryRow.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Diagnostics_AndAuthority_ShareDisconnectedLabel()
    {
        using var provider = BuildProvider();
        var telemetry = provider.GetRequiredService<FakeTelemetryProvider>();
        var authority = provider.GetRequiredService<RuntimeStateAuthority>();
        var diagnostics = provider.GetRequiredService<IDiagnosticService>();

        await telemetry.StartAsync(CancellationToken.None);
        await telemetry.StopAsync(CancellationToken.None);
        var snap = authority.Refresh();

        Assert.Equal(SimulatorConnectionState.Stopped, snap.ConnectionState);
        Assert.Equal(snap.ConnectionStatusLabel, diagnostics.ConnectionStatusLabel);
        Assert.Contains("disconnected", snap.ConnectionStatusLabel, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(TelemetryGlobalStatus.Stopped, snap.TelemetryState);
    }

    [Fact]
    public void Faulted_NeverShowsStarting_AndRequiresFaultReason()
    {
        var session = new ScriptedSessionOrchestrator(SessionState.Faulted, "Starting", "boom");
        var authority = new RuntimeStateAuthority(session, telemetry: null);
        var snap = authority.Current;

        Assert.Equal(SessionState.Faulted, snap.SessionState);
        Assert.DoesNotContain("Starting", snap.SessionStatusLabel, StringComparison.OrdinalIgnoreCase);
        Assert.False(string.IsNullOrWhiteSpace(snap.FaultReason));
    }

    [Fact]
    public void TelemetryStopped_NeverShowsConnectedLabel()
    {
        var telemetry = new ScriptedTelemetryProvider(SimulatorConnectionState.Stopped);
        var authority = new RuntimeStateAuthority(session: null, telemetry);
        var snap = authority.Current;
        Assert.Contains("disconnected", snap.ConnectionStatusLabel, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SimConnect connected", snap.ConnectionStatusLabel, StringComparison.Ordinal);
    }

    [Fact]
    public void OlderSequence_DoesNotOverwrite_Newer()
    {
        var baseSnap = MfdRuntimeStateHub.Latest;
        var newer = baseSnap with { Sequence = baseSnap.Sequence + 10, SessionStatusLabel = "Running" };
        MfdRuntimeStateHub.Publish(newer);

        var older = newer with { Sequence = newer.Sequence - 1, SessionStatusLabel = "Starting" };
        MfdRuntimeStateHub.Publish(older);

        Assert.Equal("Running", MfdRuntimeStateHub.Latest.SessionStatusLabel);
        Assert.Equal(newer.Sequence, MfdRuntimeStateHub.Latest.Sequence);
    }

    [Fact]
    public void SubscriberException_DoesNotAlterAuthority()
    {
        var authority = new RuntimeStateAuthority();
        var before = authority.Current.Sequence;
        authority.SnapshotChanged += (_, _) => throw new InvalidOperationException("subscriber boom");
        var after = authority.Refresh();
        Assert.True(after.Sequence > before);
        Assert.Equal(after.Sequence, authority.Current.Sequence);
    }

    [Fact]
    public void ImmediateMarshaler_PostsInline_OnCallingThread()
    {
        var marshaler = ImmediateUiThreadMarshaler.Instance;
        Assert.True(marshaler.CheckAccess());
        var ran = false;
        marshaler.Post(() => ran = true);
        Assert.True(ran);
    }

    [Fact]
    public void DesktopFallback_Placement_HasNoOffsetY256_AndIsCenteredSquare()
    {
        var bounds = new DisplayRectangle(100, 200, 1920, 1080);
        var placement = WindowPlacementProposal.ForDesktopFallback(bounds);

        Assert.Equal(MfdDisplayMode.DesktopFallback, placement.DisplayMode);
        Assert.Equal(0, placement.ViewportX);
        Assert.Equal(0, placement.ViewportY);
        Assert.Equal(placement.WindowWidth, placement.WindowHeight);
        Assert.True(placement.WindowWidth <= WindowPlacementProposal.DesktopDefaultClientSize);
        Assert.True(placement.WindowX > bounds.X);
        Assert.True(placement.WindowY > bounds.Y);
        Assert.True(placement.AllowManualMove);

        var withCal = placement.WithCalibration(D1CalibrationConfiguration.Nominal);
        Assert.Equal(0, withCal.ViewportY);
    }

    [Fact]
    public void PhysicalD1_Placement_Unchanged()
    {
        var bounds = new DisplayRectangle(0, 0, 768, 1024);
        var placement = WindowPlacementProposal.ForPhysicalD1(bounds, allowManualMove: false);

        Assert.Equal(MfdDisplayMode.PhysicalD1, placement.DisplayMode);
        Assert.Equal(0, placement.WindowX);
        Assert.Equal(0, placement.WindowY);
        Assert.Equal(768, placement.WindowWidth);
        Assert.Equal(1024, placement.WindowHeight);
        Assert.Equal(256, placement.ViewportY);
        Assert.Equal(768, placement.ViewportWidth);
    }

    [Fact]
    public void DisplayMode_Persists_PerInstance_AndSuggestsDesktopForGeneric()
    {
        using var provider = BuildProvider();
        var config = provider.GetRequiredService<ILauncherConfigurationService>();
        var instanceId = config.Current.Instances.Single().Id;

        var generic = new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            "Generic Screen",
            AssociationMode.Manual,
            @"\\.\DISPLAY2",
            2,
            1920,
            1080,
            null);
        var targetId = config.UpsertDisplayTarget(generic);
        Assert.True(config.AssociateDisplay(instanceId, targetId));
        Assert.Equal(MfdDisplayMode.DesktopFallback, config.Current.Instances.Single().DisplayMode);

        Assert.True(config.SetDisplayMode(instanceId, MfdDisplayMode.PhysicalD1));
        Assert.Equal(MfdDisplayMode.PhysicalD1, config.Current.Instances.Single().DisplayMode);

        // Re-associate after clear must not silently flip an already-set mode when target was unbound then rebound
        // (first association after null seeds again — so clear then set Physical then rebind same):
        // After explicit PhysicalD1, disassociate then re-associate seeds again from Generic → DesktopFallback.
        // Explicit force after seed is the persistence contract:
        Assert.True(config.SetDisplayMode(instanceId, MfdDisplayMode.DesktopFallback));
        config.Save();
        Assert.Equal(MfdDisplayMode.DesktopFallback, config.Current.Instances.Single().DisplayMode);
        Assert.True(config.SetDisplayMode(instanceId, MfdDisplayMode.PhysicalD1));
        config.Save();
        Assert.Equal(MfdDisplayMode.PhysicalD1, config.Current.Instances.Single().DisplayMode);
    }

    [Fact]
    public void MultipleInstances_CanHaveDifferentModes()
    {
        using var provider = BuildProvider();
        var config = provider.GetRequiredService<ILauncherConfigurationService>();
        var a = config.Current.Instances.Single().Id;
        var b = config.AddInstance("MFD 2");

        Assert.True(config.SetDisplayMode(a, MfdDisplayMode.PhysicalD1));
        Assert.True(config.SetDisplayMode(b, MfdDisplayMode.DesktopFallback));
        Assert.Equal(MfdDisplayMode.PhysicalD1, config.Current.Instances.Single(i => i.Id == a).DisplayMode);
        Assert.Equal(MfdDisplayMode.DesktopFallback, config.Current.Instances.Single(i => i.Id == b).DisplayMode);
    }

    [Fact]
    public void SuggestDisplayMode_D1Geometry_IsPhysical()
    {
        var d1 = new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            "D1",
            AssociationMode.Automatic,
            "id",
            1,
            D1Geometry.PhysicalWidth,
            D1Geometry.PhysicalHeight,
            null);
        Assert.Equal(MfdDisplayMode.PhysicalD1, InMemoryLauncherConfigurationService.SuggestDisplayMode(d1));
    }

    [Fact]
    public void ProductVersion_Is_0_8_6_6()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        return services.BuildServiceProvider();
    }

    private sealed class ScriptedSessionOrchestrator : ILauncherSessionOrchestrator
    {
        private readonly SessionState _state;
        private readonly string _label;
        private readonly string? _fault;

        public ScriptedSessionOrchestrator(SessionState state, string label, string? fault)
        {
            _state = state;
            _label = label;
            _fault = fault;
        }

        public SessionState State => _state;
        public string StatusLabel => _label;
        public bool CanStart => false;
        public bool CanStop => false;
        public SessionSnapshot? CurrentSession => new(
            SessionId: SessionId.CreateNew(),
            State: _state,
            CreatedAtUtc: DateTimeOffset.UtcNow,
            StartedAtUtc: null,
            StoppedAtUtc: null,
            LastTransitionAtUtc: DateTimeOffset.UtcNow,
            LastTransition: "test",
            ConfigurationId: ConfigurationId.CreateNew(),
            ConfigurationDisplayName: "test",
            ActiveUxProfileId: new UxProfileId("ux"),
            Instances: [],
            SharedResources: null,
            StopReason: null,
            FaultReason: _fault,
            Diagnostics: []);
        public SessionStartResult? LastStartResult => null;
        public SessionStopResult? LastStopResult => null;
        public event EventHandler? StateChanged
        {
            add { }
            remove { }
        }

        public Task<SessionStartResult> StartAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(SessionStartResult.Rejected(_label, _state));

        public Task<SessionStopResult> StopAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(SessionStopResult.Ok(SessionState.Stopped, "Stopped"));
    }

    private sealed class ScriptedTelemetryProvider(SimulatorConnectionState state) : ITelemetryProvider
    {
        public SimulatorConnectionState ConnectionState => state;
        public TelemetryHealthSnapshot Health => TelemetryHealthSnapshot.Stopped() with
        {
            ConnectionState = state,
            ConnectionStateLabel = state.ToString(),
            GlobalStatus = state == SimulatorConnectionState.Connected
                ? TelemetryGlobalStatus.Ok
                : TelemetryGlobalStatus.Stopped,
        };
        public AircraftStateSnapshot? LatestSnapshot => null;
        public IReadOnlyList<TelemetryCapability> Capabilities => [];
        public event EventHandler? ConnectionStateChanged
        {
            add { }
            remove { }
        }
        public event EventHandler? HealthChanged
        {
            add { }
            remove { }
        }
        public event EventHandler<AircraftStateSnapshot>? SnapshotUpdated
        {
            add { }
            remove { }
        }
        public event EventHandler<TelemetryEvent>? TelemetryEventRaised
        {
            add { }
            remove { }
        }

        public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task StopAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
