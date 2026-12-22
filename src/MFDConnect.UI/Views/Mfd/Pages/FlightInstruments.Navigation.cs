using MFDConnect.Core.Map;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Map;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.Globalization;
using static System.Math;
using static MFDConnect.Core.Map.HsiGuidance;

namespace MFDConnect.UI.Views.Mfd.Pages;

internal sealed partial class FlightInstruments
{
    private readonly ICivilAirportSource? _airports;
    private readonly ISimulatorCommandPort? _commands;
    private CancellationTokenSource? _navigationLife;
    private string? _selectedFix,_selectedAirport;
    private int _selected;
    private CivilAirport? _airport;
    private (CivilAirport Airport,double Nm,double Bearing)[] _nearest=[];
    private CivilAirport? _chartedAirport;
    private NearestRunwayChart.Layout? _runwayChart;
    private Canvas? _runwayDiagram;
    private NearestRunwayChart.Layout? _drawnRunwayChart;
    private Microsoft.UI.Xaml.Controls.TextBlock? _nameMeasure;
    private readonly Dictionary<(string Name,double Width,bool Bold),(string First,string? Second,int Size)> _nameLayouts=[];
    private CivilFlightPlan? _route;
    private bool _procedures,_tuneBusy,_tuneAvailable;
    private uint? _tuneTarget,_verifiedTowerHz;
    private DateTimeOffset? _comSampleAt,_tuneAfterSample;
    private long _tuneUntil;
    private string? _tuneStatus,_tunedAirport;
    internal event Action? NavigationSoftkeysChanged;
    private const uint Muted=0x9caec2, SelectedBg=0x163e58;
    private bool IsNavigationPage=>_key is MfdPageKey.FlightPlan or MfdPageKey.Waypoints;

    private void OpenNavigation()
    {
        _selectedFix=_selectedAirport=null; _selected=0; _procedures=false;
        _navigationLife=new();
    }
    private void CloseNavigation()
    {
        _navigationLife?.Cancel(); _navigationLife?.Dispose(); _navigationLife=null;
        _tuneBusy=_tuneAvailable=false; _tuneTarget=_verifiedTowerHz=null; _tuneStatus=_tunedAirport=null;
        _chartedAirport=null; _runwayChart=null;
    }
    internal bool IsSoftkeyAvailable(string? id)=>id switch
    {
        "civil.direct" or "civil.activate"=>false, // read-only EFB bridge, no cockpit write authority
        "civil.tune"=>_tuneAvailable,
        _=>true
    };
    private void NavigationAction(string id)
    {
        if(id=="civil.proc" && _key==MfdPageKey.FlightPlan) _procedures=!_procedures;
        if(id is "civil.up" or "civil.down")
        {
            int count=_key==MfdPageKey.FlightPlan ? _route?.Rows.Count??0 : _nearest.Length;
            _selected=Clamp(_selected+(id=="civil.up"?-1:1),0,Max(0,count-1));
            if(count>0)
            {
                if(_key==MfdPageKey.FlightPlan) _selectedFix=_route!.Rows[_selected].Point.PointId;
                else { _selectedAirport=_nearest[_selected].Airport.Key; if(_tuneTarget==null && !_tuneBusy) _tuneStatus=null; }
            }
        }
        if(id=="civil.tune" && _key==MfdPageKey.Waypoints)
        {
            Paint(); // validate current position, selection and freshness before sending
            if(_tuneAvailable) _=Tune();
            return;
        }
        Paint();
    }

    private async Task Tune()
    {
        var life=_navigationLife;
        if(life==null || _commands==null || _airport==null || !_tuneAvailable || _verifiedTowerHz is not uint hz) return;
        _tuneBusy=true; _tuneStatus="SENDING COM1 STBY"; _tuneTarget=null;
        _tunedAirport=_airport.Key; _tuneAfterSample=_comSampleAt;
        Paint();
        try
        {
            var result=await _commands.ExecuteAsync(new("civil.com1.standby.hz",
                new Dictionary<string,string>{{"hz",hz.ToString(CultureInfo.InvariantCulture)}}),life.Token);
            if(life!=_navigationLife) return;
            _tuneStatus=result.Succeeded?"WAITING FOR COM1":"TUNE N/A";
            if(result.Succeeded) { _tuneTarget=hz; _tuneUntil=Environment.TickCount64+4000; }
        }
        catch(OperationCanceledException) { }
        catch(Exception ex)
        {
            System.Diagnostics.Trace.WriteLine(ex);
            if(life==_navigationLife) _tuneStatus="TUNE FAILED";
        }
        finally { if(life==_navigationLife) { _tuneBusy=false; Paint(); } }
    }

