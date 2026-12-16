namespace MFDConnect.Core.Radar;

/// <summary>One scope per display. Times use monotonic milliseconds in the same epoch.
/// Input is a north-independent, heading-up BGRA disk, never a texture handle.</summary>
public sealed class RadarSweep
{
    public const int HalfAngle = 60, Period = 3600;
    private const int Radius = Terrain.Width / 2;
    public const int Rows = Radius + 1;
    private const int Steps = HalfAngle * 4; // half-degree strips
    private static readonly int[][] Strips = BuildStrips();
    private readonly byte[] _image = new byte[Rows * Terrain.Width * 4];
    private readonly long[] _expires = new long[Steps + 1];
    private readonly int[] _first = new int[Rows], _last = new int[Rows];
    private long _start, _previous, _accepted = -1, _until;
    private ReadOnlyMemory<byte> _source;
    public bool HasSource => !_source.IsEmpty;
    public double Angle { get; private set; }

    public RadarSweep() => Reset(0);

    public static (double Right, double Forward) Project(double degrees, double radius)
    {
        var (s, c) = Math.SinCos(degrees * Math.PI / 180);
        return (radius * s, radius * c);
    }

    internal static bool Contains(int right, int forward) =>
        forward >= 0 && right*right + forward*forward <= Radius*Radius &&
        Math.Abs(right) <= forward * Math.Tan(HalfAngle*Math.PI/180);

    private static int[][] BuildStrips()
    {
        var bins = Enumerable.Range(0, Steps + 1).Select(_ => new List<int>()).ToArray();
        for (int forward = 0; forward <= Radius; forward++)
        for (int right = -Radius; right <= Radius; right++)
        {
            if (!Contains(right,forward)) continue;
            double az = Math.Atan2(right, forward) * 180 / Math.PI;
            bins[(int)Math.Round((az + HalfAngle) * 2)].Add((Radius-forward)*Terrain.Width + Radius+right);
        }
        return bins.Select(b => b.ToArray()).ToArray();
    }

    public void Reset(long now)
    {
        _start = _previous = now;
        Angle = -HalfAngle;
        Purge(now);
    }

    private long _earliest;
    public void Purge(long now)
    {
        _earliest = now;
        _source = default;
        _accepted = -1;
        Array.Clear(_image);
        Array.Clear(_expires);
        Array.Clear(_first);
        Array.Fill(_last, Terrain.Width);
    }

    // Ownership stays with the producer which must not mutate a published frame.
    public bool Offer(ReadOnlyMemory<byte> pixels, long timestamp, long expires, long now)
    {
        if (pixels.Length != Terrain.Width * Terrain.Width * 4 || timestamp <= _accepted ||
            timestamp < _earliest || timestamp > now || expires <= now || now < _previous) return false;
        _source = pixels;
        _accepted = timestamp;
        _until = expires;
        return true;
    }

    private static double Position(long elapsed) =>
        Steps * (1 - Math.Abs(elapsed % Period - Period/2) / (Period/2.0));

    public void Advance(long now)
    {
        if (now < _previous) return;
        long from = _previous - _start, to = now - _start;
        _previous = now;
        Angle = Position(to) / 2 - HalfAngle;
        if (now >= _until) _source = default;
        // Don't paint a new frame into strips crossed before it arrived.
        from = Math.Max(from, _accepted - _start);
        int a = (int)Math.Round(Position(from)), b = (int)Math.Round(Position(to));
        int low = Math.Min(a,b), high = Math.Max(a,b);
        if (to - from >= Period) { low = 0; high = Steps; }
        else
        {
            for (long turn = from / (Period/2) + 1; turn <= to / (Period/2); turn++)
                if (turn % 2 == 0) low = 0; else high = Steps;
        }
        for (int i = 0; i <= Steps; i++)
        {
            bool paint = HasSource && i >= low && i <= high;
            if (!paint && (_expires[i] == 0 || _expires[i] > now)) continue;
            _expires[i] = paint ? _until : 0;
            foreach (int pixel in Strips[i])
            {
                var dst = _image.AsSpan(pixel*4,4);
                if (paint) _source.Span.Slice(pixel*4,4).CopyTo(dst);
                else dst.Clear();
                int y = pixel / Terrain.Width, x = pixel % Terrain.Width;
                _first[y] = Math.Min(_first[y], x);
                _last[y] = Math.Max(_last[y], x+1);
            }
        }
    }

    // Transfer only dirty row segments to the persistent bitmap.
    public bool Flush(Stream destination)
    {
        bool changed = false;
        for (int y = 0; y < Rows; y++)
        {
            if (_last[y] <= _first[y]) continue;
            int offset = (y*Terrain.Width + _first[y])*4;
            destination.Position = offset;
            destination.Write(_image, offset, (_last[y]-_first[y])*4);
            _first[y] = Terrain.Width;
            _last[y] = 0;
            changed = true;
        }
        return changed;
    }
}
