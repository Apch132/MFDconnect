using Windows.Foundation;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Gauges;

/// <summary>
/// Builds arc PathGeometry for gauge tracks / fills. Presentation geometry only.
/// </summary>
internal static class GaugeArcGeometry
{
    public static PathGeometry CreateArc(Point center, double radius, double startDegrees, double sweepDegrees)
    {
        var geometry = new PathGeometry();
        if (radius <= 0 || Math.Abs(sweepDegrees) < 0.01)
        {
            return geometry;
        }

        var start = PointOnCircle(center, radius, startDegrees);
        var end = PointOnCircle(center, radius, startDegrees + sweepDegrees);
        var figure = new PathFigure
        {
            StartPoint = start,
            IsClosed = false,
            IsFilled = false,
        };
        figure.Segments.Add(new ArcSegment
        {
            Point = end,
            Size = new Size(radius, radius),
            IsLargeArc = Math.Abs(sweepDegrees) > 180d,
            SweepDirection = sweepDegrees >= 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise,
            RotationAngle = 0,
        });
        geometry.Figures.Add(figure);
        return geometry;
    }

    public static Point PointOnCircle(Point center, double radius, double degrees)
    {
        var radians = degrees * Math.PI / 180d;
        return new Point(
            center.X + (radius * Math.Cos(radians)),
            center.Y + (radius * Math.Sin(radians)));
    }
}
