using System.Collections.Immutable;
using System.Reflection;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Tests;

public sealed class AircraftStateContractTests
{
    [Fact]
    public void AircraftStateAvailability_HasFrozenMembers()
    {
        Assert.Equal(
            ["None", "Partial", "Ready", "Unavailable"],
            Enum.GetNames<AircraftStateAvailability>());
        Assert.Equal(0, (int)AircraftStateAvailability.None);
        Assert.Equal(1, (int)AircraftStateAvailability.Partial);
        Assert.Equal(2, (int)AircraftStateAvailability.Ready);
        Assert.Equal(3, (int)AircraftStateAvailability.Unavailable);
    }

    [Fact]
    public void AircraftDegradationLevel_HasFrozenMembers()
    {
        Assert.Equal(
            ["None", "Soft", "Hard"],
            Enum.GetNames<AircraftDegradationLevel>());
        Assert.Equal(0, (int)AircraftDegradationLevel.None);
        Assert.Equal(1, (int)AircraftDegradationLevel.Soft);
        Assert.Equal(2, (int)AircraftDegradationLevel.Hard);
    }

    [Fact]
    public void AircraftState_Complete_IsImmutableRecordWithDeterministicEquality()
    {
        var at = DateTimeOffset.Parse("2026-07-20T12:00:00Z");
        var state = CreateCompleteState(sequence: 11, at);
        var same = CreateCompleteState(sequence: 11, at);
        var mutated = state with { Metadata = state.Metadata with { Sequence = 12 } };

        Assert.Equal(state, same);
        Assert.Equal(state, state with { });
        Assert.NotEqual(state, mutated);
        Assert.Equal(11, state.Metadata.Sequence);
        Assert.Equal(12, mutated.Metadata.Sequence);
        Assert.Equal(AircraftStateAvailability.Ready, state.Meta.Availability);
        Assert.Equal(AircraftDegradationLevel.None, state.Meta.Degradation);
        Assert.True(state.Attitude.PitchDegrees.HasValue);
        Assert.Equal(0.0, state.Attitude.PitchDegrees.Value);
        Assert.True(state.Position.LatitudeDegrees.HasValue);
    }

    [Fact]
    public void AircraftEngines_PowerArray_HasStructuralEqualityAcrossInstances()
    {
        var at = DateTimeOffset.Parse("2026-07-20T12:00:00Z");
        var power = TelemetryValue<double>.Current(0.42, at);
        var left = new AircraftEngines(
            TelemetryValue<int>.Current(1, at),
            ImmutableArray.Create(power));
        var right = new AircraftEngines(
            TelemetryValue<int>.Current(1, at),
            ImmutableArray.Create(power));

        Assert.Equal(left, right);
    }

    [Fact]
    public void AircraftState_Partial_AllowsNeverReceivedFacetsWithoutInventedZeros()
    {
        var at = DateTimeOffset.Parse("2026-07-20T12:30:00Z");
        var never = TelemetryValue<double>.NeverReceived();
        var state = CreatePartialState(at);

        Assert.Equal(AircraftStateAvailability.Partial, state.Meta.Availability);
        Assert.Equal(AircraftDegradationLevel.Soft, state.Meta.Degradation);
        Assert.True(state.Attitude.PitchDegrees.HasValue);
        Assert.False(state.Speeds.IndicatedAirspeedKnots.HasValue);
        Assert.Equal(TelemetryValueQuality.NeverReceived, state.Speeds.IndicatedAirspeedKnots.Quality);
        Assert.Equal(never, state.Navigation.DistanceToWaypointNauticalMiles);
        Assert.False(state.Engines.EngineCount.HasValue);
    }

    [Fact]
    public void AircraftState_Unavailable_KeepsExplicitAggregateAndCellHonesty()
    {
        var at = DateTimeOffset.UtcNow;
        var state = CreateUnavailableSkeleton(at);

        Assert.Equal(AircraftStateAvailability.Unavailable, state.Meta.Availability);
        Assert.Equal(AircraftDegradationLevel.Hard, state.Meta.Degradation);
        Assert.Equal(SimulatorConnectionState.Faulted, state.Meta.ConnectionState);
        Assert.False(state.Identity.Title.HasValue);
        Assert.Equal(TelemetryValueQuality.Unavailable, state.Identity.Title.Quality);
    }

    [Fact]
    public void DomainCells_ReuseTelemetryValue_CurrentZeroIsNotAbsence()
    {
        var at = DateTimeOffset.Parse("2026-07-20T13:00:00Z");
        var zero = TelemetryValue<double>.Current(0.0, at);
        var missing = TelemetryValue<double>.NeverReceived();

        Assert.True(zero.HasValue);
        Assert.False(missing.HasValue);
        Assert.NotEqual(zero.Quality, missing.Quality);
    }