    private static bool Current(AircraftState? state)=>state!=null &&
        DateTimeOffset.UtcNow-(state.Metadata.SourceCapturedAtUtc??state.Metadata.PublishedAtUtc)<=TimeSpan.FromSeconds(2);
    private CivilFlightPlan ReadRoute(AircraftState? state)
    {
        var nav=Current(state)?state?.Navigation:null;
        return new(_plan?.FlightPlan,
            nav?.NextWaypointIdent is {Quality:TelemetryValueQuality.Current} fix ? fix.Value:null,
            nav==null?null:Value(nav.DistanceToWaypointNauticalMiles),
            nav==null || state?.Systems==null?null:Value(state.Systems.Radios.GpsNextLatitude),
            nav==null || state?.Systems==null?null:Value(state.Systems.Radios.GpsNextLongitude));
    }

    private void Left(double x,double y,double width,string value,double size=19,uint ink=White,bool bold=false)=>
        Text(x+width/2,y,value,size,ink,width,TextAlignment.Left,bold);
    private void Right(double x,double y,double width,string value,double size=19,uint ink=White,bool bold=false)=>
        Text(x-width/2,y,value,size,ink,width,TextAlignment.Right,bold);
    private void Outline(double x,double y,double w,double h,uint ink)
    {
        Stroke(x,y,x+w,y,ink,1.5);Stroke(x+w,y,x+w,y+h,ink,1.5);
        Stroke(x+w,y+h,x,y+h,ink,1.5);Stroke(x,y+h,x,y,ink,1.5);
    }
    private void Highlight(double x,double y,double w,double h)
    {
        Box(x,y,w,h,SelectedBg); Outline(x,y,w,h,Cyan);
    }
    private void Circle(double x,double y,double r,uint ink,double width=1.5,int steps=32)
    {
        for(int i=0;i<steps;i++)
        {
            var (s,c)=SinCos(i*2*PI/steps);var (t,d)=SinCos((i+1)*2*PI/steps);
            Stroke(x+r*s,y+r*c,x+r*t,y+r*d,ink,width);
        }
    }
    private void NavTitle(string title,string subtitle)
    {
        Box(0,0,768,38,Black);
        Left(76,71,300,title,26,White,true);
        Right(692,71,295,subtitle,18,Cyan,true);
        Stroke(73,98,695,98,Rule,2);
    }
    private void Strip(string label,string value,uint ink=Green)
    {
        Stroke(73,666,695,666,Rule);
        Left(76,696,310,label,17,Muted);
        Right(692,696,308,value,19,ink,true);
    }
    private void NavigationPage(AircraftState? state)
    {
        if(!Current(state)) state=null;
        if(_key==MfdPageKey.FlightPlan) FlightPlanPage(state);
        else NearestPage(state);
    }

