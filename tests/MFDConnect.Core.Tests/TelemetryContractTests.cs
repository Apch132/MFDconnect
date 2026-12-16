using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Tests;

public sealed class TelemetryContractTests
{
    [Fact]
    public void SimulatorConnectionState_HasFrozenMembers()
    {
        var names = Enum.GetNames<SimulatorConnectionState>();
        Assert.Equal(
            [
                "Stopped",
                "Starting",
                "WaitingForSimulator",
                "Connecting",
                "Connected",
                "Degraded",
                "Reconnecting",
                "Stopping",
                "Faulted",
            ],
            names);
    }

    [Fact]
    public void CompatibilityKind_HasFrozenMembers()
    {
        Assert.Equal(
            ["Supported", "Partial", "ReadOnly", "Unavailable", "NotImplemented"],
            Enum.GetNames<CompatibilityKind>());
    }

    [Fact]
    public void TelemetryValueQuality_DistinguishesAbsenceAndFreshness()
    {
        Assert.Equal(
            ["NeverReceived", "Current", "Stale", "Unavailable", "Unsupported", "NotImplemented"],
            Enum.GetNames<TelemetryValueQuality>());
    }

    [Fact]
    public void TelemetryValue_NeverReceived_HasNoUsableValue()
    {
        var cell = TelemetryValue<double>.NeverReceived();

        Assert.Equal(TelemetryValueQuality.NeverReceived, cell.Quality);
        Assert.False(cell.HasValue);
        Assert.Null(cell.ReceivedAtUtc);
    }

    [Fact]
    public void TelemetryValue_CurrentZero_IsUsableAndNotAmbiguousSentinel()
    {
        var at = DateTimeOffset.Parse("2026-07-20T00:00:00Z");
        var cell = TelemetryValue<double>.Current(0.0, at);

        Assert.True(cell.HasValue);
        Assert.Equal(0.0, cell.Value);
        Assert.Equal(TelemetryValueQuality.Current, cell.Quality);
        Assert.Equal(at, cell.ReceivedAtUtc);
    }

    [Fact]
    public void TelemetryValue_StaleUnavailableUnsupportedNotImplemented_AreDistinct()
    {
        var at = DateTimeOffset.UtcNow;
        var stale = TelemetryValue<int>.Stale(42, at);
        var unavailable = TelemetryValue<int>.Unavailable(at);
        var unsupported = TelemetryValue<int>.Unsupported();
        var notImplemented = TelemetryValue<int>.NotImplemented();

        Assert.True(stale.HasValue);
        Assert.Equal(42, stale.Value);
        Assert.False(unavailable.HasValue);
        Assert.False(unsupported.HasValue);
        Assert.False(notImplemented.HasValue);
        Assert.NotEqual(unavailable.Quality, unsupported.Quality);
        Assert.NotEqual(unsupported.Quality, notImplemented.Quality);
    }

    [Fact]
    public void TelemetryValue_StructuralEquality()
    {
        var at = DateTimeOffset.Parse("2026-07-20T01:00:00Z");
        var a = TelemetryValue<string>.Current("A320", at);
        var b = TelemetryValue<string>.Current("A320", at);
        var c = TelemetryValue<string>.Current("B738", at);

        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
    }

    [Fact]
    public void AircraftStateSnapshot_IsImmutableRecordWithMetadataSequence()
    {
        var at = DateTimeOffset.UtcNow;
        var snapshot = CreateMinimalSnapshot(sequence: 7, at);
        var copy = snapshot with { Metadata = snapshot.Metadata with { Sequence = 8 } };

        Assert.Equal(7, snapshot.Metadata.Sequence);
        Assert.Equal(8, copy.Metadata.Sequence);
        Assert.NotEqual(snapshot, copy);
    }

    [Fact]
    public void TelemetryHealthSnapshot_Stopped_HasBoundedDefaults()
    {
        var health = TelemetryHealthSnapshot.Stopped();

        Assert.Equal(SimulatorConnectionState.Stopped, health.ConnectionState);
        Assert.Equal(TelemetryGlobalStatus.Stopped, health.GlobalStatus);
        Assert.Equal(0, health.ReconnectCount);
        Assert.Null(health.LastError);
        Assert.Empty(health.DegradedReasons);
        Assert.Equal(0, health.RetryAttempt);
        Assert.Null(health.CurrentBackoff);
        Assert.Null(health.NextRetryUtc);
        Assert.Null(health.DegradedSinceUtc);
        Assert.Null(health.DegradedDuration);
        Assert.Null(health.LastTransitionUtc);
        Assert.Null(health.LastTransitionLabel);
    }

