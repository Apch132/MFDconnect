namespace MFDConnect.Core.Radar;

/// <summary>North-up, 20 NM square cutout for CIV. Samples are metres. No guessed elevations.</summary>
public static class CivilRelief
{
    public const int Radius = 96;
    public const int Width = Radius * 2 + 1;
    public static Task<short[]?> ReadAsync(TerrainView center, CancellationToken token) =>
        Task.Run(async () =>
        {
            var groups = new Dictionary<Tile, List<(int Target, int Source)>>();
            var samples = new short[Width * Width];
            for (int y = -Radius; y <= Radius; y++)
            {
                token.ThrowIfCancellationRequested();
                for (int x = -Radius; x <= Radius; x++)
                {
                    if (center.Locate((double)x/Radius, -(double)y/Radius) is not { } pos) return null;
                    if (!groups.TryGetValue(pos.Key, out var group))
                    {
                        if (groups.Count >= 16) return null;
                        groups[pos.Key] = group = [];
                    }
                    group.Add(((y+Radius)*Width + x+Radius, pos.Index));
                }
            }

            var loaded = await Task.WhenAll(groups.Select(async pair =>
            {
                var heights = await TerrainCache.Shared.Get(pair.Key, token).ConfigureAwait(false);
                if (heights is null) return false;
                foreach (var (target, source) in pair.Value)
                {
                    var value = heights[source];
                    if (!float.IsFinite(value) || value is < -12000 or > 10000) return false;
                    samples[target] = (short)Math.Round(value);
                }
                return true;
            })).ConfigureAwait(false);
            return loaded.All(ok => ok) ? samples : null;
        }, token);
}
