using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Radar;
using MFDConnect.Core.Map;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using System.Runtime.InteropServices.WindowsRuntime;
using static System.Math;

namespace MFDConnect.UI.Views.Mfd.Pages;

// The MFD shell owns the bezel and display controls. No input reader or simulator session here.
internal sealed partial class FlightInstruments : UserControl
{
    private readonly MfdPageKey _key;
    private readonly IAircraftStateService _aircraft;
    private readonly IMapFlightPlanSource? _plan;
    private readonly IFuelConsumptionTracker? _fuel;
    private readonly Canvas _face=new() { Width=768,Height=768 };
    private readonly DispatcherTimer _timer=new();
    private readonly List<TextBlock> _labels=[];
    private readonly List<Line> _lines=[];
    private readonly List<Rectangle> _boxes=[];
    private readonly List<Ellipse> _discs=[];
    private int _nd;
    private readonly Dictionary<uint,SolidColorBrush> _brushes=[];
    private readonly FontFamily _font=new("Arial");
    private readonly Image _land=new() { Width=768,Height=768 };
    private readonly WriteableBitmap? _bitmap;
    private readonly PfdScene? _scene;
    private readonly IMapTileProviderCatalog? _catalog;
    private TerrainView? _center;
    private short[]? _grid;
    private CancellationTokenSource? _request;
    private long _retry;
    private int _nt,_nl,_nb,_z,_pip,_offset;
    private bool _sv;
    private double _range=5;
    private const double D=PI/180;
    private const uint White=0xf5fbff, Cyan=0x6be4ff, Green=0x65ffb0, Amber=0xffc15d,
        Navy=0x071728, Black=0x030b17, Rule=0x35526d, Pink=0xff66e5;

    public FlightInstruments(MfdPageKey key, IMfdNavigationService navigation, IAircraftStateService aircraft,
        IMapFlightPlanSource? plan, IFuelConsumptionTracker? fuel, IMapTileProviderCatalog? catalog=null,
        ICivilAirportSource? airports=null, ISimulatorCommandPort? commands=null)
    {
        _key=key;
        _aircraft=aircraft;
        _plan=plan;
        _fuel=fuel;
        _catalog=catalog;
        _airports=airports; _commands=commands;
        _face.Background=Ink(Navy);
        if(IsNavigationPage)
            _face.Background=new LinearGradientBrush
            {
                StartPoint=new Windows.Foundation.Point(0,0), EndPoint=new Windows.Foundation.Point(0,1),
                GradientStops={new GradientStop { Color=Ink(0x132b41).Color,Offset=0 },
                    new GradientStop { Color=Ink(0x061323).Color,Offset=.5 },
                    new GradientStop { Color=Ink(0x050d16).Color,Offset=1 }}
            };
        _face.Clip=new RectangleGeometry { Rect=new Windows.Foundation.Rect(0,0,768,768) };
        if(key==MfdPageKey.Home)
        {
            _bitmap=new WriteableBitmap(768,768);
            _scene=new PfdScene();
            _land.Source=_bitmap;
            _face.Children.Add(_land);
        }
        Content=new Viewbox { Child=_face,Stretch=Stretch.Uniform };
        _timer.Interval=TimeSpan.FromMilliseconds(key==MfdPageKey.Home ? 50 : 200);
        _timer.Tick+=(_,_)=>Paint();
        Loaded+=(_,_)=>{
            navigation.PageActionInvoked+=Action;
            _offset=0;
            if(IsNavigationPage) OpenNavigation();
            Paint();
            _timer.Start();
        };
        Unloaded+=(_,_)=>{
            _timer.Stop();
            navigation.PageActionInvoked-=Action;
            ResetLayers();
            CloseNavigation();
            _center=null;
            _grid=null;
        };
    }

    // Read-only state for the common civil softkey presentation.
    internal bool IsSoftkeySelected(string? id) => (_key==MfdPageKey.Home &&
        (id=="civil.pip" && _pip!=0 || id=="civil.svs" && _sv)) ||
        (_key==MfdPageKey.FlightPlan && id=="civil.proc" && _procedures);