    private void FlightPlanPage(AircraftState? s)
    {
        _route=ReadRoute(s); var rows=_route.Rows; int count=rows.Count,active=_route.Active;
        NavTitle(_procedures?"PROCEDURES":"FLIGHT PLAN",
            (_route.Departure??"—")+"  →  "+(_route.Arrival??"—"));
        var zulu=s?.Time.ZuluTime;
        DateTimeOffset? utc=zulu is {Quality:TelemetryValueQuality.Current} date?date.Value:null;
        double? gs=s==null?null:Value(s.Speeds.GroundSpeedKnots);
        string Eta(double? nm)
        {
            if(utc==null || nm==null || gs is not >1 || nm/gs>168) return "—";
            return utc.Value.AddHours(nm.Value/gs.Value).ToString("HH:mm:ss",CultureInfo.InvariantCulture);
        }

        if(_procedures)
        {
            var procs=rows.Select(r=>r.Point).Where(p=>!string.IsNullOrEmpty(p.Procedure)).ToArray();
            int i=0;
            foreach(var proc in procs.Take(6))
            {
                int y=175+i++*75;
                Box(79,y-30,610,60,Black); Outline(79,y-30,610,60,Rule);
                Left(101,y,350,proc.Procedure!,22,White,true);
                Right(663,y,190,(proc.Role=="DEP"?"SID":"STAR")+"  /  EFB",16,Cyan);
            }
            if(procs.Length==0) Text(384,315,"NO PROCEDURE DATA",22,Amber,480);
            Text(384,580,"READ ONLY  /  PROC TO RETURN",16,Muted,540);
            Strip("EFB ROUTE","PROCEDURE LOAD N/A",Amber);
            return;
        }

        Text(170,134,"FIX",16,Muted);Text(370,134,"DTK T",16,Muted);
        Text(484,134,"NM",16,Muted);Text(620,134,"ETA UTC",16,Muted);
        if(count==0) Text(384,310,"NO FLIGHT PLAN",24,Amber,460);
        int index=rows.ToList().FindIndex(r=>r.Point.PointId==_selectedFix);
        _selected=index>=0?index:Clamp(active>=0?active:_selected,0,Max(0,count-1));
        if(count>0) _selectedFix=rows[_selected].Point.PointId;
        int offset=Clamp(_selected-4,0,Max(0,count-6));
        for(int i=offset;i<Min(count,offset+6);i++)
        {
            var row=rows[i];int y=181+(i-offset)*62;
            uint color=i==active?Pink:active>=0 && i<active?Muted:White;
            if(i==_selected) Highlight(80,y-27,608,54);
            if(i>offset && row.LegNm.HasValue) Stroke(107,y-62,107,y,i==active?Pink:Muted,3);
            Box(101,y-6,12,12,Black);
            Circle(107,y,6,color,2,12);
            if(i==active)
            {
                Stroke(99,y-21,107,y-10,Pink,4);Stroke(115,y-21,107,y-10,Pink,4);
            }
            Stroke(132,y+30,685,y+30,Rule,1);
            Left(143,y,182,row.Point.Ident??"FIX",23,color,true);
            Text(370,y,Degrees(row.Track),21,color,94);
            Text(484,y,Num(row.LegNm,"0.0"),21,color,100);
            Text(620,y,Eta(row.RemainingNm),20,color,116);
        }
        string procedures=string.Join(" / ",rows.Select(r=>r.Point.Procedure).OfType<string>().Distinct());
        Left(88,557,330,procedures.Length>0?procedures:active>=0?"ENROUTE  /  "+_route.Status:count>0?"ACTIVE FIX N/A  /  "+_route.Status:_route.Status,15,Cyan);
        Right(680,557,230,count==0?"—":$"{_selected+1} OF {count}",15,Muted);
        VerticalProfile(s,_route);
        Strip("REMAINING   "+Num(_route.RemainingNm,"0.0")+" NM",
            "ETE   "+(gs>1 && _route.RemainingNm is double nm?Num(nm*60/gs):"—")+" MIN");
    }

