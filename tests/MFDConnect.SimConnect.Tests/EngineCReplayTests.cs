using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Models.Telemetry.Raw;
using MFDConnect.SimConnect.Acquisition;
using static MFDConnect.SimConnect.Tests.NativePlanTests;

namespace MFDConnect.SimConnect.Tests;

public sealed class EngineCReplayTests
{
    [Fact]
    public void NativeBlocksCarryOnlyTheSelectedIndexAndPreserveUnknowns()
    {
        var link = new Link();
        var plan = Plan();
        link.Start(plan);
        var now = T with { Tick = TimeProvider.System.GetTimestamp(), Utc = DateTimeOffset.UtcNow };
        foreach (var call in link.Calls.Where(c => c.Period == WirePeriod.Once).ToArray())
            plan.Receive(call.Packet(call.Fields.Contains("NUMBER OF ENGINES") ? 4 : 1), now);
        link.Flush(plan);
        foreach (var call in link.Calls.Where(c => c.Period != WirePeriod.Once))
        {
            var packet = call.Packet(0);
            for (int i = 0; i < call.Fields.Count; i++)
            {
                double value = call.Fields[i] switch
                {
                    "ENG ON FIRE:3" or "ENG FAILED:2" or "GENERAL ENG FAILED:4" => 1,
                    "PROP BETA:1" => .35,
                    "ROTOR RPM:0" => 350,
                    "ROTOR RPM:1" => 1777,
                    "GENERAL ENG FUEL PRESSURE:2" => 22,
                    _ => 0
                };
                BitConverter.TryWriteBytes(packet.AsSpan(40 + i * 8), value);
            }
            plan.Receive(packet, now);
        }
        var session = new SimConnectNetSession(new SimConnectTelemetryOptions());
        var sample = session.Project(plan)!;
        Assert.Equal(4, sample.Engines!.Count);
        var frame = SimConnectRawFrameBuilder.ToFrame(1, sample, "MSFS");
        var raw = frame.EngineDetailChannels!;
        Assert.True(raw[2].Fire.Value);
        Assert.False(raw[1].Fire.Value);
        Assert.True(raw[1].EngineFailed.Value);
        Assert.True(raw[3].GeneralFailed.Value);
        Assert.Equal(.35, raw[0].BladeAngle.Value);
        Assert.Equal(22, raw[1].FuelPressure.Value);
        Assert.Equal(350, raw[0].MainRotorSpeed.Value);
        Assert.Equal(1777, raw[0].SecondRotorSpeed.Value);
        var dto = TelemetryDtoMapper.MapEngines(frame, now.Utc, TimeSpan.FromSeconds(1));
        Assert.True(dto.ChannelsOrEmpty[2].Fire.Value);
        Assert.Equal(now.Utc, dto.ChannelsOrEmpty[2].Fire.ReceivedAtUtc);
    }

    [Fact]
    public void CatalogDoesNotAliasFireOrRotors()
    {
        var fields = BlockPlan.Initial(SimVarCatalog.Default).Concat(BlockPlan.Indexed(SimVarCatalog.Default, false, 4))
            .SelectMany(p => p.Fields).ToArray();
        Assert.DoesNotContain(fields, f => f.Name.Contains("GENERAL ENG FIRE DETECTED"));
        Assert.Equal(4, fields.Count(f => f.Id == SimVarIds.Fire));
        Assert.Single(fields, f => f.Name == "ROTOR RPM:0");
        Assert.Single(fields, f => f.Name == "ROTOR RPM:1");
        Assert.DoesNotContain(fields, f => f.Name == "ROTOR RPM:2");
    }
}
