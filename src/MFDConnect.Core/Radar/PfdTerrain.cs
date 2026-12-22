using System.Numerics;
using static System.Math;

namespace MFDConnect.Core.Radar;

// A shaded height field in Mercator source pixels. The two levels share the
// existing radar cache. All derivatives cross tile boundaries before shading.
public sealed class PfdTerrain
{
    private const int Size = 768;
    private readonly Vector4[] _samples = new Vector4[Size*Size];
    private readonly int _x, _y;
    public TerrainView Origin { get; }
    public int Zoom { get; }
    public double TileNm { get; }
    public bool Partial { get; private set; }

    internal static (double X, double Y) World(double lat, double lon, int zoom) =>
        ((.5 + lon/360) * (1<<zoom), (.5 - Asinh(Tan(lat*PI/180))/(2*PI)) * (1<<zoom));

    private PfdTerrain(TerrainView origin, int zoom)
    {
        Origin = origin;
        Zoom = zoom;
        var (x,y) = World(origin.Lat, origin.Lon, zoom);
        _x = (int)Floor(x) - 1;
        _y = (int)Floor(y) - 1;
        TileNm = 2*PI*TerrainView.Earth*Cos(origin.Lat*PI/180)/(1852*(1<<zoom));
    }

    public static Task<PfdTerrain?> ReadAsync(TerrainView origin, bool detail, CancellationToken token) =>
        Task.Run(() => Load(origin, detail, TerrainCache.Shared, token), token);

    public static Task<PfdTerrain?> ReadFlirAsync(TerrainView origin, bool detail, CancellationToken token) =>
        Task.Run(() => Load(origin, detail, TerrainCache.Shared, token, thermal:true), token);

    internal static async Task<PfdTerrain?> Load(TerrainView origin, bool detail, TerrainCache cache, CancellationToken token,
        bool thermal=false)
    {
        int zoom = Clamp(origin.Zoom + (detail ? 2 : 0), 0, 15);
        var terrain = new PfdTerrain(origin, zoom);
        async Task<float[]?> TileAt(int i)
        {
            int y = terrain._y + i/3;
            if (y < 0 || y >= (1<<zoom)) return null;
            int x = (terrain._x + i%3) & ((1<<zoom)-1);
            return await cache.Get(new(zoom,x,y), token).ConfigureAwait(false);
        }
        var tiles = await Task.WhenAll(Enumerable.Range(0,9).Select(TileAt)).ConfigureAwait(false);
        if (tiles[4] == null) return null;
        terrain.Partial = tiles.Any(t => t == null);
        terrain.Build(tiles,token,thermal);
        return terrain;
    }

    private void Build(float[]?[] tiles, CancellationToken token, bool thermal)
    {
        float spacing = (float)(1852*TileNm/256);
        float Alt(int x, int y)
        {
            x = Clamp(x,0,Size-1);
            y = Clamp(y,0,Size-1);
            return tiles[(x>>8)+(y>>8)*3]?[(x&255)+(y&255)*256] ?? float.NaN;
        }
        var light = Vector3.Normalize(new Vector3(-.72f,.52f,.62f));
        for (int y=0; y<Size; y++)
        {
            token.ThrowIfCancellationRequested();
            for (int x=0; x<Size; x++)
            {
                float h = Alt(x,y);
                if (!float.IsFinite(h)) { _samples[y*Size+x] = new(float.NaN); continue; }
                float Adj(int u, int v) => float.IsFinite(Alt(u,v)) ? Alt(u,v) : h;
                var normal = Vector3.Normalize(new Vector3(Adj(x-1,y)-Adj(x+1,y), Adj(x,y+1)-Adj(x,y-1), 2*spacing));
                float sun = Vector3.Dot(normal,light);
                float slope = 1 - normal.Z;
                float curvature = (4*h-Adj(x-2,y)-Adj(x+2,y)-Adj(x,y-2)-Adj(x,y+2))/spacing;
                if (thermal)
                {
                    // Synthetic emissivity, computed before interpolation from DEM derivatives.
                    // Soft compression keeps sun-facing ridges below the white instruments.
                    float exposure = normal.X * -.82f + normal.Y * .43f;
                    float relief = 96*exposure + 26*curvature - 55*slope;
                    float value = 205 - 14*Clamp(h/3500,0,1) + relief/(1+Abs(relief)/(relief<0?165:52));
                    _samples[y*Size+x] = new(new Vector3(Clamp(value,43,238)),h);
                    continue;
                }
                var rgb = Vector3.Lerp(new(92,120,56), new(44,86,56), Clamp((h-300)/1100,0,1));
                rgb = Vector3.Lerp(rgb, new(148,130,91), Clamp((h-1350)/700+slope,0,1));
                rgb = Vector3.Lerp(rgb, new(136,128,119), Clamp((h-1950)/600+slope*2,0,1));
                rgb = Vector3.Lerp(rgb, new(219,228,228), Clamp((h-2750)/600-slope,0,1));
                rgb *= Clamp(.47f + .94f*sun + .19f*curvature, .28f, 1.5f);
                _samples[y*Size+x] = new(rgb,h);
            }
        }
    }

    internal readonly record struct Camera(PfdTerrain Field, float X, float Y, float PixelsPerNm)
    {
        internal Vector4 Sample(float east, float north)
        {
            float x = X + east*PixelsPerNm, y = Y - north*PixelsPerNm;
            if (!(x>=0 && x<Size-1 && y>=0 && y<Size-1)) return new(float.NaN);
            int i = (int)y*Size+(int)x;
            float a = x-(int)x, b = y-(int)y;
            var grid = Field._samples;
            return Vector4.Lerp(Vector4.Lerp(grid[i],grid[i+1],a),
                Vector4.Lerp(grid[i+Size],grid[i+Size+1],a),b);
        }
    }

    internal Camera At(TerrainView view)
    {
        var (x,y) = World(view.Lat,view.Lon,Zoom);
        return new(this, (float)((1+IEEERemainder(x-_x-1,1<<Zoom))*256-.5),
            (float)((y-_y)*256-.5), (float)(256/TileNm));
    }
}
