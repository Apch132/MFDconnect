using static System.Math;
using MFDConnect.Core.Radar;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Map;

public readonly record struct HsiGuidance(string Source, double? Course, double? Deviation, string Direction)
{
    // Both needle deflections are scaled by the simulator. No fix is not a centered CDI.
    public static HsiGuidance Read(AircraftNavigation navigation, AircraftRadios? radios)
    {
        var mode=navigation.GpsModeLabel;
        string? source=mode.Quality==TelemetryValueQuality.Current ? mode.Value : null;
        static double? Needle(TelemetryValue<double> v) =>
            v.Quality==TelemetryValueQuality.Current && double.IsFinite(v.Value) ? Clamp(v.Value/127,-1,1) : null;
        static double? Bearing(TelemetryValue<double> v) =>
            v.Quality==TelemetryValueQuality.Current && v.Value is >=0 and <=360 ? v.Value : null;
        if (source=="GPS")
        {
            var wp=navigation.NextWaypointIdent;
            bool leg=wp.Quality==TelemetryValueQuality.Current && !string.IsNullOrWhiteSpace(wp.Value);
            var track=radios==null ? null : Bearing(radios.GpsWpDesiredTrackDegrees);
            return new("GPS",!leg && track==0 ? null : track,
                leg && radios!=null ? Needle(radios.GpsCdiNeedle) : null,leg ? "TO" : "");
        }
        if (source=="NAV1")
        {
            string flag=radios?.NavToFrom is { Quality:TelemetryValueQuality.Current } tf
                ? tf.Value switch { 1=>"TO",2=>"FROM",_=>"" } : "";
            return new("NAV1",radios==null ? null : Bearing(radios.NavObsDegrees),
                flag.Length!=0 && radios!=null ? Needle(radios.NavCdi) : null,flag);
        }
        return new("SRC —",null,null,"");
    }

    public static string Degrees(double? value,bool north360=false)
    {
        if (value is not double d || !double.IsFinite(d)) return "—";
        int course=((int)Round(d)%360+360)%360;
        return (course==0 && north360 ? 360 : course).ToString("000")+"°";
    }

    // True-heading map, magnetic rose and course.
    public static (double X,double Y) Project(TerrainView view,double range,double lat,double lon)
    {
        var (s,c)=SinCos(view.Heading*PI/180);
        double e=60*IEEERemainder(lon-view.Lon,360)*Cos(view.Lat*PI/180);
        double n=60*(lat-view.Lat);
        return ((e*c-n*s)*132/range,-(e*s+n*c)*132/range);
    }

    public static (double X,double Y,double U,double V)? Clip(double x,double y,double u,double v)
    {
        double dx=u-x,dy=v-y,length=dx*dx+dy*dy;
        if (!(length>1e-8)) return null;
        double dot=x*dx+y*dy,cross=x*dy-y*dx;
        double disc=130*130*length-cross*cross;
        if (!(disc>0)) return null;
        double from=Max(0,(-dot-Sqrt(disc))/length),to=Min(1,(-dot+Sqrt(disc))/length);
        if (!(from<to)) return null;
        return (x+from*dx,y+from*dy,x+to*dx,y+to*dy);
    }
}
