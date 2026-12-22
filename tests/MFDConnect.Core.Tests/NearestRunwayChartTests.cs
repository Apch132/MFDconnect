using MFDConnect.Core.Map;
using MFDConnect.Shared.Models.Map;
using static MFDConnect.Core.Map.NearestRunwayChart;

namespace MFDConnect.Core.Tests;

public sealed class NearestRunwayChartTests
{
    [Theory]
    [InlineData(0, "36", "18", 0, 1)]
    [InlineData(90, "09", "27", -1, 0)]
    [InlineData(227, "23", "05", 1, -1)]
    public void Outline_and_end_ids_are_north_up_and_proportional(double heading, string first, string second,
        int primaryEast, int primarySouth)
    {
        var runway = Runway($"{first}/{second}", 48, -122, heading, 3000, 180);
        var chart = Create(48, -122, [runway]);
        var corners = Assert.Single(chart.Strips).Corners;
        var primary = Assert.Single(chart.Labels, l => l.Ident == first);
        var secondary = Assert.Single(chart.Labels, l => l.Ident == second);
        Assert.Equal(primaryEast, Math.Sign(Math.Round(primary.Anchor.X, 8)));
        Assert.Equal(primarySouth, Math.Sign(Math.Round(primary.Anchor.Y, 8)));
        Assert.Equal(0, primary.Anchor.X + secondary.Anchor.X, 8);
        Assert.Equal(0, primary.Anchor.Y + secondary.Anchor.Y, 8);
        Assert.Equal(3000d / 180, Distance(corners[1], corners[2]) / Distance(corners[0], corners[1]), 8);
        Assert.Equal(primary.Anchor.X, (corners[0].X + corners[1].X) / 2, 8);
        Assert.Equal(primary.Anchor.Y, (corners[0].Y + corners[1].Y) / 2, 8);
    }

    [Fact]
    public void Regional_chart_uses_one_scale_and_preserves_offsets_across_the_antimeridian()
    {
        var west = Runway("09L/27R", 0, 179.999, 90, 1600, 120);
        var east = Runway("09R/27L", -.005, -179.999, 90, 800, 80);
        var chart = Create(0, 179.9995, [west, east]);
        var a = chart.Strips[0].Corners;
        var b = chart.Strips[1].Corners;
        Assert.Equal(2, Distance(a[1], a[2]) / Distance(b[1], b[2]), 7);
        Assert.Equal(1.5, Distance(a[0], a[1]) / Distance(b[0], b[1]), 7);
        double deltaX = b.Average(p => p.X) - a.Average(p => p.X);
        double deltaY = b.Average(p => p.Y) - a.Average(p => p.Y);
        Assert.InRange(deltaX / Distance(a[1], a[2]), .13, .15); // east about 222 m
        Assert.InRange(deltaY / Distance(a[1], a[2]), .34, .36); // south about 556 m
    }

    [Fact]
    public void Parallel_and_crossing_runway_labels_fit_without_covering_each_other_or_the_runways()
    {
        var runways = new[]
        {
            Runway("09L/27R",.00055,0,90,2800,45),
            Runway("09C/27C",0,0,90,2700,45),
            Runway("09R/27L",-.00055,0,90,2500,45),
            Runway("18/36",0,0,180,2150,55),
            Runway("04/22",0,0,44,2600,45),
            Runway("05/23",.00065,0,51,2630,45),
            Runway("14/32",0,0,140,2660,45)
        };
        var chart = Create(0, 0, runways);
        Assert.Equal(runways.Length, chart.Strips.Length);
        Assert.Equal(runways.Length * 2, chart.Labels.Length);
        Assert.Equal(0, chart.MissingLabels);
        Assert.Equal(chart.Labels.ToArray(), Create(0, 0, runways.Reverse()).Labels.ToArray());
        foreach (var label in chart.Labels)
        {
            Assert.True(double.Hypot(Math.Abs(label.Center.X) + label.Width / 2,
                Math.Abs(label.Center.Y) + label.Height / 2) <= Radius);
            Assert.DoesNotContain(chart.Labels, other => other != label &&
                Math.Abs(label.Center.X - other.Center.X) < (label.Width + other.Width) / 2 &&
                Math.Abs(label.Center.Y - other.Center.Y) < (label.Height + other.Height) / 2);
            foreach (var outline in chart.Strips.Where(r => r.Runway.HeadingDegreesTrue is 90 or 180))
            {
                var c = outline.Corners;
                Assert.True(label.Center.X + label.Width / 2 <= c.Min(p => p.X) ||
                    label.Center.X - label.Width / 2 >= c.Max(p => p.X) ||
                    label.Center.Y + label.Height / 2 <= c.Min(p => p.Y) ||
                    label.Center.Y - label.Height / 2 >= c.Max(p => p.Y));
            }
        }
    }

