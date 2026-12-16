using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Telemetry;
using MFDConnect.Core.Radar;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Tests;

public class RadarInputTests
{
    [Theory]
    [InlineData(0, "N/A")]
    [InlineData(2, "NONE")]
    [InlineData(4, "RAIN")]
    [InlineData(8, "SNOW")]
    [InlineData(12, "RAIN + SNOW")]
    [InlineData(6, "N/A")]
    public void Ownship_mask_is_distinct_from_missing_data_and_expires(double mask, string expected)
    {
        var now = DateTimeOffset.UnixEpoch;
        var cell = TelemetryValue<double>.Current(mask, now);
        Assert.Equal(expected, RadarInput.Precipitation(cell, now));
        Assert.Equal("STALE", RadarInput.Precipitation(cell, now.AddSeconds(3)));
        Assert.Equal("N/A", RadarInput.Precipitation(cell, now.AddSeconds(5)));
        Assert.Equal("N/A", RadarInput.Precipitation(cell, now.AddSeconds(-1)));
        Assert.Null(RadarInput.Read(null, now));
    }

    [Fact]
    public void Disconnect_or_stale_motion_removes_the_disk_even_if_republished()
    {
        var now = DateTimeOffset.UtcNow;
        var sample = FakeAircraftSnapshotFactory.Create(1, now, new FakeTelemetryOptions());
        var state = AircraftStateProjector.Project(sample, SimulatorConnectionState.Connected, now);
        Assert.NotNull(TerrainView.From(RadarInput.Read(state, now),20));
        var later = now.AddSeconds(2);
        var replay = AircraftStateProjector.Project(sample, SimulatorConnectionState.Connected, later);
        Assert.Null(TerrainView.From(RadarInput.Read(replay, later),20));
        var lost = AircraftStateProjector.Project(sample, SimulatorConnectionState.Reconnecting, now);
        Assert.Null(RadarInput.Read(lost, now));
        var fresh = FakeAircraftSnapshotFactory.Create(2, later, new FakeTelemetryOptions());
        var resumed = AircraftStateProjector.Project(fresh, SimulatorConnectionState.Connected, later);
        Assert.NotNull(TerrainView.From(RadarInput.Read(resumed, later),20));
    }
}
