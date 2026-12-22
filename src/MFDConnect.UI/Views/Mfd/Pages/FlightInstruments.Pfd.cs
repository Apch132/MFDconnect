using MFDConnect.Core.Map;
using MFDConnect.Core.Radar;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Telemetry;
using static MFDConnect.Core.Map.HsiGuidance;
using static System.Math;

namespace MFDConnect.UI.Views.Mfd.Pages;

internal sealed partial class FlightInstruments
{
    private void Chip(double x,double y,double width,string value,double size,uint color,double opacity=.75)
    {
        Box(x-width/2,y-size*.72,width,size*1.44,Black,opacity);
        Text(x,y,value,size,color,width-2);
    }

    private void Mark(double x,double y,double u,double v,uint color,double width)
    {
        Stroke(x,y,u,v,Black,width+2.4);
        Stroke(x,y,u,v,color,width);
    }

    private void Pfd(AircraftState s,TerrainView? view,double? pitch,double? bank,string svs,string? status)
    {
        var ap=s.Systems?.Autopilot;
        if(pitch is double p && bank is double b) Attitude(p,b);
        else Chip(384,288,110,"ATT",30,Amber);
        Tape(119,Value(s.Speeds.IndicatedAirspeedKnots),10,"IAS","TAS "+Num(Value(s.Speeds.TrueAirspeedKnots)));
        Tape(607,Value(s.Altitude.IndicatedAltitudeFeet),100,ap==null?"ALT":Num(Value(ap.SelectedAltitudeFeet)),
            Num(Value(s.Environment.AltimeterSettingMillibars))+" HPA");
        var vs=Value(s.Speeds.VerticalSpeedFeetPerMinute);
        Box(661,132,34,320,Navy,.72);
        for(int j=-2;j<=2;j++) Text(679,288-65*j,Abs(j).ToString(),14);
        if(vs is double rate)
        {
            double y=Clamp(288-.065*rate,133,451);
            Mark(662,y,691,y,Green,4);
        }
        Chip(682,117,48,Num(vs is >-.5 and <.5 ? 0 : vs),14,Green);

        // Independent annunciations leave the sky continuous behind the bezel.
        string? lateral=ap==null ? null : Flag(ap.ApproachHold)=="ON" ? "APR" :
            Flag(ap.Nav1Lock)=="ON" ? "NAV" : Flag(ap.HeadingLock)=="ON" ? "HDG" : null;
        string? vertical=ap==null ? null : Flag(ap.GlideslopeHold)=="ON" ? "GS" :
            Flag(ap.AltitudeLock)=="ON" ? "ALT" : Flag(ap.VerticalHold)=="ON" ? "VS "+Num(Value(ap.SelectedVerticalSpeedFpm)) : null;
        if(lateral!=null) Chip(243,53,88,lateral,18,Green);
        Chip(334,53,92,"AP "+(ap==null?"—":Flag(ap.Master)),18,ap!=null && Flag(ap.Master)=="ON"?Green:White);
        Chip(434,53,92,"FD "+(ap==null?"—":Flag(ap.FlightDirector)),18,ap!=null && Flag(ap.FlightDirector)=="ON"?Green:White);
        if(vertical!=null) Chip(538,53,112,vertical,18,Green);

        Box(70,520,162,143,Navy,.70);
        Box(536,520,162,143,Navy,.70);
        Text(151,542,"WIND",15,Cyan);
        Text(151,572,Degrees(Value(s.Environment.WindDirectionDegreesTrue))+" / "+Num(Value(s.Environment.WindVelocityKnots))+" KT",18,White,160);
        Text(151,605,"GS  "+Num(Value(s.Speeds.GroundSpeedKnots))+" KT",18,White,160);
        Stroke(81,624,221,624,Rule,1);
        Text(151,644,svs,15,svs is "SVS ON" or "SVS OFF"?Cyan:Amber);
        var fix=s.Navigation.NextWaypointIdent;
        var guidance=HsiGuidance.Read(s.Navigation,s.Systems?.Radios);
        uint color=guidance.Source=="NAV1"?Green:guidance.Source=="GPS"?Pink:White;
        Text(617,542,fix.Quality==TelemetryValueQuality.Current?fix.Value??"—":"—",18,Pink,145);
        Text(617,572,Num(Value(s.Navigation.DistanceToWaypointNauticalMiles),"0.0")+" NM",18,White,160);
        Text(617,605,"DTK "+Degrees(s.Systems==null?null:Value(s.Systems.Radios.GpsWpDesiredTrackDegrees)),18);
        Stroke(547,624,687,624,Rule,1);
        Text(617,644,_pip==0?"PiP OFF":(_pip==1?"MAP ":"TERR ")+_range+" NM",15,Cyan);
        if(status!=null) Chip(617,686,138,status,15,Amber);
        if(_pip==1)
        {
            if(view is { } pos) MiniMap(s,pos);
            if(_catalog?.Active is { IsAvailable:true } provider)
                Chip(384,720,366,provider.Attribution,12,White,.62);
        }
        double? selected=ap==null ? null : Value(ap.SelectedHeadingDegrees);
        Chip(238,423,112,"HDG "+Degrees(selected,true),18,Cyan);
        Chip(491,423,116,"CRS "+Degrees(guidance.Course,true),18,color);
        Chip(237,457,86,guidance.Source,17,color);
        if(guidance.Source!="SRC —")
            Chip(504,457,75,guidance.Deviation==null?"CDI —":guidance.Direction,15,guidance.Deviation==null?Amber:color);
        if(Value(s.Attitude.HeadingMagneticDegrees) is double h) Hsi(h,selected,guidance,color);
        else Chip(384,570,100,"HDG",23,Amber);
    }

