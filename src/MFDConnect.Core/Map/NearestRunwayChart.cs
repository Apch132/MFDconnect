using System.Collections.Immutable;
using MFDConnect.Shared.Models.Map;
using static System.Math;

namespace MFDConnect.Core.Map;

/// <summary>Terrain-free, north-up geometry in display units relative to the NEAREST dial center.</summary>
public static class NearestRunwayChart
{
    public const double Radius = 112;
    private const double RunwayRadius = 84;
    private const double MinHalfWidth = 3.2;

    public readonly record struct Point(double X, double Y)
    {
        public static Point operator +(Point a, Point b) => new(a.X + b.X, a.Y + b.Y);
        public static Point operator -(Point a, Point b) => new(a.X - b.X, a.Y - b.Y);
        public static Point operator *(Point p, double scale) => new(p.X * scale, p.Y * scale);
        internal double Dot(Point p) => X * p.X + Y * p.Y;
    }

    public enum Material { Asphalt, Concrete, OtherHard, Grass, Dirt, Snow, Water, Unknown }
    public readonly record struct Segment(Point Start, Point End);
    public sealed record Strip(CivilRunway Runway, Material Surface, ImmutableArray<Point> Corners,
        ImmutableArray<Segment> Borders, ImmutableArray<Segment> Paint);
    public sealed record EndLabel(string Ident, Point Anchor, Point LeaderEnd, Point Center, double Width, double Height, double FontSize);
    public sealed record Layout(ImmutableArray<Strip> Strips, ImmutableArray<EndLabel> Labels,
        CivilRunway? LongestIdentified, int MissingGeometry, int MissingLabels);

    private sealed record Footprint(CivilRunway Runway, Point Center, Point Along, Point Across,
        double HalfLength, double HalfWidth)
    {
        internal Point At(double along, double across = 0) => Center + Along * along + Across * across;
        internal ImmutableArray<Point> Corners =>
            [At(-HalfLength, -HalfWidth), At(-HalfLength, HalfWidth),
             At(HalfLength, HalfWidth), At(HalfLength, -HalfWidth)];
    }
    private readonly record struct End(string Ident, Point Anchor, Point Outward);
    private readonly record struct Bounds(Point Center, double W, double H)
    {
        public bool Fits => double.Hypot(Abs(Center.X) + W, Abs(Center.Y) + H) <= Radius;
        public bool Overlaps(Bounds b) => Abs(Center.X - b.Center.X) < W + b.W && Abs(Center.Y - b.Center.Y) < H + b.H;
        public bool Overlaps(Footprint r)
        {
            var d = Center - r.Center;
            // Separating axes of the horizontal label box and the oriented runway rectangle.
            return Abs(d.X) < W + r.HalfLength * Abs(r.Along.X) + r.HalfWidth * Abs(r.Across.X) &&
                Abs(d.Y) < H + r.HalfLength * Abs(r.Along.Y) + r.HalfWidth * Abs(r.Across.Y) &&
                Abs(d.Dot(r.Along)) < r.HalfLength + W * Abs(r.Along.X) + H * Abs(r.Along.Y) &&
                Abs(d.Dot(r.Across)) < r.HalfWidth + W * Abs(r.Across.X) + H * Abs(r.Across.Y);
        }
    }

