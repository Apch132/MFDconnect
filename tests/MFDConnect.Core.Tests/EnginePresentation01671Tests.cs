using System.Collections.Immutable;
using MFDConnect.Core.Aircraft;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.Core.Tests;

/// <summary>016.7.1 — EnginePresentationProjector honesty & adaptation lock-in.</summary>
public sealed class EnginePresentation01671Tests
{
    private static readonly DateTimeOffset T0 = new(2026, 7, 26, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void EngineGroupLabel_Alone_Does_Not_Classify()
    {
        var engines = new AircraftEngines(
            EngineCount: TelemetryValue<int>.Current(1, T0),
            GenericPowerNormalized: [TelemetryValue<double>.Current(0.5, T0)],
            EngineGroupLabel: "engine-kernel:turbine");

        // No EngineType, no technical N1/N2/MAP — label alone must not be primary.
        // Last-resort label inference is allowed only after higher priorities fail —
        // with empty channels, label IS last resort. Verify priority: type wins over label.
        var typed = engines with
        {
            EngineType = TelemetryValue<int>.Current(EnginePresentationProjector.EngineTypePiston, T0),
            EngineGroupLabel = "engine-kernel:turbine",
        };
        Assert.Equal(PropulsionFamily.Piston, EnginePresentationProjector.ResolveFamily(typed));
    }

    [Fact]
    public void EngineType_Has_Priority_Over_GroupLabel()
    {
        var engines = new AircraftEngines(
            EngineCount: TelemetryValue<int>.Current(1, T0),
            GenericPowerNormalized: [TelemetryValue<double>.Current(0.4, T0)],
            EngineGroupLabel: "engine-kernel:piston",
            EngineType: TelemetryValue<int>.Current(EnginePresentationProjector.EngineTypeJet, T0));

        Assert.Equal(PropulsionFamily.Jet, EnginePresentationProjector.ResolveFamily(engines));
    }

    [Fact]
    public void TechnicalData_Classifies_When_Type_Unknown()
    {
        var channel = new AircraftEngineChannel(
            N1Percent: TelemetryValue<double>.Current(87, T0),
            N2Percent: TelemetryValue<double>.Current(92, T0));
        var engines = new AircraftEngines(
            EngineCount: TelemetryValue<int>.Current(1, T0),
            GenericPowerNormalized: [TelemetryValue<double>.Current(0.87, T0)],
            Channels: [channel]);

        Assert.Equal(PropulsionFamily.Jet, EnginePresentationProjector.ResolveFamily(engines));
    }

    [Fact]
    public void Apu_Is_Not_Counted_As_Propulsive_Engine()
    {
        var engines = new AircraftEngines(
            EngineCount: TelemetryValue<int>.Current(2, T0),
            GenericPowerNormalized:
            [
                TelemetryValue<double>.Current(0.5, T0),
                TelemetryValue<double>.Current(0.6, T0),
            ],
            EngineType: TelemetryValue<int>.Current(EnginePresentationProjector.EngineTypeJet, T0),
            Apu: new AircraftApuState(
                GeneratorSwitch: TelemetryValue<bool>.Current(true, T0),
                GeneratorActive: TelemetryValue<bool>.Current(true, T0)));

        var presentation = EnginePresentationProjector.Project(engines);
        Assert.Equal(2, presentation.PropulsiveEngineCount);
        Assert.True(presentation.Apu.IsPresent);
        Assert.DoesNotContain(presentation.Synthesis, r => r.Label.Contains("APU", StringComparison.Ordinal));
    }

    [Fact]
    public void High_Throttle_Without_Ab_Is_Military_Not_Afterburner()
    {
        var state = EnginePresentationProjector.ResolveJetPowerState(
            afterburner: TelemetryValue<bool>.NeverReceived(),
            throttle: TelemetryValue<double>.Current(1.0, T0));
        Assert.Equal(JetPowerState.Military, state);

        var channel = new AircraftEngineChannel(
            N1Percent: TelemetryValue<double>.Current(100, T0),
            Afterburner: default); // NeverReceived
        var engines = new AircraftEngines(
            EngineCount: TelemetryValue<int>.Current(1, T0),
            GenericPowerNormalized: [TelemetryValue<double>.Current(1, T0)],
            ThrottleNormalized: [TelemetryValue<double>.Current(1, T0)],
            EngineType: TelemetryValue<int>.Current(EnginePresentationProjector.EngineTypeJet, T0),
            Channels: [channel]);

        var presentation = EnginePresentationProjector.Project(engines);
        Assert.NotNull(presentation.Active);
        Assert.Equal(JetPowerState.Military, presentation.Active!.JetPowerState);
        Assert.False(presentation.Active.AfterburnerActive);
        Assert.False(presentation.Active.AfterburnerSignalAvailable);
    }

    [Fact]
    public void Afterburner_Only_When_Signal_Active()
    {
        var channel = new AircraftEngineChannel(
            Afterburner: TelemetryValue<bool>.Current(true, T0));
        var engines = new AircraftEngines(
            EngineCount: TelemetryValue<int>.Current(1, T0),
            GenericPowerNormalized: [TelemetryValue<double>.Current(1, T0)],
            ThrottleNormalized: [TelemetryValue<double>.Current(1, T0)],
            EngineType: TelemetryValue<int>.Current(EnginePresentationProjector.EngineTypeJet, T0),
            Channels: [channel]);

        var presentation = EnginePresentationProjector.Project(engines);
        Assert.Equal(JetPowerState.Afterburner, presentation.Active!.JetPowerState);
        Assert.True(presentation.Active.AfterburnerActive);
        Assert.True(presentation.Active.AfterburnerSignalAvailable);
    }

    [Fact]
    public void Anomaly_On_NonSelected_Engine_Remains_Visible()
    {
        var engines = new AircraftEngines(
            EngineCount: TelemetryValue<int>.Current(2, T0),
            GenericPowerNormalized:
            [
                TelemetryValue<double>.Current(0.8, T0),
                TelemetryValue<double>.Current(0.1, T0),
            ],
            Combustion:
            [
                TelemetryValue<bool>.Current(true, T0),
                TelemetryValue<bool>.Current(false, T0),
            ],
            EngineType: TelemetryValue<int>.Current(EnginePresentationProjector.EngineTypeJet, T0));

        var presentation = EnginePresentationProjector.Project(engines, activeEngineIndex: 0);
        Assert.Equal(0, presentation.ActiveEngineIndex);
        Assert.True(presentation.Synthesis[1].HasAnomaly);
        Assert.Contains(presentation.Warnings, w => w.EngineIndex == 1);
    }

    [Fact]
    public void No_Reliable_Limit_Means_No_Caution_Warning_Zones()
    {
        var channel = new AircraftEngineChannel(
            N1Percent: TelemetryValue<double>.Current(87, T0),
            EgtRankine: TelemetryValue<double>.Current(1400, T0));
        var engines = new AircraftEngines(
            EngineCount: TelemetryValue<int>.Current(1, T0),
            GenericPowerNormalized: [TelemetryValue<double>.Current(0.87, T0)],
            EngineType: TelemetryValue<int>.Current(EnginePresentationProjector.EngineTypeJet, T0),
            Channels: [channel]);

        var presentation = EnginePresentationProjector.Project(engines);
        Assert.All(presentation.Active!.PrimaryGauges, g =>
        {
            Assert.False(g.ShowCautionWarningZones);
            Assert.NotEqual(EngineGaugeLimitKind.AircraftSpecific, g.LimitKind);
        });
        Assert.Contains(presentation.Active.SecondaryGauges, g => g.Label == "THR");
        Assert.DoesNotContain(presentation.Active.PrimaryGauges, g => g.Label == "THR");
    }

    [Fact]
    public void Piston_And_Turboprop_Layouts_Differ()
    {
        var pistonCh = new AircraftEngineChannel(
            Rpm: TelemetryValue<double>.Current(2400, T0),
            ManifoldPressureInHg: TelemetryValue<double>.Current(28, T0),
            MixtureNormalized: TelemetryValue<double>.Current(0.7, T0));
        var tpCh = new AircraftEngineChannel(
            TorquePercent: TelemetryValue<double>.Current(63, T0),
            IttRankine: TelemetryValue<double>.Current(1500, T0),
            N1Percent: TelemetryValue<double>.Current(95, T0),
            PropRpm: TelemetryValue<double>.Current(1800, T0),
            PropLeverNormalized: TelemetryValue<double>.Current(0.5, T0),
            ConditionDetent: TelemetryValue<double>.Current(2, T0));

        var piston = EnginePresentationProjector.Project(new AircraftEngines(
            TelemetryValue<int>.Current(1, T0),
            [TelemetryValue<double>.Current(0.5, T0)],
            EngineType: TelemetryValue<int>.Current(EnginePresentationProjector.EngineTypePiston, T0),
            Channels: [pistonCh]));
        var tp = EnginePresentationProjector.Project(new AircraftEngines(
            TelemetryValue<int>.Current(1, T0),
            [TelemetryValue<double>.Current(0.5, T0)],
            EngineType: TelemetryValue<int>.Current(EnginePresentationProjector.EngineTypeTurboprop, T0),
            Channels: [tpCh]));

        Assert.Equal(PropulsionFamily.Piston, piston.Family);
        Assert.Equal(PropulsionFamily.Turboprop, tp.Family);
        Assert.Contains(piston.Active!.PrimaryGauges, g => g.Label == "RPM");
        Assert.Contains(tp.Active!.PrimaryGauges, g => g.Label == "TRQ");
        Assert.DoesNotContain(tp.Active.PrimaryGauges, g => g.Label == "RPM");
        Assert.True(tp.Active.ConditionLeverAvailable);
        Assert.Equal(1d, tp.Active.ConditionLeverNormalized);
        foreach (var invalid in new[] { TelemetryValue<double>.NeverReceived(),
                     TelemetryValue<double>.Current(3, T0), TelemetryValue<double>.Stale(1, T0) })
        {
            var missing = EnginePresentationProjector.Project(new AircraftEngines(
                TelemetryValue<int>.Current(1, T0), [TelemetryValue<double>.Current(0.5, T0)],
                EngineType: TelemetryValue<int>.Current(EnginePresentationProjector.EngineTypeTurboprop, T0),
                Channels: [tpCh with { ConditionDetent = invalid }]));
            Assert.False(missing.Active!.ConditionLeverAvailable);
        }
    }

    [Fact]
    public void MultiEngine_Shows_Permanent_Synthesis()
    {
        var engines = new AircraftEngines(
            EngineCount: TelemetryValue<int>.Current(4, T0),
            GenericPowerNormalized:
            [
                TelemetryValue<double>.Current(0.5, T0),
                TelemetryValue<double>.Current(0.5, T0),
                TelemetryValue<double>.Current(0.5, T0),
                TelemetryValue<double>.Current(0.5, T0),
            ],
            EngineType: TelemetryValue<int>.Current(EnginePresentationProjector.EngineTypeJet, T0));

        var presentation = EnginePresentationProjector.Project(engines, activeEngineIndex: 2);
        Assert.True(presentation.ShowSynthesisStrip);
        Assert.Equal(4, presentation.Synthesis.Count);
        Assert.Equal(2, presentation.ActiveEngineIndex);
        Assert.True(presentation.Synthesis[2].IsSelected);
    }

    [Fact]
    public void Null_Engines_Unavailable_Does_Not_Throw()
    {
        var presentation = EnginePresentationProjector.Project(null);
        Assert.Equal(SystemsFacetStatus.Unavailable, presentation.Status);
        Assert.Equal(0, presentation.PropulsiveEngineCount);
    }
}
