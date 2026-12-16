using System.Diagnostics;

namespace MFDConnect.Core.Radar;

public readonly record struct TerrainView(int Generation, string? Aircraft, double Lat, double Lon, double Heading, int Nm)
{
    internal const double Rad = Math.PI / 180;
    internal const double Earth = 6371008.8;
    public static TerrainView? From(RadarInput? data, int nm) =>
        data is { Latitude: double lat, Longitude: double lon, Heading: double hdg } &&
        Math.Abs(lat) <= 85.05112878 && nm is 5 or 10 or 20 or 40 or 80
            ? new(data.Generation, data.Aircraft, lat, lon, hdg, nm) : null;

    // A tile near the centre spans roughly one radius. Zoom is not an accuracy claim.
    public int Zoom => Math.Clamp((int)Math.Floor(Math.Log2(
        2 * Math.PI * Earth * Math.Cos(Lat*Rad) / (1852 * Nm))), 0, 15);

    public bool SameArea(TerrainView other, double fraction) => Generation == other.Generation &&
        Aircraft == other.Aircraft && Nm == other.Nm &&
        double.Hypot(Lat - other.Lat, Math.IEEERemainder(Lon - other.Lon, 360) * Math.Cos(Lat*Rad))
            * Rad * Earth < fraction * Nm * 1852;

    public bool Matches(TerrainView other, double fraction, double degrees) => SameArea(other, fraction) &&
        Math.Abs(Math.IEEERemainder(Heading - other.Heading, 360)) < degrees;

    // Azimuthal equidistant disk, true heading up. Outside Mercator is unknown, never clamped.
    internal (Tile Key, int Index)? Locate(double right, double forward)
    {
        double arc = double.Hypot(right, forward) * Nm * 1852 / Earth;
        double bearing = Math.Atan2(right, forward) + Heading*Rad;
        var (s,c) = Math.SinCos(arc);
        var (a,b) = Math.SinCos(Lat*Rad);
        double latitude = Math.Asin(Math.Clamp(a*c + b*s*Math.Cos(bearing), -1, 1));
        double longitude = Lon*Rad + Math.Atan2(Math.Sin(bearing)*s*b, c-a*Math.Sin(latitude));
        int zoom = Zoom, size = 256 << zoom;
        int x = (int)Math.Floor((0.5 + longitude/(2*Math.PI))*size) & (size-1);
        double y = (0.5 - Math.Asinh(Math.Tan(latitude))/(2*Math.PI))*size;
        if (!(y >= 0 && y < size)) return null;
        return (new Tile(zoom, x >> 8, (int)y >> 8), ((int)y & 255)*256 + (x & 255));
    }
}

public sealed record TerrainFrame(TerrainView View, byte[] Pixels, int Missing, int Count, long Milliseconds);

public static class Terrain
{
    public const int Width = 321;
    private const int Radius = Width/2;

    // Feet relative to the source datum only. No implicit sea-level or obstacle clearance.
    public static uint Color(float metres)
    {
        if (!float.IsFinite(metres) || metres < 0) return 0xff383040;
        return (metres / 0.3048) switch
        {
            < 500 => 0xff123338, < 2000 => 0xff226375, < 5000 => 0xff449fa8, _ => 0xffb5e9ec
        };
    }

    public static Task<TerrainFrame> RenderAsync(TerrainView view, CancellationToken token) =>
        Task.Run(() => Sample(view, TerrainCache.Shared, token), token);

    internal static async Task<TerrainFrame> Sample(TerrainView view, TerrainCache cache, CancellationToken token)
    {
        var clock = Stopwatch.StartNew();
        var pixels = new byte[Width*Width*4];
        var groups = new Dictionary<Tile, List<(int Offset,int Index)>>();
        for (int y = -Radius; y <= Radius; y++)
        {
            token.ThrowIfCancellationRequested();
            for (int x = -Radius; x <= Radius; x++)
            {
                if (!RadarSweep.Contains(x,-y)) continue;
                int offset = ((y+Radius)*Width + x+Radius)*4;
                Paint(pixels, offset, Color(float.NaN));
                if (view.Locate((double)x/Radius, -(double)y/Radius) is not { } pos) continue;
                if (!groups.TryGetValue(pos.Key, out var group))
                {
                    if (groups.Count >= 16) continue;
                    groups[pos.Key] = group = [];
                }
                group.Add((offset, pos.Index));
            }
        }
        var tasks = groups.Select(async pair =>
        {
            var tile = await cache.Get(pair.Key, token).ConfigureAwait(false);
            if (tile == null) return 1;
            foreach (var sample in pair.Value) Paint(pixels, sample.Offset, Color(tile[sample.Index]));
            return 0;
        });
        int missing = (await Task.WhenAll(tasks).ConfigureAwait(false)).Sum();
        token.ThrowIfCancellationRequested();
        return new(view, pixels, missing, groups.Count, clock.ElapsedMilliseconds);
    }

    private static void Paint(byte[] pixels, int offset, uint argb) =>
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(pixels.AsSpan(offset), argb);
}