    public static Layout Create(double latitude, double longitude, IEnumerable<CivilRunway> runways)
    {
        var ordered = runways.OrderBy(r => r.PrimaryIdent, StringComparer.Ordinal)
            .ThenBy(r => r.SecondaryIdent, StringComparer.Ordinal)
            .ThenBy(r => r.Latitude).ThenBy(r => r.Longitude).ThenBy(r => r.HeadingDegreesTrue)
            .ThenBy(r => r.LengthMeters).ThenBy(r => r.WidthMeters).ToArray();
        var longest = ordered.Where(r => !string.IsNullOrWhiteSpace(r.PrimaryIdent) &&
            !string.IsNullOrWhiteSpace(r.SecondaryIdent) && ValidSize(r.LengthMeters))
            .OrderByDescending(r => r.LengthMeters).FirstOrDefault();

        Footprint[] all = CivilFlightPlan.Position(latitude, longitude)
            ? ordered.Where(r => CivilFlightPlan.Position(r.Latitude, r.Longitude) &&
                ValidSize(r.LengthMeters) && ValidSize(r.WidthMeters) && r.HeadingDegreesTrue is >= 0 and <= 360)
                .Select(r => FootprintAt(latitude, longitude, r)).ToArray()
            : [];
        if (all.Length == 0) return new([], [], longest, ordered.Length, 0);

        var corners = all.SelectMany(r => r.Corners).ToArray();
        var origin = new Point(corners.Min(p => p.X) / 2 + corners.Max(p => p.X) / 2,
            corners.Min(p => p.Y) / 2 + corners.Max(p => p.Y) / 2);
        double footprintRadius = corners.Max(p => double.Hypot(p.X - origin.X, p.Y - origin.Y));
        if (!ValidSize(footprintRadius)) return new([], [], longest, ordered.Length, 0);
        // Compute the ratio with division first so very small geometry is safe to scale as well.
        Point ToDial(Point p) => new((p.X - origin.X) / footprintRadius * RunwayRadius,
            (p.Y - origin.Y) / footprintRadius * RunwayRadius);
        var dial = all.Select(r => r with
        {
            Center = ToDial(r.Center),
            HalfLength = r.HalfLength / footprintRadius * RunwayRadius,
            HalfWidth = r.HalfWidth / footprintRadius * RunwayRadius
        }).ToArray();
        var display = dial.Select(r => r with { HalfWidth = ChartWidth(r, dial) }).ToArray();

        var labels = ImmutableArray.CreateBuilder<EndLabel>(display.Length * 2);
        var occupied = new List<Bounds>();
        var displaced = new List<End>();
        int missing = 0;
        foreach (var r in display)
        {
            Add(r.Runway.PrimaryIdent, r.Center - r.Along * r.HalfLength, r.Along * -1);
            Add(r.Runway.SecondaryIdent, r.Center + r.Along * r.HalfLength, r.Along);
        }
        foreach (var end in displaced)
        {
            // Prefer a small local callout. If the threshold is crowded, find the closest free space.
            var free = Nearby(end).Concat(FreeSpace(end));
            if (!Place(end, 11, free)) missing++;
        }
        return new(display.Select(r => DrawStrip(r, display)).ToImmutableArray(), labels.ToImmutable(),
            longest, ordered.Length - display.Length, missing);

        void Add(string? ident, Point anchor, Point outward)
        {
            if (string.IsNullOrWhiteSpace(ident)) { missing++; return; }
            var end = new End(ident.Trim(), anchor, outward);
            if (!Place(end, 14, Nearby(end))) displaced.Add(end);
        }

        bool Place(End end, double size, IEnumerable<Point> candidates)
        {
            double width = Ceiling(end.Ident.Length * size * .72 + 4), height = size + 3;
            foreach (var center in candidates)
            {
                var b = new Bounds(center, width / 2 + 1, height / 2 + 1);
                if (!b.Fits || occupied.Exists(b.Overlaps) || display.Any(b.Overlaps)) continue;
                var lead = end.Anchor - center;
                double trim = Max(Abs(lead.X) / (width / 2), Abs(lead.Y) / (height / 2));
                labels.Add(new(end.Ident, end.Anchor, center + lead * (1 / Max(1, trim)), center, width, height, size));
                occupied.Add(b);
                return true;
            }
            return false;
        }
    }

    private static bool ValidSize(double size) => double.IsFinite(size) && size > 0;

    private static double ChartWidth(Footprint r, Footprint[] all)
    {
        // Widen only a sub-resolution footprint. Keep its axis and length, and leave
        // a gap between close parallel strips wherever their real outlines allow it.
        double half = Max(r.HalfWidth, Min(MinHalfWidth, r.HalfLength * .14));
        foreach (var other in all)
        {
            if (ReferenceEquals(r, other) || Abs(r.Along.Dot(other.Along)) < .9999) continue;
            var delta = other.Center - r.Center;
            if (Abs(delta.Dot(r.Along)) >= r.HalfLength + other.HalfLength) continue;
            double gap = Abs(delta.Dot(r.Across)) - Abs(other.Along.Dot(r.Across)) * other.HalfLength - .7;
            half = Min(half, Max(r.HalfWidth, Min(gap / 2, gap - other.HalfWidth)));
        }
        return half;
    }