    private void VerticalProfile(AircraftState? s,CivilFlightPlan route)
    {
        var rows=route.Rows;
        var heights=rows.Select(r=>r.Point.PlannedAltitudeFeet??r.Point.FieldElevationFeet).ToArray();
        bool hasPlanned=rows.Any(r=>r.Point.PlannedAltitudeFeet.HasValue);
        var values=heights.OfType<double>().Where(double.IsFinite).ToList();
        if(route.CruiseFeet is double cruise) values.Add(cruise);
        if(values.Count==0)
        {
            Box(88,581,592,66,Black); Outline(88,581,592,66,Rule);
            Text(384,609,"VERTICAL PROFILE  /  NO PLANNED ALTITUDE",15,Amber,560);
            return;
        }
        double low=Floor(values.Min()/1000)*1000,high=Max(low+1000,Ceiling(values.Max()/1000)*1000);
        const double left=120,right=659,top=584,bottom=641;
        double Y(double h)=>bottom-Clamp((h-low)/(high-low),0,1)*(bottom-top);
        bool distance=route.TotalNm is >0;
        double X(int i)=>left+(right-left)*(distance?rows[i].PlannedNm.GetValueOrDefault()/route.TotalNm!.Value:i/(double)Max(1,rows.Count-1));
        Stroke(left,bottom,right,bottom,Rule);
        Stroke(left,top,right,top,Rule,.8);
        Right(left-5,top,40,Num(high),11,Muted);
        Right(left-5,bottom,40,Num(low),11,Muted);
        if(route.CruiseFeet is double h)
        {
            double y=Y(h);
            for(double x=left;x<right;x+=12) Stroke(x,y,Min(x+7,right),y,Cyan,1.5);
            Chip(468,575,205,"CRZ "+Num(h)+" FT",12,Cyan);
        }
        for(int i=0;i<rows.Count;i++)
        {
            if(heights[i] is not double a) continue;
            uint color=i==route.Active?Pink:Cyan; double x=X(i),y=Y(a);
            Box(x-3,y-3,6,6,color);
            if(hasPlanned && i>0 && heights[i-1] is double prev && rows[i].LegNm.HasValue &&
                (rows[i-1].Point.PlannedAltitudeFeet.HasValue || rows[i].Point.PlannedAltitudeFeet.HasValue))
                Stroke(X(i-1),Y(prev),x,y,color,2.6);
        }
        if(distance && route.Active>0 && route.Active<rows.Count &&
            rows[route.Active].LegNm is >0 && rows[route.Active].RemainingNm is double remaining &&
            s!=null && Value(s.Altitude.IndicatedAltitudeFeet) is double aircraft)
        {
            double fraction=Clamp(1-remaining/rows[route.Active].LegNm!.Value,0,1);
            double x=X(route.Active-1)+(X(route.Active)-X(route.Active-1))*fraction,y=Y(aircraft);
            Stroke(x-6,y+4,x,y-5,White,2);Stroke(x,y-5,x+6,y+4,White,2);
        }
        Left(88,657,560,!hasPlanned?"LEG ALT N/A  /  FIELD MARKERS":distance?"ALT FT  /  DIST NM":"ALT FT  /  FIX SEQUENCE (PARTIAL)",11,Muted);
    }