    [Fact]
    public void Longest_identified_does_not_depend_on_list_order_or_unknown_ids()
    {
        var a = Runway("04/22", 0, 0, 40, 2600, 55);
        var b = Runway("09/27", 0, 0, 90, 2600, 55);
        var missingEnd = Runway("/18", 0, 0, 40, 3600, 55);
        var chart = Create(0, 0, [missingEnd, b, a]);
        Assert.Equal(a, chart.LongestIdentified);
        Assert.Equal(a, Create(0, 0, [a, b, missingEnd]).LongestIdentified);
        Assert.Equal(3, chart.Strips.Length);
        Assert.Equal(5, chart.Labels.Length);
        Assert.Equal(1, chart.MissingLabels);
        Assert.Contains(chart.Labels, l => l.Ident == "18");
    }

    [Fact]
    public void Unverified_geometry_is_not_drawn_but_known_pair_and_length_remain_usable()
    {
        var a = Runway("05/23", double.NaN, 0, 50, 1800, 30);
        var b = Runway("04/22", 0, 0, 40, 2600, 0);
        var c = Runway("09/27", 0, 0, 90, 1600, 45);
        var chart = Create(0, 0, [a, b, c]);
        Assert.Equal(c, Assert.Single(chart.Strips).Runway);
        Assert.Equal(b, chart.LongestIdentified);
        Assert.Equal(2, chart.MissingGeometry);
        Assert.Empty(Create(0, 0, []).Strips);
    }

    [Fact]
    public void Readable_width_leaves_a_gap_in_close_parallel_runways()
    {
        var a = Runway("09L/27R", .0004, 0, 90, 3000, 10);
        var b = Runway("27L/09R", 0, 0, 270, 2500, 20);
        var single = Assert.Single(Create(0, 0, [a]).Strips);
        Assert.Equal(6.4, Distance(single.Corners[0], single.Corners[1]), 8);
        var strips = Create(0, 0, [a, b]).Strips;
        Assert.Equal(1.2, Distance(strips[0].Corners[1], strips[0].Corners[2]) /
            Distance(strips[1].Corners[1], strips[1].Corners[2]), 8);
        Assert.InRange(strips[1].Corners.Min(p => p.Y) - strips[0].Corners.Max(p => p.Y), .6999, .8);
    }

    [Fact]
    public void Displaced_threshold_paint_and_arrow_leave_the_real_footprint_and_end_ids_unchanged()
    {
        var runway = Runway("09L/27R", 0, 0, 90, 1800, 45) with { Surface = 4, SecondaryThresholdMeters = 0 };
        var before = Create(0, 0, [runway]);
        var chart = Create(0, 0, [runway with { PrimaryThresholdMeters = 230 }]);
        var strip = Assert.Single(chart.Strips);
        Assert.Equal(before.Strips[0].Corners.ToArray(), strip.Corners.ToArray());
        Assert.Equal(before.Labels.ToArray(), chart.Labels.ToArray());
        double start = strip.Corners.Min(p => p.X);
        double threshold = start + (strip.Corners.Max(p => p.X) - start) * 230 / 1800;
        bool AtThreshold(Point p) => Math.Abs(p.X - threshold) < 1e-8;
        Assert.Contains(strip.Paint, s => AtThreshold(s.Start) && AtThreshold(s.End));
        Assert.Contains(strip.Paint, s => s.Start.X > start && s.End.X < threshold &&
            Math.Abs(s.Start.Y - s.End.Y) > .5); // chevron before the landing threshold
        var dashes = strip.Paint.Where(s => s.Start.X >= threshold && Math.Abs(s.Start.Y) < 1e-8 &&
            Math.Abs(s.End.Y) < 1e-8).ToArray();
        Assert.True(dashes.Length > 2);
        Assert.True(dashes[1].Start.X > dashes[0].End.X + 2.5);
        Assert.DoesNotContain(before.Strips[0].Paint, s => s.Start.X < start + 5 || s.End.X < start + 5);
    }