    [Fact]
    public void TelemetryCapability_And_Event_AreRecords()
    {
        var capability = new TelemetryCapability(
            "kernel.position",
            CompatibilityKind.Supported,
            TelemetryCategory.PositionOrientation,
            "Position");
        var evt = new TelemetryEvent(1, DateTimeOffset.UtcNow, TelemetryEventKind.AircraftLoaded, "C172");

        Assert.Equal(CompatibilityKind.Supported, capability.Compatibility);
        Assert.Equal(TelemetryEventKind.AircraftLoaded, evt.Kind);
        Assert.Equal(capability, capability with { });
    }

    [Fact]
    public void SimulatorCommandResult_Unsupported_IsNotSuccess()
    {
        var result = SimulatorCommandResult.Unsupported("demo.cmd");

        Assert.False(result.Succeeded);
        Assert.Equal(SimulatorCommandOutcome.Unsupported, result.Outcome);
        Assert.Equal("demo.cmd", result.CommandId);
    }

    [Fact]
    public void SimulatorCommandOutcome_HasFrozenMembers()
    {
        Assert.Equal(
            ["Accepted", "Rejected", "Unsupported", "Cancelled", "Failed"],
            Enum.GetNames<SimulatorCommandOutcome>());
    }

    [Fact]
    public void SharedContracts_ExposeTelemetrySurfaces_WithoutSdkTypes()
    {
        Assert.True(typeof(ITelemetryProvider).IsInterface);
        Assert.True(typeof(ISimulatorCommandPort).IsInterface);

        var shared = typeof(ITelemetryProvider).Assembly;
        foreach (var name in shared.GetReferencedAssemblies().Select(a => a.Name))
        {
            Assert.False(
                name is not null && name.Contains("SimConnect", StringComparison.OrdinalIgnoreCase),
                $"Shared must not reference SDK assembly: {name}");
            Assert.DoesNotContain("Microsoft.FlightSimulator", name, StringComparison.OrdinalIgnoreCase);
        }

        foreach (var type in shared.GetExportedTypes().Where(t => t.Namespace?.Contains("Telemetry", StringComparison.Ordinal) == true))
        {
            Assert.DoesNotContain("SimConnect", type.Name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("SimConnect", type.FullName, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void ITelemetryProvider_Surface_MatchesFrozenContract()
    {
        var type = typeof(ITelemetryProvider);
        Assert.NotNull(type.GetProperty(nameof(ITelemetryProvider.ConnectionState)));
        Assert.NotNull(type.GetProperty(nameof(ITelemetryProvider.Health)));
        Assert.NotNull(type.GetProperty(nameof(ITelemetryProvider.LatestSnapshot)));
        Assert.NotNull(type.GetProperty(nameof(ITelemetryProvider.Capabilities)));
        Assert.NotNull(type.GetEvent(nameof(ITelemetryProvider.ConnectionStateChanged)));
        Assert.NotNull(type.GetEvent(nameof(ITelemetryProvider.HealthChanged)));
        Assert.NotNull(type.GetEvent(nameof(ITelemetryProvider.SnapshotUpdated)));
        Assert.NotNull(type.GetEvent(nameof(ITelemetryProvider.TelemetryEventRaised)));
        Assert.NotNull(type.GetMethod(nameof(ITelemetryProvider.StartAsync)));
        Assert.NotNull(type.GetMethod(nameof(ITelemetryProvider.StopAsync)));
    }

    private static AircraftStateSnapshot CreateMinimalSnapshot(long sequence, DateTimeOffset at)
    {
        var never = TelemetryValue<double>.NeverReceived();
        var neverInt = TelemetryValue<int>.NeverReceived();
        var neverBool = TelemetryValue<bool>.NeverReceived();
        var neverString = TelemetryValue<string>.NeverReceived();
        var neverTime = TelemetryValue<DateTimeOffset>.NeverReceived();
        var neverSurface = TelemetryValue<AircraftSurfaceState>.NeverReceived();

        return new AircraftStateSnapshot(
            Metadata: new TelemetrySnapshotMetadata(sequence, at, SourceTimestampUtc: null, SourcePublishHz: null),
            Session: new SimulatorSessionIdentity(neverString, neverString, neverString, neverBool),
            Time: new SimulatorTimeData(neverTime, neverTime),
            Position: new AircraftPositionOrientation(never, never, never, never, never, never, never),
            Speeds: new AircraftSpeeds(never, never, never, never),
            Altitude: new AircraftAltitude(never, never, never),
            Environment: new AircraftEnvironment(never, never, never, never),
            FlightPhase: new AircraftFlightPhase(neverSurface),
            Engines: new AircraftEnginesGeneric(neverInt, []),
            FlightControls: new AircraftFlightControlsGeneric(never, never, never, never),
            Navigation: new AircraftBasicNavigation(neverString, never, neverString));
    }
}