    private void NearestPage(AircraftState? s)
    {
        double? lat=s==null?null:Value(s.Position.LatitudeDegrees),lon=s==null?null:Value(s.Position.LongitudeDegrees);
        bool position=lat is double a && lon is double o && CivilFlightPlan.Position(a,o);
        var snapshot=_airports?.Snapshot;
        bool fresh=snapshot?.ObservedAt is DateTimeOffset when && DateTimeOffset.UtcNow-when<TimeSpan.FromSeconds(35);
        _nearest=position && fresh && snapshot is { Airports.IsDefaultOrEmpty: false } ?
            snapshot.Airports.Where(airport=>CivilFlightPlan.Position(airport.Latitude,airport.Longitude)).Select(airport=>{
                var g=CivilFlightPlan.Inverse(lat!.Value,lon!.Value,airport.Latitude,airport.Longitude);
                return (Airport:airport,Nm:g.Nm,Bearing:g.Track);
            }).OrderBy(x=>x.Nm).ThenBy(x=>x.Airport.Key,StringComparer.Ordinal).ToArray() : [];
        int index=Array.FindIndex(_nearest,r=>r.Airport.Key==_selectedAirport);
        _selected=index>=0?index:Clamp(_selected,0,Max(0,_nearest.Length-1));
        _airport=_nearest.Length>0?_nearest[_selected].Airport:null;
        if(_airport!=null) _selectedAirport=_airport.Key;
        string listState=!position?"NO POSITION":snapshot==null?"AIRPORT DATA N/A":
            snapshot.ObservedAt.HasValue && !fresh?"AIRPORT DATA STALE":
            snapshot.Status is "AIRPORTS" or "AIRPORTS PART"?"NO AIRPORTS":snapshot.Status;
        NavTitle("NEAREST","AIRPORTS  /  "+(_airport==null?"—":$"{_selected+1} OF {_nearest.Length}"));
        Text(512,119,"BRG T",13,Muted);Text(643,119,"NM",13,Muted);
        int offset=Clamp(_selected-1,0,Max(0,_nearest.Length-3));
        if(_nearest.Length==0) Text(384,205,listState,20,Amber,540);
        for(int i=offset;i<Min(_nearest.Length,offset+3);i++)
        {
            var r=_nearest[i];int y=152+57*(i-offset);
            if(i==_selected) Highlight(78,y-26,610,52);
            Left(95,y,98,r.Airport.Ident,22,i==_selected?Cyan:White,true);
            AirportName(198,y,265,r.Airport.Name,r.Airport.DetailAvailable,Muted,false);
            Text(512,y,Degrees(r.Bearing),21,White,90);
            Right(666,y,100,Num(r.Nm,"0.0")+" NM",21,White);
        }
        Stroke(78,313,690,313,Rule);
        if(!ReferenceEquals(_airport,_chartedAirport))
        {
            if(_airport==null || _chartedAirport==null ||
                _airport.Latitude!=_chartedAirport.Latitude || _airport.Longitude!=_chartedAirport.Longitude ||
                _airport.Runways!=_chartedAirport.Runways)
                _runwayChart=_airport==null?null:NearestRunwayChart.Create(_airport.Latitude,_airport.Longitude,
                    _airport.Runways.IsDefaultOrEmpty?[]:_airport.Runways);
            _chartedAirport=_airport;
        }
        bool pending=_airport is { DetailAvailable: false } && (snapshot?.Status is "AIRPORTS LOADING" or "AIRPORTS PART") &&
            (_airport.RunwayState==CivilAirportRunwayState.Unknown || _airport.TowerState==CivilAirportTowerState.Unknown);
        string noRunway=_airport==null?"RWY N/A":_airport.RunwayState switch
        {
            CivilAirportRunwayState.Complete when _airport.Runways.IsDefaultOrEmpty => "NO RUNWAYS",
            CivilAirportRunwayState.Unknown when pending => "RWY LOADING",
            _ => "RWY N/A"
        };
        DrawRunwayDial(_runwayChart,noRunway);

        void Row(int i,string label,string value,uint ink=White)
        {
            int y=366+i*54;
            Left(401,y,118,label,16,Muted); Right(685,y,176,value,19,ink,true);
        }
        var runway=_runwayChart?.LongestIdentified;
        Left(401,366,94,_airport?.Ident??"AIRPORT",16,Muted);
        AirportName(496,366,189,_airport?.Name,_airport?.DetailAvailable==true,White,true);
        Row(1,"RWY",runway==null?_runwayChart?.Strips.Length>0?"ID N/A":"—":
            $"{runway.PrimaryIdent}/{runway.SecondaryIdent}");
        Row(2,"LENGTH",runway==null?"—":Num(runway.LengthMeters)+" M");
        Row(3,"FIELD",_airport is { } ap && double.IsFinite(ap.ElevationFeet)?Num(ap.ElevationFeet)+" FT":"—");
        _verifiedTowerHz=_airport is { TowerState:CivilAirportTowerState.Available, TowerHz: >=118000000 and <=136995000 }
            ? _airport.TowerHz : null;
        string tower=_airport?.TowerState==CivilAirportTowerState.NoTower?"NO TOWER":pending &&
            _airport?.TowerState==CivilAirportTowerState.Unknown?"LOADING":"N/A";
        Row(4,"TWR",_verifiedTowerHz is uint hz?(hz/1000000d).ToString("0.000",CultureInfo.InvariantCulture):tower,
            _verifiedTowerHz.HasValue?Cyan:Muted);

        var com=s?.Systems?.Radios.Com1StandbyMhz;
        double? mhz=com.HasValue && Value(com.Value) is >=118 and <=136.995 ? com.Value.Value : null;
        _comSampleAt=mhz.HasValue?com?.ReceivedAtUtc:null;
        if(_tuneTarget is uint target)
        {
            if(mhz.HasValue && _comSampleAt is DateTimeOffset at &&
                (!_tuneAfterSample.HasValue || at>_tuneAfterSample) && Abs(mhz.Value-target/1000000d)<.0001)
            {
                _tuneStatus="COM1 STBY CONFIRMED"; _tuneTarget=null;
            }
            else if(Environment.TickCount64>=_tuneUntil) { _tuneStatus="COM1 NOT CONFIRMED"; _tuneTarget=null; }
        }
        var status=_airport==null?listState:
            _tuneBusy || _tuneTarget.HasValue || (_tunedAirport==_airport.Key && _tuneStatus!=null)?_tuneStatus!:
            pending?"AIRPORT DETAIL LOADING":
            _runwayChart is { MissingGeometry: >0 } || _airport.RunwayState==CivilAirportRunwayState.Partial?"RUNWAY DATA PARTIAL":
            _runwayChart is { MissingLabels: >0 }?"RUNWAY IDS PARTIAL":
            !_airport.DetailAvailable?"AIRPORT DETAIL N/A":
            _verifiedTowerHz.HasValue && (!mhz.HasValue || _commands==null)?"TUNE UNAVAILABLE":
            "AIRPORT FACILITIES";
        Text(384,630,status,14,status=="COM1 STBY CONFIRMED"?Green:Muted,560);
        Strip("COM 1  /  STBY",mhz?.ToString("0.000",CultureInfo.InvariantCulture)??"N/A",mhz.HasValue?Green:Muted);
        bool available=_verifiedTowerHz.HasValue && mhz.HasValue && _commands!=null && !_tuneBusy && !_tuneTarget.HasValue;
        if(available!=_tuneAvailable) { _tuneAvailable=available; NavigationSoftkeysChanged?.Invoke(); }
    }