    [Fact]
    public void A_wide_paved_runway_shows_threshold_stripes_and_impossible_threshold_pairs_do_not()
    {
        var runway = Runway("09/27", 0, 0, 90, 1300, 160) with { Surface = 0, PrimaryThresholdMeters = 0 };
        var strip = Assert.Single(Create(0, 0, [runway]).Strips);
        var left = strip.Corners.Min(p => p.X);
        Assert.True(strip.Paint.Count(s => s.Start.X > left && s.End.X < left + 4 &&
            Math.Abs(s.Start.Y) > 1e-8 && Math.Abs(s.Start.Y - s.End.Y) < 1e-8) >= 8);
        var impossible = Assert.Single(Create(0, 0,
            [runway with { PrimaryThresholdMeters = 720, SecondaryThresholdMeters = 690 }]).Strips);
        Assert.Empty(impossible.Paint);
        Assert.Equal(4, impossible.Borders.Length);
    }

    [Theory]
    [InlineData(0, Material.Concrete, true)]
    [InlineData(4, Material.Asphalt, true)]
    [InlineData(10, Material.OtherHard, true)]
    [InlineData(1, Material.Grass, false)]
    [InlineData(12, Material.Dirt, false)]
    [InlineData(2, Material.Water, false)]
    [InlineData(-1, Material.Unknown, false)]
    public void The_surface_changes_material_and_only_paved_runways_get_paint(int code, Material material, bool paved)
    {
        var runway = Runway("09/27", 0, 0, 90, 1800, 45) with { Surface = code, PrimaryThresholdMeters = 0 };
        var strip = Assert.Single(Create(0, 0, [runway]).Strips);
        Assert.Equal(material, strip.Surface);
        Assert.Equal(paved, !strip.Paint.IsEmpty);
    }

    [Fact]
    public void Crossing_pavements_are_filled_but_borders_and_paint_do_not_cut_across_the_junction()
    {
        var a = Runway("09/27", 0, 0, 90, 1800, 45) with { Surface = 4 };
        var b = Runway("18/36", 0, 0, 180, 1600, 45) with { Surface = 0 };
        var chart = Create(0, 0, [a, b]);
        Assert.Equal(4, chart.Labels.Length);
        foreach (var strip in chart.Strips)
        {
            Assert.Equal(4, strip.Corners.Length);
            Assert.Equal(6, strip.Borders.Length);
            Assert.NotEmpty(strip.Paint);
            foreach (var segment in strip.Borders.Concat(strip.Paint))
            {
                var axis = strip.Runway == a
                    ? (segment.Start.X, segment.End.X) : (segment.Start.Y, segment.End.Y);
                Assert.True(axis.Item1 * axis.Item2 > 0);
                Assert.True(Math.Min(Math.Abs(axis.Item1), Math.Abs(axis.Item2)) >= 3.2 - 1e-8);
            }
        }
    }

    private static CivilRunway Runway(string ident, double latitude, double longitude, double heading, double length, double width) =>
        new(ident, heading, length) { Latitude = latitude, Longitude = longitude, WidthMeters = width };

    private static double Distance(Point a, Point b) => double.Hypot(a.X - b.X, a.Y - b.Y);
}
