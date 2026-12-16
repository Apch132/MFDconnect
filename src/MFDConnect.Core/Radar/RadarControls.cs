using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Builder;
using static MFDConnect.Shared.Models.Mfd.MfdNavigationFunctionIds;

namespace MFDConnect.Core.Radar;

public enum RadarMode { Menu, Weather, Terrain }

/// <summary>One per display. No commands to aircraft equipment.</summary>
public sealed class RadarControls
{
    public RadarMode Mode { get; private set; }
    public int RangeNm { get; private set; } = 20;
    // Presentation only; never alters DEM heights, coverage or weather sensitivity.
    public int TerrainVisualGain { get; private set; } = 100;
    public bool Apply(string id)
    {
        switch (id)
        {
            case RadarWeather: Mode = RadarMode.Weather; break;
            case RadarTerrain: Mode = RadarMode.Terrain; break;
            case RadarBack: Mode = RadarMode.Menu; break;
            case GainUp when Mode == RadarMode.Terrain:
                TerrainVisualGain = Math.Clamp(TerrainVisualGain + 5, 25, 100); break;
            case GainDown when Mode == RadarMode.Terrain:
                TerrainVisualGain = Math.Clamp(TerrainVisualGain - 5, 25, 100); break;
            case RadarIncrease when Mode != RadarMode.Menu && RangeNm < 80: RangeNm *= 2; break;
            case RadarDecrease when Mode != RadarMode.Menu && RangeNm > 5: RangeNm /= 2; break;
            default: return false;
        }
        return true;
    }

    public IReadOnlyList<MfdContextualPageAction> Actions() =>
    [
        new(RadarWeather, "WXR", BuilderOsbEdge.Left, 1),
        new(RadarTerrain, "TERR", BuilderOsbEdge.Left, 2),
        new(RadarIncrease, "RNG+", BuilderOsbEdge.Left, 3, IsEnabled: Mode != RadarMode.Menu && RangeNm < 80),
        new(RadarDecrease, "RNG-", BuilderOsbEdge.Left, 4, IsEnabled: Mode != RadarMode.Menu && RangeNm > 5),
        new(RadarBack, "RTN", BuilderOsbEdge.Left, 5, IsEnabled: Mode != RadarMode.Menu)
    ];
}