    private void DrawRunwayDial(NearestRunwayChart.Layout? chart,string empty)
    {
        const double x=235,y=473;
        var disc=Use(_discs,ref _nd);
        disc.Width=disc.Height=268; disc.Fill=Ink(0x0d2935); disc.Stroke=Ink(Rule); disc.StrokeThickness=2;
        Microsoft.UI.Xaml.Controls.Canvas.SetLeft(disc,101); Microsoft.UI.Xaml.Controls.Canvas.SetTop(disc,339);
        Circle(x,y,NearestRunwayChart.Radius,Rule,1,48);
        Text(x,353,"N",15,Cyan,32);
        if(chart==null || chart.Strips.IsEmpty)
        {
            if(_runwayDiagram!=null) _runwayDiagram.Visibility=Visibility.Collapsed;
            Text(x,y,empty,17,Amber,190);
            return;
        }
        foreach(var label in chart.Labels) Line(label.Anchor,label.LeaderEnd,Muted,.9);
        PaintRunwayDiagram(chart,x,y);
        foreach(var label in chart.Labels)
        {
            Box(x+label.Center.X-label.Width/2,y+label.Center.Y-label.Height/2,label.Width,label.Height,0x0d2935);
            Text(x+label.Center.X,y+label.Center.Y,label.Ident,label.FontSize,Cyan,label.Width,bold:true);
        }

        void Line(NearestRunwayChart.Point a,NearestRunwayChart.Point b,uint ink,double width)=>
            Stroke(x+a.X,y+a.Y,x+b.X,y+b.Y,ink,width);
    }