    [Fact]
    public void IAircraftStateService_Surface_MatchesFrozenContract()
    {
        var type = typeof(IAircraftStateService);
        Assert.True(type.IsInterface);

        Assert.NotNull(type.GetProperty(nameof(IAircraftStateService.Current)));
        Assert.Equal(typeof(AircraftState), type.GetProperty(nameof(IAircraftStateService.Current))!.PropertyType);
        Assert.NotNull(type.GetProperty(nameof(IAircraftStateService.Availability)));
        Assert.NotNull(type.GetProperty(nameof(IAircraftStateService.Degradation)));
        Assert.NotNull(type.GetProperty(nameof(IAircraftStateService.ConnectionState)));
        Assert.NotNull(type.GetEvent(nameof(IAircraftStateService.StateChanged)));
        Assert.NotNull(type.GetEvent(nameof(IAircraftStateService.AvailabilityChanged)));
        Assert.NotNull(type.GetEvent(nameof(IAircraftStateService.DegradationChanged)));
        Assert.NotNull(type.GetMethod(nameof(IAircraftStateService.Subscribe)));

        Assert.Null(type.GetMethod("StartAsync"));
        Assert.Null(type.GetMethod("StopAsync"));
    }

    [Fact]
    public void PublicSurface_MatchesArchitecture_WithoutSdkOrUiDependencies()
    {
        var shared = typeof(IAircraftStateService).Assembly;

        Assert.Contains(shared.GetExportedTypes(), t => t == typeof(AircraftState));
        Assert.Contains(shared.GetExportedTypes(), t => t == typeof(AircraftStateAvailability));
        Assert.Contains(shared.GetExportedTypes(), t => t == typeof(AircraftDegradationLevel));
        Assert.Contains(shared.GetExportedTypes(), t => t == typeof(AircraftAttitude));
        Assert.Contains(shared.GetExportedTypes(), t => t == typeof(AircraftPosition));
        Assert.Contains(shared.GetExportedTypes(), t => t == typeof(AircraftStateMeta));
        Assert.Contains(shared.GetExportedTypes(), t => t == typeof(AircraftStateMetadata));
        Assert.Contains(shared.GetExportedTypes(), t => t == typeof(AircraftSpeedGroup));
        Assert.Contains(shared.GetExportedTypes(), t => t == typeof(AircraftAltitudeGroup));
        Assert.Contains(shared.GetExportedTypes(), t => t == typeof(AircraftEnvironmentGroup));
        Assert.Contains(shared.GetExportedTypes(), t => t == typeof(AircraftPhase));

        foreach (var name in shared.GetReferencedAssemblies().Select(a => a.Name))
        {
            Assert.False(
                name is not null && name.Contains("SimConnect", StringComparison.OrdinalIgnoreCase),
                $"Shared must not reference SDK assembly: {name}");
            Assert.DoesNotContain("Microsoft.FlightSimulator", name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Microsoft.UI", name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Microsoft.WindowsAppSDK", name, StringComparison.OrdinalIgnoreCase);
        }

        foreach (var type in shared.GetExportedTypes()
                     .Where(t => t.Namespace?.Contains("AircraftState", StringComparison.Ordinal) == true
                                 || t == typeof(IAircraftStateService)))
        {
            Assert.DoesNotContain("SimConnect", type.Name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("SimConnect", type.FullName, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("ViewModel", type.Name, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void DomainAggregate_IsDistinctFromTelemetryKernelSnapshot()
    {
        Assert.NotEqual(typeof(AircraftState), typeof(AircraftStateSnapshot));
        Assert.Equal("MFDConnect.Shared.Models.AircraftState", typeof(AircraftState).Namespace);
        Assert.Equal("MFDConnect.Shared.Models.Telemetry", typeof(AircraftStateSnapshot).Namespace);

        var domainFacets = typeof(AircraftState).GetConstructors().Single().GetParameters()
            .Select(p => p.Name!)
            .ToArray();

        Assert.Equal(
            [
                "Metadata",
                "Meta",
                "Identity",
                "Time",
                "Attitude",
                "Position",
                "Speeds",
                "Altitude",
                "Environment",
                "FlightPhase",
                "Engines",
                "FlightControls",
                "Navigation",
                "Systems",
            ],
            domainFacets);
    }

    [Fact]
    public void AttitudeAndPosition_AreSplitFacets()
    {
        var attitudeProps = typeof(AircraftAttitude).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(p => p.Name)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();
        var positionProps = typeof(AircraftPosition).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(p => p.Name)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            ["BankDegrees", "HeadingMagneticDegrees", "HeadingTrueDegrees", "PitchDegrees"],
            attitudeProps);
        Assert.Equal(
            ["AltitudeFeet", "LatitudeDegrees", "LongitudeDegrees"],
            positionProps);
    }

    private static AircraftState CreateCompleteState(long sequence, DateTimeOffset at)
    {
        var d = TelemetryValue<double>.Current(0.0, at);
        var i = TelemetryValue<int>.Current(1, at);
        var b = TelemetryValue<bool>.Current(false, at);
        var s = TelemetryValue<string>.Current("C172", at);
        var t = TelemetryValue<DateTimeOffset>.Current(at, at);
        var surface = TelemetryValue<AircraftSurfaceState>.Current(AircraftSurfaceState.OnGround, at);

        return new AircraftState(
            Metadata: new AircraftStateMetadata(sequence, at, at, SourceTimestampUtc: at, SourcePublishHz: 20),
            Meta: new AircraftStateMeta(
                SimulatorConnectionState.Connected,
                AircraftStateAvailability.Ready,
                AircraftDegradationLevel.None),
            Identity: new AircraftIdentity(s, s, s, b),
            Time: new AircraftTime(t, t),
            Attitude: new AircraftAttitude(d, d, d, d),
            Position: new AircraftPosition(d, d, d),
            Speeds: new AircraftSpeedGroup(d, d, d, d),
            Altitude: new AircraftAltitudeGroup(d, d, d),
            Environment: new AircraftEnvironmentGroup(d, d, d, d),
            FlightPhase: new AircraftPhase(surface),
            Engines: new AircraftEngines(i, ImmutableArray.Create(d)),
            FlightControls: new AircraftFlightControls(d, d, d, d),
            Navigation: new AircraftNavigation(s, d, s));
    }

    private static AircraftState CreatePartialState(DateTimeOffset at)
    {
        var never = TelemetryValue<double>.NeverReceived();
        var neverInt = TelemetryValue<int>.NeverReceived();
        var neverBool = TelemetryValue<bool>.NeverReceived();
        var neverString = TelemetryValue<string>.NeverReceived();
        var neverTime = TelemetryValue<DateTimeOffset>.NeverReceived();
        var neverSurface = TelemetryValue<AircraftSurfaceState>.NeverReceived();
        var pitch = TelemetryValue<double>.Current(5.0, at);

        return new AircraftState(
            Metadata: new AircraftStateMetadata(3, at, at, null, 10),
            Meta: new AircraftStateMeta(
                SimulatorConnectionState.Degraded,
                AircraftStateAvailability.Partial,
                AircraftDegradationLevel.Soft),
            Identity: new AircraftIdentity(neverString, neverString, neverString, neverBool),
            Time: new AircraftTime(neverTime, neverTime),
            Attitude: new AircraftAttitude(pitch, never, never, never),
            Position: new AircraftPosition(never, never, never),
            Speeds: new AircraftSpeedGroup(never, never, never, never),
            Altitude: new AircraftAltitudeGroup(never, never, never),
            Environment: new AircraftEnvironmentGroup(never, never, never, never),
            FlightPhase: new AircraftPhase(neverSurface),
            Engines: new AircraftEngines(neverInt, ImmutableArray<TelemetryValue<double>>.Empty),
            FlightControls: new AircraftFlightControls(never, never, never, never),
            Navigation: new AircraftNavigation(neverString, never, neverString));
    }

    private static AircraftState CreateUnavailableSkeleton(DateTimeOffset at)
    {
        var unavailable = TelemetryValue<string>.Unavailable(at);
        var never = TelemetryValue<double>.NeverReceived();
        var neverInt = TelemetryValue<int>.NeverReceived();
        var neverBool = TelemetryValue<bool>.NeverReceived();
        var neverTime = TelemetryValue<DateTimeOffset>.NeverReceived();
        var neverSurface = TelemetryValue<AircraftSurfaceState>.NeverReceived();

        return new AircraftState(
            Metadata: new AircraftStateMetadata(0, at, null, null, null),
            Meta: new AircraftStateMeta(
                SimulatorConnectionState.Faulted,
                AircraftStateAvailability.Unavailable,
                AircraftDegradationLevel.Hard),
            Identity: new AircraftIdentity(unavailable, unavailable, unavailable, neverBool),
            Time: new AircraftTime(neverTime, neverTime),
            Attitude: new AircraftAttitude(never, never, never, never),
            Position: new AircraftPosition(never, never, never),
            Speeds: new AircraftSpeedGroup(never, never, never, never),
            Altitude: new AircraftAltitudeGroup(never, never, never),
            Environment: new AircraftEnvironmentGroup(never, never, never, never),
            FlightPhase: new AircraftPhase(neverSurface),
            Engines: new AircraftEngines(neverInt, ImmutableArray<TelemetryValue<double>>.Empty),
            FlightControls: new AircraftFlightControls(never, never, never, never),
            Navigation: new AircraftNavigation(unavailable, never, unavailable));
    }
}