    private static Strip DrawStrip(Footprint r, Footprint[] all)
    {
        // Same SDK material groupings as PfdRunways. Keep the validated 3D shader
        // untouched: this fixed-scale diagram needs its own vector level of detail.
        var material = r.Runway.Surface switch
        {
            0 => Material.Concrete,
            4 or 17 or 23 => Material.Asphalt,
            10 or 15 or 16 or 18 or 19 or 20 => Material.OtherHard,
            1 or 3 or 5 or 6 or 7 or 11 => Material.Grass,
            12 or 13 or 14 or 21 or 22 or 24 => Material.Dirt,
            8 or 9 => Material.Snow,
            2 or >= 26 and <= 31 => Material.Water,
            _ => Material.Unknown
        };
        var corners = r.Corners;
        var borders = ImmutableArray.CreateBuilder<Segment>();
        var paint = ImmutableArray.CreateBuilder<Segment>();
        // No interior edges or competing centerlines at a crossing. Work with the
        // displayed pavement here, including any minimal graphic widening.
        var crossings = all.Where(other => Abs(r.Along.Dot(other.Along)) < .9999).ToArray();
        for (int i = 0; i < corners.Length; i++)
            Append(borders, corners[i], corners[(i + 1) % corners.Length], crossings);
        if (material is Material.Asphalt or Material.Concrete or Material.OtherHard &&
            r.HalfLength >= 8 && r.HalfWidth >= 1.4)
        {
            double metres = r.Runway.LengthMeters;
            double scale = (2 * r.HalfLength) / metres;
            double? a = Offset(r.Runway.PrimaryThresholdMeters, metres);
            double? b = Offset(r.Runway.SecondaryThresholdMeters, metres);
            double start = -r.HalfLength + a.GetValueOrDefault() * scale;
            double end = r.HalfLength - b.GetValueOrDefault() * scale;
            if (end > start)
            {
                if (a.HasValue) Threshold(start, 1, -r.HalfLength);
                if (b.HasValue) Threshold(end, -1, r.HalfLength);
                // 27 m of paint and 27 m of gap in the 3D convention. Coarsen
                // together at dial scale to avoid a dashed line turning solid.
                double dash = Max(2.7, 27 * scale);
                double clear = Max(4, Min(84 * scale, (end - start) * .24));
                double inner = end - start - 2 * clear;
                if (inner >= dash)
                {
                    // Center the pattern between the threshold reservations.
                    double phase = (inner - (2 * Floor((inner / dash - 1) / 2) + 1) * dash) / 2;
                    for (double d = start + clear + phase; d + dash <= end - clear + .001; d += 2 * dash)
                        Mark(d, 0, d + dash, 0);
                }
            }

            void Mark(double from, double x, double to, double y) =>
                Append(paint, r.At(from, x), r.At(to, y), crossings);

            void Threshold(double t, int direction, double pavementEnd)
            {
                // The end designator stays outside the strip as a legible chart
                // callout; the threshold ink stays at its measured landing point.
                double extent = r.HalfWidth * .76;
                double inward = Min(Max(2.8, 27 * scale), (end - start) * .2);
                bool displacedThreshold = Abs(t - pavementEnd) >= 1.5;
                if (r.HalfWidth >= 2.4 && inward >= 2.2)
                {
                    int ideal = r.Runway.WidthMeters switch { >= 59 => 8, >= 44 => 6, >= 29.8 => 4, >= 22.6 => 3, _ => 2 };
                    int bars = r.HalfWidth < 5.5 ? 1 : Min(ideal, (int)Floor(extent / 1.35));
                    for (int i = 0; i < bars; i++)
                    {
                        double offset = extent * (i + .5) / bars;
                        double first = t + direction * Min(inward * .45, Max(.9, 3 * scale));
                        double last = t + direction * inward;
                        Mark(first, offset, last, offset);
                        Mark(first, -offset, last, -offset);
                    }
                    if (displacedThreshold) Mark(t, -extent, t, extent);
                }
                else
                {
                    double bar = displacedThreshold ? t : t + direction * Min(.9, (end - start) * .125);
                    Mark(bar, -extent, bar, extent);
                }

                // At small scales retain a single readable arrow if there is
                // room. It points into the usable runway, never past the threshold.
                double displaced = Abs(t - pavementEnd);
                if (displaced < 7) return;
                double tip = t - direction * Min(6, displaced * .34);
                double tail = tip - direction * Min(6, displaced * .47);
                double wings = tip - direction * 2.3;
                Mark(tail, 0, tip, 0);
                Mark(wings, -r.HalfWidth * .42, tip, 0);
                Mark(wings, r.HalfWidth * .42, tip, 0);
            }
        }
        return new(r.Runway, material, corners, borders.ToImmutable(), paint.ToImmutable());
    }