    private void PaintRunwayDiagram(NearestRunwayChart.Layout chart,double x,double y)
    {
        const double radius=NearestRunwayChart.Radius;
        if(_runwayDiagram==null)
        {
            _runwayDiagram=new() { Name="NearestRunwayDiagram",Width=radius*2,Height=radius*2,IsHitTestVisible=false };
            Canvas.SetLeft(_runwayDiagram,x-radius); Canvas.SetTop(_runwayDiagram,y-radius);
            _face.Children.Add(_runwayDiagram);
        }
        _runwayDiagram.Visibility=Visibility.Visible;
        Canvas.SetZIndex(_runwayDiagram,++_z);
        if(ReferenceEquals(chart,_drawnRunwayChart)) return;
        _drawnRunwayChart=chart;
        _runwayDiagram.Children.Clear();
        foreach(var strip in chart.Strips)
        {
            var polygon=new PathFigure { StartPoint=Local(strip.Corners[0]),IsClosed=true };
            foreach(var p in strip.Corners.Skip(1))
                polygon.Segments.Add(new LineSegment { Point=Local(p) });
            var data=new PathGeometry();
            data.Figures.Add(polygon);
            _runwayDiagram.Children.Add(new Microsoft.UI.Xaml.Shapes.Path { Data=data,Fill=Ink(RunwayInk(strip.Surface).Fill) });
        }
        foreach(var strip in chart.Strips)
            AddStrokes(strip.Borders,RunwayInk(strip.Surface).Border,.8);
        foreach(var strip in chart.Strips)
            AddStrokes(strip.Paint,0xf5f2e7,1);

        static Windows.Foundation.Point Local(NearestRunwayChart.Point p)=>new(p.X+radius,p.Y+radius);

        void AddStrokes(IReadOnlyList<NearestRunwayChart.Segment> segments,uint color,double width)
        {
            if(segments.Count==0) return;
            var data=new PathGeometry();
            foreach(var s in segments)
            {
                var line=new PathFigure { StartPoint=Local(s.Start),IsFilled=false };
                line.Segments.Add(new LineSegment { Point=Local(s.End) });
                data.Figures.Add(line);
            }
            _runwayDiagram.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
                { Data=data,Stroke=Ink(color),StrokeThickness=width });
        }
    }

    private static (uint Fill,uint Border) RunwayInk(NearestRunwayChart.Material surface)=>surface switch
    {
        NearestRunwayChart.Material.Asphalt => (0x4b5560,0x90a5b4),
        NearestRunwayChart.Material.Concrete => (0x7d8a92,0xb7c5ce),
        NearestRunwayChart.Material.OtherHard => (0x6d6964,0xa9a59a),
        NearestRunwayChart.Material.Grass => (0x536e43,0x92ae7d),
        NearestRunwayChart.Material.Dirt => (0x8c704d,0xc0a276),
        NearestRunwayChart.Material.Snow => (0xa5b7bc,0xd4e1e6),
        NearestRunwayChart.Material.Water => (0x346878,0x63a8bc),
        _ => (0x535f60,0x93a5a9)
    };

    private void AirportName(double x,double y,double width,string? name,bool detailed,uint ink,bool right)
    {
        if(string.IsNullOrWhiteSpace(name))
        {
            Show(y,detailed?"NAME N/A":"—",16);
            return;
        }
        string value=name.Trim();
        var key=(value,width,right);
        if(_nameLayouts.TryGetValue(key,out var layout))
        {
            Draw(layout.First,layout.Second,layout.Size);
            return;
        }
        _nameMeasure??=new() {FontFamily=_font};
        _nameMeasure.FontWeight=right?Microsoft.UI.Text.FontWeights.Bold:Microsoft.UI.Text.FontWeights.Normal;
        var breaks=StringInfo.ParseCombiningCharacters(value).Skip(1).ToArray();
        var candidates=breaks.Where(i=>char.IsWhiteSpace(value[i])).ToArray();
        for(int size=18;size>=10;size--)
        {
            _nameMeasure.FontSize=size;
            if(Width(value)<=width) { Save(value,null,size); return; }
            if(Split(candidates,size)) return;
        }
        for(int size=12;size>=10;size--)
        {
            _nameMeasure.FontSize=size;
            if(Split(breaks,size)) return;
        }
        Save(value,null,10);

        bool Split(int[] cuts,int size)
        {
            // Choose the most balanced word break that fits the existing two-line row.
            foreach(int i in cuts.OrderBy(i=>Abs(i-value.Length/2)))
            {
                string first=value[..i].TrimEnd(),second=value[i..].TrimStart();
                if(Width(first)>width || Width(second)>width) continue;
                Save(first,second,size);
                return true;
            }
            return false;
        }
        double Width(string text)
        {
            _nameMeasure.Text=text;
            _nameMeasure.Measure(new Windows.Foundation.Size(double.PositiveInfinity,double.PositiveInfinity));
            return _nameMeasure.DesiredSize.Width;
        }
        void Save(string first,string? second,int size)
        {
            if(_nameLayouts.Count>=96) _nameLayouts.Clear();
            _nameLayouts[key]=(first,second,size);
            Draw(first,second,size);
        }
        void Draw(string first,string? second,int size)
        {
            if(second==null) Show(y,first,size);
            else { Show(y-size*.54,first,size); Show(y+size*.54,second,size); }
        }
        void Show(double at,string text,double size)
        {
            if(right) Right(x+width,at,width,text,size,ink,true);
            else Left(x,at,width,text,size,ink);
        }
    }
}
