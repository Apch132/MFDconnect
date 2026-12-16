using System.Buffers.Binary;
using System.IO.Compression;

namespace MFDConnect.Core.Radar;

/// <summary>Strict, bounded reader for 256px non-interlaced RGB(A) data tiles. No gamma conversion.</summary>
internal static class Terrarium
{
    internal const int Limit = 512 * 1024;
    private static readonly uint[] Table = Enumerable.Range(0, 256).Select(i =>
    {
        uint c = (uint)i;
        for (int bit = 0; bit < 8; bit++) c = c >> 1 ^ ((c & 1) != 0 ? 0xedb88320u : 0u);
        return c;
    }).ToArray();

    internal static uint Crc(ReadOnlySpan<byte> bytes)
    {
        uint c = uint.MaxValue;
        foreach (byte b in bytes) c = Table[(c ^ b) & 255] ^ (c >> 8);
        return ~c;
    }

    internal static float[] Decode(ReadOnlySpan<byte> png)
    {
        if (png.Length is < 45 or > Limit || BinaryPrimitives.ReadUInt64BigEndian(png) != 0x89504e470d0a1a0aUL)
            throw new InvalidDataException("PNG signature or size");
        png = png[8..];
        using var buffer = new MemoryStream();
        int channels = 0;
        bool end = false;
        while (png.Length >= 12)
        {
            int n = BinaryPrimitives.ReadInt32BigEndian(png);
            if (n < 0 || n > png.Length - 12 ||
                Crc(png.Slice(4, n + 4)) != BinaryPrimitives.ReadUInt32BigEndian(png[(8+n)..]))
                throw new InvalidDataException("PNG chunk");
            var type = png.Slice(4, 4);
            var data = png.Slice(8, n);
            png = png[(n+12)..];
            if (channels == 0)
            {
                if (!type.SequenceEqual("IHDR"u8) || n != 13 ||
                    BinaryPrimitives.ReadUInt64BigEndian(data) != 0x0000010000000100UL ||
                    data[8] != 8 || data[9] is not (2 or 6) || data[10] + data[11] + data[12] != 0)
                    throw new InvalidDataException("Unsupported DEM format");
                channels = data[9] == 2 ? 3 : 4;
            }
            else if (type.SequenceEqual("IDAT"u8)) buffer.Write(data);
            else if (type.SequenceEqual("IEND"u8)) { end = n == 0 && png.IsEmpty; break; }
            else if (type.SequenceEqual("tRNS"u8) || (type[0] & 32) == 0)
                throw new InvalidDataException("Unsupported PNG chunk");
        }
        if (!end || buffer.Length == 0) throw new InvalidDataException("Incomplete DEM");
        buffer.Position = 0;
        using var stream = new ZLibStream(buffer, CompressionMode.Decompress);
        var heights = new float[256 * 256];
        byte[] prev = new byte[257 * channels], row = new byte[257 * channels];
        for (int y = 0; y < 256; y++)
        {
            int filter = stream.ReadByte();
            stream.ReadExactly(row.AsSpan(channels));
            for (int i = channels; i < row.Length; i++)
            {
                int a = row[i-channels], b = prev[i], c = prev[i-channels];
                int predictor = filter switch
                {
                    0 => 0, 1 => a, 2 => b, 3 => (a+b)/2, 4 => Paeth(a,b,c),
                    _ => throw new InvalidDataException("PNG filter")
                };
                row[i] = unchecked((byte)(row[i] + predictor));
            }
            for (int x = 0, i = channels; x < 256; x++, i += channels)
            {
                float m = row[i]*256 + row[i+1] + row[i+2]/256f - 32768;
                heights[y*256+x] = (channels == 4 && row[i+3] != 255) || m is < -11000 or > 9000 ? float.NaN : m;
            }
            (prev, row) = (row, prev);
        }
        if (stream.ReadByte() != -1) throw new InvalidDataException("Excess DEM data");
        return heights;
    }

    private static int Paeth(int a, int b, int c)
    {
        int x = Math.Abs(b-c), y = Math.Abs(a-c), z = Math.Abs(a+b-2*c);
        return x <= y && x <= z ? a : y <= z ? b : c;
    }
}