    private void Attitude(double pitch,double bank)
    {
        var (sn,c)=SinCos(-bank*D);
        void Ladder(double x,double y,double u,double v,uint color=White,double w=1.8) =>
            Mark(384+x*c-y*sn,288+x*sn+y*c,384+u*c-v*sn,288+u*sn+v*c,color,w);
        for(int i=-36;i<=36;i++)
        {
            double degrees=i*2.5;
            if(Abs(pitch-degrees)>11) continue;
            double y=PfdScene.Focal*Tan((pitch-degrees)*D);
            if(i==0 || Abs(y)<9) continue;
            int width=i%4==0?55:i%2==0?29:14;
            if(i>0) Ladder(-width,y,width,y);
            else for(int x=-width;x<width;x+=14) Ladder(x,y,Min(x+9,width),y);
            if(i%4!=0) continue;
            for(int sign=-1;sign<=1;sign+=2)
            {
                Ladder(sign*width,y,sign*width,y+Sign(i)*6);
                double tx=384+sign*74*c-y*sn,ty=288+sign*74*sn+y*c;
                if(ty<391) Chip(tx,ty,29,Abs(degrees).ToString("0"),15,White,.40);
            }
        }
        if(Abs(pitch)<80)
        {
            double y=PfdScene.Focal*Tan(pitch*D);
            // Clip the zero line to the instrument opening between the tapes.
            double low=-620,high=620;
            void ClipAxis(double at,double step,double first,double last)
            {
                if(Abs(step)<.00001)
                {
                    if(at<first || at>last) high=low-1;
                    return;
                }
                double a=(first-at)/step,b=(last-at)/step;
                low=Max(low,Min(a,b));
                high=Min(high,Max(a,b));
            }
            ClipAxis(384-y*sn,c,174,552);
            ClipAxis(288+y*c,sn,84,396);
            if(low<high) Ladder(low,y,high,y,White,1.5);
        }
        for(int j=-60;j<=60;j+=5)
        {
            if(Abs(j)>30 && Abs(j)!=45 && Abs(j)!=60 || Abs(j) is 5 or 15 or 25) continue;
            var (sx,cy)=SinCos(j*D);
            double radius=j%30==0?169:177;
            Mark(384+radius*sx,288-radius*cy,384+190*sx,288-190*cy,White,j%30==0?3:2);
        }
        // The bank scale is fixed against the aircraft; its index follows the horizon.
        // At extreme bank the index stops at the last graduated mark.
        var (left,tip,right)=PfdRollIndex.Triangle(bank);
        Mark(left.X,left.Y,tip.X,tip.Y,Amber,3);
        Mark(tip.X,tip.Y,right.X,right.Y,Amber,3);
        Mark(right.X,right.Y,left.X,left.Y,Amber,3);
        for(int sign=-1;sign<=1;sign+=2)
        {
            Mark(384,288,384+sign*69,318,0xffdf36,6);
            Mark(384+sign*91,288,384+sign*143,288,0xffdf36,6);
        }
    }

