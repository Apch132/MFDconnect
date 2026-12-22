using System.Net;
using System.Text.Json;
using MFDConnect.Core.Radar;
using MFDConnect.Shared.Models.Map;
using static System.Math;

namespace MFDConnect.Core.Map;

// Native view of the existing GeoLibre source. No changes to the main map's
// camera or lifecycle. A cancelled display never aborts a shared transfer.
public sealed class HsiBasemap
{
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        AutomaticDecompression=DecompressionMethods.All, AllowAutoRedirect=false
    }) { Timeout=TimeSpan.FromSeconds(9) };
    private static readonly SemaphoreSlim Downloads=new(4);
    private static readonly Dictionary<string,(Task<HsiVectorTile?> Work,long At)> Cache=[];
    private static readonly SemaphoreSlim StyleGate=new(1);
    private static string? _template;
    private static long _expires;
    private readonly HsiVectorTile?[] _tiles=new HsiVectorTile?[9];
    private readonly int _zoom,_x,_y;
    public TerrainView Center { get; }
    public double Range { get; }
    public bool Partial { get; private set; }

    private HsiBasemap(TerrainView center, double range, int zoom)
    {
        Center=center;
        Range=range;
        _zoom=zoom;
        var (x,y)=PfdTerrain.World(center.Lat,center.Lon,zoom);
        _x=(int)Floor(x)-1;
        _y=(int)Floor(y)-1;
    }

    private static async Task<byte[]> Fetch(string url, int limit, CancellationToken token)
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,url);
        request.Headers.UserAgent.ParseAdd("MFDConnect/2.0");
        using var result=await Http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
        result.EnsureSuccessStatusCode();
        await result.Content.LoadIntoBufferAsync(limit,token).ConfigureAwait(false);
        return await result.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
    }

    private static async Task<string> Template(string source, CancellationToken token)
    {
        if (source!=MapGeoLibreStyleUrls.Planet) throw new InvalidDataException("Unsupported MAP source");
        await StyleGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (_template!=null && Environment.TickCount64<_expires) return _template;
            using var json=JsonDocument.Parse(await Fetch(source,1024*1024,token).ConfigureAwait(false));
            var url=json.RootElement.GetProperty("tiles")[0].GetString();
            if (url==null || !url.StartsWith(source+"/",StringComparison.Ordinal) || !url.Contains("{z}/{x}/{y}"))
                throw new InvalidDataException("Invalid MAP TileJSON");
            _template=url;
            _expires=Environment.TickCount64+900_000;
            return url;
        }
        finally { StyleGate.Release(); }
    }

    private static async Task<HsiVectorTile?> Load(string url)
    {
        await Downloads.WaitAsync().ConfigureAwait(false);
        try
        {
            using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(9));
            var bytes=await Fetch(url,4*1024*1024,stop.Token).ConfigureAwait(false);
            return HsiVectorTile.Decode(bytes);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or OperationCanceledException)
        {
            System.Diagnostics.Trace.WriteLine("HSI MAP: "+ex.Message);
            return null;
        }
        finally { Downloads.Release(); }
    }

    private static Task<HsiVectorTile?> Cached(string url)
    {
        lock (Cache)
        {
            long now=Environment.TickCount64;
            if (Cache.TryGetValue(url,out var item) &&
                (!item.Work.IsCompleted || now-item.At<(item.Work.IsCompletedSuccessfully && item.Work.Result!=null ? 900_000 : 15_000)))
                return item.Work;
            if (Cache.Count>=48)
            {
                var old=Cache.Where(p=>p.Value.Work.IsCompleted).MinBy(p=>p.Value.At);
                if (old.Key==null) return Task.FromResult<HsiVectorTile?>(null);
                Cache.Remove(old.Key);
            }
            var work=Load(url);
            Cache[url]=(work,now);
            return work;
        }
    }

    public static Task<HsiBasemap?> ReadAsync(string source, TerrainView center, double range, CancellationToken token) =>
        Task.Run(async () =>
        {
            var template=await Template(source,token).ConfigureAwait(false);
            return await Build(center,range,(z,x,y)=>
                Cached(template.Replace("{z}",z.ToString()).Replace("{x}",x.ToString()).Replace("{y}",y.ToString()))
                    .WaitAsync(token)).ConfigureAwait(false);
        },token);

    internal static async Task<HsiBasemap?> Build(TerrainView center,double range,Func<int,int,int,Task<HsiVectorTile?>> get)
    {
        int zoom=Clamp((int)Floor(Log2(60*360*Cos(center.Lat*PI/180)*132/(256*range))),0,14);
        var map=new HsiBasemap(center,range,zoom);
        var (cx,cy)=PfdTerrain.World(center.Lat,center.Lon,zoom);
        double radius=range*1.24*(1<<zoom)/(60*360*Cos(center.Lat*PI/180));
        async Task Read(int i)
        {
            int x=map._x+i%3,y=map._y+i/3;
            if (double.Hypot(Clamp(cx,x,x+1)-cx,Clamp(cy,y,y+1)-cy)>radius) return;
            if (y>=0 && y<(1<<zoom)) map._tiles[i]=await get(zoom,x&((1<<zoom)-1),y).ConfigureAwait(false);
            if (map._tiles[i]==null) map.Partial=true;
        }
        await Task.WhenAll(Enumerable.Range(0,9).Select(Read)).ConfigureAwait(false);
        return map._tiles[4]==null ? null : map;
    }

    public bool Covers(TerrainView pos,double range,double fraction) => Range==range &&
        Center.SameArea(pos,range*fraction/Center.Nm);

    private int Pixel(int x,int y)
    {
        if ((uint)x>=768 || (uint)y>=768) return unchecked((int)0xff092437);
        var tile=_tiles[(x>>8)+(y>>8)*3];
        return tile?.Ink[(x&255)+(y&255)*256] ?? unchecked((int)0xff092437);
    }

    public void Draw(int[] pixels,TerrainView pos)
    {
        var (cx,cy)=PfdTerrain.World(pos.Lat,pos.Lon,_zoom);
        double ox=256*(1+IEEERemainder(cx-_x-1,1<<_zoom))-.5;
        double oy=256*(cy-_y)-.5;
        double scale=Range*(256<<_zoom)/(132*60*360*Cos(pos.Lat*PI/180));
        var (s,c)=SinCos(pos.Heading*PI/180);
        for (int y=-132; y<=132; y++)
        for (int x=-132; x<=132; x++)
        {
            if (x*x+y*y>132*132) continue;
            double u=ox+scale*(x*c-y*s),v=oy+scale*(x*s+y*c);
            int i=(int)Floor(u),j=(int)Floor(v);
            int tx=(int)((u-i)*256),ty=(int)((v-j)*256);
            pixels[(570+y)*768+384+x]=PfdScene.Mix(
                PfdScene.Mix(Pixel(i,j),Pixel(i+1,j),tx),PfdScene.Mix(Pixel(i,j+1),Pixel(i+1,j+1),tx),ty);
        }
    }
}
