using System.Text;
using static System.Math;

namespace MFDConnect.Core.Map;

// Minimal OpenMapTiles style for the existing 264px aperture. Parse only the
// layers we draw. Bound both the protobuf input and the rasterizer workload.
internal sealed class HsiVectorTile
{
    internal readonly int[] Ink = new int[256*256];
    private readonly List<(int X,int Y,bool Move)> _points = [];
    private readonly List<int> _cuts = [];
    private long _budget = 12_000_000;

    private ref struct Reader(ReadOnlySpan<byte> bytes)
    {
        private ReadOnlySpan<byte> _rest=bytes;
        public bool More => !_rest.IsEmpty;
        public uint Number()
        {
            uint result=0;
            for (int shift=0; shift<70 && More; shift+=7)
            {
                byte c=_rest[0];
                _rest=_rest[1..];
                if (shift<32) result |= (uint)(c&127)<<shift;
                if (c<128) return result;
            }
            throw new InvalidDataException("MVT varint");
        }
        public int Signed()
        {
            uint n=Number();
            return (int)(n>>1) ^ -(int)(n&1);
        }
        public ReadOnlySpan<byte> Take(int length)
        {
            if ((uint)length>_rest.Length) throw new InvalidDataException("MVT size");
            var part=_rest[..length];
            _rest=_rest[length..];
            return part;
        }
        public ReadOnlySpan<byte> Block() => Take((int)Number());
        public void Skip(uint tag)
        {
            switch (tag&7)
            {
                case 0: Number(); break;
                case 1: Take(8); break;
                case 2: Block(); break;
                case 5: Take(4); break;
                default: throw new InvalidDataException("MVT wire type");
            }
        }
    }

    private static readonly string[] Layers = ["landcover","landuse","water","waterway","transportation","aeroway"];

    internal static HsiVectorTile Decode(byte[] payload)
    {
        var tile=new HsiVectorTile();
        Array.Fill(tile.Ink,unchecked((int)0xff394638));
        var input=new Reader(payload);
        var layers=new Dictionary<string,byte[]>();
        while (input.More)
        {
            uint tag=input.Number();
            if (tag!=26) { input.Skip(tag); continue; }
            var block=input.Block();
            var layer=new Reader(block);
            while (layer.More)
            {
                tag=layer.Number();
                if (tag!=10) { layer.Skip(tag); continue; }
                string id=Encoding.UTF8.GetString(layer.Block());
                if (Layers.Contains(id)) layers[id]=block.ToArray();
                break;
            }
        }
        foreach (var id in Layers)
            if (layers.TryGetValue(id,out var data)) tile.DrawLayer(id,data);
        tile._points.Clear();
        tile._points.TrimExcess();
        tile._cuts.Clear();
        tile._cuts.TrimExcess();
        return tile;
    }

    private void DrawLayer(string id, byte[] data)
    {
        var meta=new Reader(data);
        int extent=4096;
        while (meta.More)
        {
            uint tag=meta.Number();
            if (tag==40) extent=(int)meta.Number();
            else meta.Skip(tag);
        }
        if (extent is <1 or >65536) throw new InvalidDataException("MVT extent");
        int color=id switch
        {
            "water"=>0x156492, "waterway"=>0x409aca, "transportation"=>0xa18b64,
            "aeroway"=>0xb7cdd6, "landuse"=>0x594e44, _=>0x234d41
        };
        var layer=new Reader(data);
        while (layer.More)
        {
            uint tag=layer.Number();
            if (tag!=18) { layer.Skip(tag); continue; }
            var feature=new Reader(layer.Block());
            uint type=0;
            ReadOnlySpan<byte> geometry=default;
            while (feature.More)
            {
                tag=feature.Number();
                if (tag==24) type=feature.Number();
                else if (tag==34) geometry=feature.Block();
                else feature.Skip(tag);
            }
            if (type is 2 or 3) DrawGeometry(geometry,extent,type==3,color | (255<<24));
        }
    }

    private void DrawGeometry(ReadOnlySpan<byte> data, int extent, bool polygon, int color)
    {
        _points.Clear();
        var geom=new Reader(data);
        int x=0,y=0,low=256,high=0,first=-1;
        while (geom.More)
        {
            uint command=geom.Number(), op=command&7;
            int count=(int)(command>>3);
            if (_points.Count>150000) throw new InvalidDataException("MVT point limit");
            if (op==7 && first>=0)
            {
                var p=_points[first];
                _points.Add((p.X,p.Y,false));
                continue;
            }
            if (op is not (1 or 2) || count>100000 || _points.Count+count>150000)
                throw new InvalidDataException("MVT geometry");
            for (int j=0; j<count; j++)
            {
                x+=geom.Signed();
                y+=geom.Signed();
                if (Abs((long)x)>4*extent || Abs((long)y)>4*extent) throw new InvalidDataException("MVT coordinate");
                int a=(int)Round((double)x*256/extent), b=(int)Round((double)y*256/extent);
                if (op==1) first=_points.Count;
                if (op==2 && _points.Count>0 && _points[^1].X==a && _points[^1].Y==b) continue;
                _points.Add((a,b,op==1));
                low=Min(low,b);
                high=Max(high,b);
            }
        }
        if (!polygon)
        {
            for (int i=1; i<_points.Count; i++)
            {
                var a=_points[i-1];
                var b=_points[i];
                if (b.Move) continue;
                int steps=Max(Abs(b.X-a.X),Abs(b.Y-a.Y));
                if ((_budget-=steps)<0) throw new InvalidDataException("MVT path budget");
                for (int j=0; j<steps; j++)
                {
                    int u=a.X+(b.X-a.X)*j/steps, v=a.Y+(b.Y-a.Y)*j/steps;
                    if ((uint)u<256 && (uint)v<256) Ink[v*256+u]=color;
                }
            }
            return;
        }
        // Even-odd fill keeps inner rings, including islands.
        for (int row=Max(0,low); row<Min(256,high); row++)
        {
            if ((_budget-=_points.Count)<0) throw new InvalidDataException("MVT fill budget");
            _cuts.Clear();
            for (int i=1; i<_points.Count; i++)
            {
                var a=_points[i-1];
                var b=_points[i];
                if (b.Move || (a.Y>row)==(b.Y>row)) continue;
                _cuts.Add(Clamp((int)Round(a.X+(row+.5-a.Y)*(b.X-a.X)/(b.Y-a.Y)),0,256));
            }
            _cuts.Sort();
            for (int i=1; i<_cuts.Count; i+=2)
                Array.Fill(Ink,color,row*256+_cuts[i-1],_cuts[i]-_cuts[i-1]);
        }
    }
}
