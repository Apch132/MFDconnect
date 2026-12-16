using MFDConnect.Core.Radar;
using System.IO.Compression;
using System.Buffers.Binary;

namespace MFDConnect.Core.Tests;

public class TerrainTests
{
    private static readonly TerrainView View = new(1, "A", 0, 0, 0, 20);

    [Fact]
    public void Heading_up_covers_seam_cardinals_and_session_changes()
    {
        var east = View with { Heading = 90 };
        var centre = View.Locate(0,0)!.Value;
        Assert.Equal(0, centre.Index);
        Assert.Equal(1 << (View.Zoom-1), centre.Key.X);
        Assert.Equal(View.Locate(1,0), east.Locate(0,1));
        Assert.True(View.Locate(0,1)!.Value.Key.Y < centre.Key.Y);
        Assert.True(View.Locate(-1,0)!.Value.Key.X < centre.Key.X);
        Assert.Equal(0, (View with { Lon = 179.99 }).Locate(1,0)!.Value.Key.X);
        Assert.Null((View with { Lat = 85 }).Locate(0,1));
        Assert.False(View.SameArea(View with { Generation = 2 }, 1));
        Assert.False(View.SameArea(View with { Aircraft = "B" }, 1));
        Assert.False(View.SameArea(View with { Nm = 40 }, 1));
        Assert.True(View.Matches(View with { Heading = 359.9 }, 0.01, 1));
        Assert.Null(TerrainView.From(new(1,"A",90,0,0,0,""),20));
        Assert.Null(TerrainView.From(new(1,"A",0,0,null,0,""),20));
        Assert.Equal(View, TerrainView.From(new(1,"A",0,0,0,null,""),20));
    }

    [Fact]
    public void Decodes_fractional_metres_transparency_no_data_and_corruption()
    {
        using var png = new MemoryStream();
        png.Write([137,80,78,71,13,10,26,10]);
        void Chunk(string name, byte[] payload)
        {
            var bytes = System.Text.Encoding.ASCII.GetBytes(name).Concat(payload).ToArray();
            Span<byte> word = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(word, payload.Length);
            png.Write(word);
            png.Write(bytes);
            BinaryPrimitives.WriteUInt32BigEndian(word, Terrarium.Crc(bytes));
            png.Write(word);
        }
        Chunk("IHDR", [0,0,1,0,0,0,1,0,8,6,0,0,0]);
        using var raw = new MemoryStream();
        using (var z = new ZLibStream(raw, CompressionLevel.Fastest, true))
        {
            byte[] line = new byte[1025];
            new byte[] {0, 128,152,128,255, 128,0,0,0, 0,0,0,255}.CopyTo(line,0);
            z.Write(line);
            for (int i=1; i<256; i++) z.Write(new byte[1025]);
        }
        Chunk("IDAT",raw.ToArray());
        Chunk("IEND",[]);
        var valid = png.ToArray();
        var tile = Terrarium.Decode(valid);
        Assert.Equal(152.5f, tile[0]);
        Assert.True(float.IsNaN(tile[1]));
        Assert.True(float.IsNaN(tile[2]));
        Assert.NotEqual(Terrain.Color(152), Terrain.Color(tile[0]));
        Assert.NotEqual(Terrain.Color(0), Terrain.Color(2000));
        Assert.Equal(Terrain.Color(float.NaN), Terrain.Color(-1));
        valid[44] ^= 1;
        Assert.Throws<InvalidDataException>(() => Terrarium.Decode(valid));
        Assert.Throws<InvalidDataException>(() => Terrarium.Decode(new byte[Terrarium.Limit+1]));
    }

    [Fact]
    public async Task Shared_inflight_cancellation_is_per_window_and_errors_back_off()
    {
        var ready = new TaskCompletionSource<float[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        var cache = new TerrainCache((_,token) => { calls++; return ready.Task.WaitAsync(token); });
        var key = new Tile(3,4,5);
        using var cancel = new CancellationTokenSource();
        var a = cache.Get(key,cancel.Token);
        var b = cache.Get(key,default);
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => a);
        ready.SetResult(new float[65536]);
        Assert.Same(await b, await cache.Get(key,default));
        Assert.Equal(1,calls);
        var failed = new TerrainCache((_,_) => { calls++; throw new HttpRequestException(); });
        Assert.Null(await failed.Get(key,default));
        Assert.Null(await failed.Get(key,default));
        Assert.Equal(2,calls);
    }

    [Fact]
    public async Task Flat_field_and_missing_quadrant_are_distinct()
    {
        var cache = new TerrainCache((key,_) => key.X < (1 << (key.Z-1))
            ? throw new InvalidDataException() : Task.FromResult(new float[65536]));
        var frame = await Terrain.Sample(View,cache,default);
        Assert.Equal(3,frame.Count);
        Assert.Equal(1,frame.Missing);
        uint Pixel(int x) => BinaryPrimitives.ReadUInt32LittleEndian(frame.Pixels.AsSpan((80*Terrain.Width+x)*4));
        Assert.Equal(Terrain.Color(0),Pixel(200));
        Assert.Equal(Terrain.Color(float.NaN),Pixel(80));
        Assert.Equal(0,frame.Pixels[3]);
    }
}