    private static double? Offset(double? value, double length) =>
        value is >= 0 && value < length ? value : null;

    private static void Append(ImmutableArray<Segment>.Builder list, Point start, Point end, Footprint[] crossings)
    {
        var delta = end - start;
        List<(double Entry, double Exit)>? occluded = null;
        foreach (var other in crossings)
        {
            var position = start - other.Center;
            double first = 0, last = 1;
            if (Clip(position.Dot(other.Along), delta.Dot(other.Along), other.HalfLength, ref first, ref last) &&
                Clip(position.Dot(other.Across), delta.Dot(other.Across), other.HalfWidth, ref first, ref last))
                (occluded ??= []).Add((first, last));
        }
        double cursor = 0;
        if (occluded != null)
        {
            occluded.Sort();
            foreach (var (first, last) in occluded)
            {
                Add(cursor, first);
                cursor = Max(cursor, last);
            }
        }
        Add(cursor, 1);
        void Add(double a, double b)
        {
            if (b - a > .00001) list.Add(new(start + delta * a, start + delta * b));
        }

        static bool Clip(double origin, double speed, double half, ref double first, ref double last)
        {
            if (Abs(speed) < 1e-8) return Abs(origin) < half;
            double a = (-half - origin) / speed, b = (half - origin) / speed;
            first = Max(first, Min(a, b));
            last = Min(last, Max(a, b));
            return first < last;
        }
    }

    private static Footprint FootprintAt(double latitude, double longitude, CivilRunway r)
    {
        var (nm, bearing) = CivilFlightPlan.Inverse(latitude, longitude, r.Latitude, r.Longitude);
        var (east, north) = SinCos(bearing * PI / 180);
        var center = new Point(nm * 1852 * east, -nm * 1852 * north);
        var (sin, cos) = SinCos(r.HeadingDegreesTrue * PI / 180);
        var along = new Point(sin, -cos);
        var across = new Point(cos, sin);
        // Heading points into the runway from its primary end (e.g. 09 is at the west end).
        return new(r, center, along, across, r.LengthMeters / 2, r.WidthMeters / 2);
    }

    private static IEnumerable<Point> Nearby(End end)
    {
        var side = new Point(-end.Outward.Y, end.Outward.X);
        for (int step = 0; step < 5; step++)
        {
            yield return end.Anchor + end.Outward * (12 + 8 * step);
            for (int lateral = 1; lateral <= step + 1; lateral++)
            {
                yield return end.Anchor + end.Outward * (12 + 4 * step) + side * (lateral * 7);
                yield return end.Anchor + end.Outward * (12 + 4 * step) - side * (lateral * 7);
            }
        }
    }

    private static IEnumerable<Point> FreeSpace(End end)
    {
        var points = from y in Enumerable.Range(-13, 27)
                     from x in Enumerable.Range(-13, 27)
                     let p = new Point(x * 8, y * 8)
                     let delta = p - end.Anchor
                     orderby delta.Dot(delta) + 32 * Max(0, -delta.Dot(end.Outward))
                     select p;
        return points;
    }
}