    private void Hsi(double heading,double? selected,HsiGuidance guide,uint color)
    {
        for(int j=0;j<360;j+=5)
        {
            var (dx,cy)=SinCos((j-heading)*D);
            double r=j%10==0?119:127;
            Mark(384+dx*r,570-cy*r,384+dx*133,570-cy*133,White,j%10==0?2:1.3);
            if(j%30==0)
            {
                string label=j%90==0?"NESW"[j/90].ToString():(j/10).ToString();
                Chip(384+dx*103,570-cy*103,24,label,17,White,_pip==0?0:.74);
            }
        }
        void Local(double bearing,double x,double y,double u,double v,uint ink,double width)
        {
            var (s,c)=SinCos((bearing-heading)*D);
            Mark(384+x*c-y*s,570+x*s+y*c,384+u*c-v*s,570+u*s+v*c,ink,width);
        }
        if(selected is double bug)
        {
            for(int sign=-1;sign<=1;sign+=2)
            {
                Local(bug,0,-122,sign*7,-132,Cyan,4);
                Local(bug,sign*7,-132,sign*15,-132,Cyan,4);
                Local(bug,sign*15,-132,sign*15,-121,Cyan,4);
            }
        }
        if(guide.Course is double course)
        {
            // Fixed head and tail. The CDI bar alone translates perpendicular to the course.
            Local(course,0,-88,0,-43,color,4);
            Local(course,0,43,0,88,color,4);
            for(int sign=-1;sign<=1;sign+=2)
            {
                Local(course,0,-88,sign*11,-69,color,4);
                for(int k=1;k<=2;k++)
                    Local(course,sign*26*k,-2.5,sign*26*k,2.5,White,4);
            }
            if(guide.Deviation is double deflection)
            {
                double offset=52*deflection;
                Local(course,offset,-43,offset,43,color,4);
            }
        }
        Mark(384,547,384,594,White,4);
        Mark(360,567,408,567,White,4);
        Mark(374,591,394,591,White,3);
        Chip(384,414,88,Degrees(heading),23,White,.95);
        Mark(377,431,384,438,White,2);
        Mark(384,438,391,431,White,2);
    }

    private void MiniMap(AircraftState s,TerrainView view)
    {
        var route=ReadRoute(s);
        var map=route.Map(view,_range);
        // Dark casing and magenta active leg above the basemap; HSI symbology
        // is still drawn afterwards. No dependency on visible endpoints.
        foreach(var leg in map.Legs.OrderBy(l=>l.Active))
            Mark(384+leg.X,570+leg.Y,384+leg.U,570+leg.V,leg.Active?Pink:0xb997ff,leg.Active?3.6:2.4);
        int labels=0;
        foreach(var fix in map.Fixes.OrderByDescending(f=>f.Active).Take(24))
        {
            var color=fix.Active?Pink:Cyan;
            Box(380+fix.X,566+fix.Y,8,8,Black);
            Box(381+fix.X,567+fix.Y,6,6,color);
            if(labels<4 && double.Hypot(Abs(fix.X)+29,Abs(fix.Y-12)+8)<105 &&
                double.Hypot(fix.X,fix.Y)>27)
            {
                Chip(384+fix.X,558+fix.Y,56,fix.Label,12,color);
                labels++;
            }
        }
        if(route.Rows.Count>0 && map.Legs.Length==0 && map.Fixes.Length==0)
            Chip(384,657,126,"FPL OUT OF RANGE",11,Amber);
    }
}