    private void Action(object? sender,string id)
    {
        if(IsNavigationPage) { NavigationAction(id); return; }
        switch(id)
        {
            case "civil.pip": _pip=(_pip+1)%3; break;
            case "civil.svs": _sv=!_sv; break;
            case "civil.more": _range=Min(10,_range*2); break;
            case "civil.less": _range=Max(1.25,_range/2); break;
            case "civil.up": _offset=Max(0,_offset-7); break;
            case "civil.down": _offset+=7; break;
            default: return;
        }
        _revision++;
        if(!_sv) { _near.Stop(); _wide.Stop(); }
        if(_pip!=2) _request?.Cancel();
        if(_pip!=1 || id is "civil.more" or "civil.less") _map.Stop();
        Paint();
    }

    private SolidColorBrush Ink(uint rgb)
    {
        if(!_brushes.TryGetValue(rgb,out var brush))
            _brushes[rgb]=brush=new SolidColorBrush(Windows.UI.Color.FromArgb(255,(byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));
        return brush;
    }

    private T Use<T>(List<T> pool, ref int count) where T:FrameworkElement,new()
    {
        if(count==pool.Count)
        {
            var item=new T();
            pool.Add(item);
            _face.Children.Add(item);
        }
        var element=pool[count++];
        element.Visibility=Visibility.Visible;
        Canvas.SetZIndex(element,++_z);
        return element;
    }

    private void Text(double x,double y,string value,double size=19,uint color=White,double width=170,TextAlignment alignment=TextAlignment.Center,bool bold=false)
    {
        var t=Use(_labels,ref _nt);
        t.Text=value;
        t.FontSize=size;
        t.Foreground=Ink(color);
        t.FontFamily=_font;
        t.TextAlignment=alignment;
        t.FontWeight=bold?Microsoft.UI.Text.FontWeights.Bold:Microsoft.UI.Text.FontWeights.Normal;
        t.TextTrimming=TextTrimming.CharacterEllipsis;
        t.Width=width;
        Canvas.SetLeft(t,x-width/2);
        Canvas.SetTop(t,y-size*.6);
    }

    private void Stroke(double x,double y,double u,double v,uint color=White,double w=2)
    {
        var l=Use(_lines,ref _nl);
        l.X1=x; l.X2=u; l.Y1=y; l.Y2=v;
        l.Stroke=Ink(color); l.StrokeThickness=w;
    }

    private void Box(double x,double y,double w,double h,uint color,double opacity=1)
    {
        var r=Use(_boxes,ref _nb);
        r.Width=w; r.Height=h; r.Fill=Ink(color); r.Opacity=opacity;
        Canvas.SetLeft(r,x); Canvas.SetTop(r,y);
    }

    internal static double? Value(TelemetryValue<double> cell) =>
        cell.Quality==TelemetryValueQuality.Current && double.IsFinite(cell.Value) ? cell.Value : null;
    private static string Flag(TelemetryValue<bool> cell) =>
        cell.Quality!=TelemetryValueQuality.Current ? "—" : cell.Value ? "ON" : "OFF";
    private static string Num(double? n,string format="0") => n?.ToString(format) ?? "—";

    private void Paint()
    {
        _nt=_nl=_nb=_nd=_z=0;
        var s=_aircraft.Current;
        if(IsNavigationPage)
        {
            NavigationPage(s);
            Finish();
            return;
        }
        var motion=RadarInput.Read(s,DateTimeOffset.UtcNow);
        if(motion==null || s==null ||
            DateTimeOffset.UtcNow-(s.Metadata.SourceCapturedAtUtc ?? s.Metadata.PublishedAtUtc)>TimeSpan.FromSeconds(2))
        {
            if(_key==MfdPageKey.Home) ResetLayers();
            _land.Visibility=Visibility.Collapsed;
            Text(384,365,"NO FLIGHT DATA",26,Amber,480);
        }
        else if(_key==MfdPageKey.Home)
        {
            if(!_rendering) _=Present(s,motion);
            return;
        }
        else Summary(s);
        Finish();
    }

    private void Finish()
    {
        for(int i=_nt;i<_labels.Count;i++) _labels[i].Visibility=Visibility.Collapsed;
        for(int i=_nl;i<_lines.Count;i++) _lines[i].Visibility=Visibility.Collapsed;
        for(int i=_nb;i<_boxes.Count;i++) _boxes[i].Visibility=Visibility.Collapsed;
        for(int i=_nd;i<_discs.Count;i++) _discs[i].Visibility=Visibility.Collapsed;
    }

    private void Tape(double x,double? value,int unit,string top,string bottom)
    {
        Box(x-49,93,98,395,Navy,.82);
        Text(x,109,top,19,Cyan,96);
        Text(x,471,bottom,15,Cyan,96);
        if(value is double v)
            for(int i=-4;i<=4;i++)
            {
                double tick=(Floor(v/unit)+i)*unit, y=288+40*(v-tick)/unit;
                if(y<136 || y>444 || (unit==10 && tick<0)) continue;
                Text(x,y,Num(tick),19);
                int side=unit==10?1:-1;
                Stroke(x+side*38,y,x+side*48,y);
            }
        Box(x-51,266,102,44,Black); Text(x,288,Num(value),value is >=10000 or <=-1000 ? 23 : 28,value==null?Amber:White,100);
    }

    private async Task Sample(TerrainView view)
    {
        using var request=new CancellationTokenSource(TimeSpan.FromSeconds(15));
        _request=request;
        try
        {
            var data=await CivilRelief.ReadAsync(view,request.Token);
            if(!request.IsCancellationRequested && data!=null) { _center=view; _grid=data; }
        }
        catch(OperationCanceledException) { }
        catch(Exception ex) { System.Diagnostics.Trace.WriteLine(ex); }
        finally { _retry=Environment.TickCount64+2000; _request=null; }
    }

    private void Summary(AircraftState s)
    {
        Text(265,85,_key switch { MfdPageKey.Systems=>"SYSTEMS",MfdPageKey.Performance=>"PERFORMANCE",
            MfdPageKey.FlightPlan=>"FLIGHT PLAN",_=>"NEAREST  /  LOADED FIXES" },25,White,395);
        Stroke(75,115,693,115,Cyan);
        void Row(int index,string label,string value)
        {
            int y=167+index*65;
            Box(78,y-26,610,53,Black);
            Text(213,y,label,18,Cyan,250); Text(508,y,value,23,Green,326);
        }
        if(_key==MfdPageKey.Systems)
        {
            if(s.Systems is not { } sys) { Text(384,350,"NO SYSTEM DATA",22,Amber,360); return; }
            Row(0,"BATTERY",Num(Value(sys.Electrical.BatteryVoltage),"0.0")+" V");
            Row(1,"MAIN BUS",Num(Value(sys.Electrical.MainBusVoltage),"0.0")+" V");
            Row(2,"GENERATOR",Flag(sys.Electrical.Alternator));
            Row(3,"FUEL",Num(Value(sys.Fuel.TotalQuantityGallons),"0.0")+" GAL");
            Row(4,"HYD PUMP",Flag(sys.Hydraulics.HydraulicPumpSwitch));
            Row(5,"GEAR HANDLE",Flag(sys.GearBrakes.GearHandleDown));
            Row(6,"PARK BRAKE",Flag(sys.GearBrakes.ParkingBrakeSet));
            return;
        }
        if(_key==MfdPageKey.Performance)
        {
            var perf=FuelSystemsProjector.Project(s.Systems,_fuel?.Snapshot);
            Row(0,"ENDURANCE",perf.Endurance.ValueText); Row(1,"ESTIMATED RANGE",perf.RangeEstimate?.ValueText??"—");
            Row(2,"GROUND SPEED",Num(Value(s.Speeds.GroundSpeedKnots))+" KT");
            Row(3,"TRUE AIR SPEED",Num(Value(s.Speeds.TrueAirspeedKnots))+" KT");
            return;
        }
    }
}
