using System.Runtime.InteropServices;

namespace MFDConnect.SimConnect.Efb;

internal readonly record struct Fix(char Type,string Ident,string Region,string Airport);
internal readonly record struct Geo(double Lat,double Lon,double? ElevationFeet=null)
{
    internal bool Valid => Math.Abs(Lat)<=90 && Math.Abs(Lon)<=180;
}

internal sealed class Facilities
{
    private readonly Dictionary<Fix,(Geo? Point,long Retry)> _cache = [];
    private readonly HashSet<Fix> _queue = [];
    private readonly Dictionary<int,(Fix Fix,long Deadline,Geo? Value,bool Conflict)> _active = [];
    private long _next;
    private int _request = 100;
    internal void Reset()
    {
        _cache.Clear(); _queue.Clear(); _active.Clear();
    }

    internal Geo? Lookup(Fix fix)
    {
        // EX1 cannot disambiguate terminal fixes by airport.
        if (fix.Type is not ('A' or 'W' or 'N' or 'V') || fix.Ident.Length is 0 or >8 ||
            fix.Region.Length>2 || (fix.Type!='A' && fix.Airport.Length!=0) ||
            !fix.Ident.All(char.IsAsciiLetterOrDigit) || !fix.Region.All(char.IsAsciiLetterOrDigit)) return null;
        if (_cache.TryGetValue(fix,out var cached) && cached.Retry>Environment.TickCount64) return cached.Point;
        if (_queue.Count<512 && !_active.Values.Any(x=>x.Fix==fix)) _queue.Add(fix);
        return null;
    }

    internal void Dispatch(long now,Action<int,Fix> request)
    {
        foreach (var pair in _active.ToArray())
            if (pair.Value.Deadline<=now) Complete(pair.Key,true);
        if (_queue.Count==0 || _active.Count>=8 || now<_next) return;
        _next=now+100;
        var f=_queue.OrderBy(x=>x.Type=='A'?0:1).First();
        _queue.Remove(f);
        _active.Add(++_request,(f,now+4000,null,false));
        request(_request,f);
    }

    internal void Item(int id,Geo point)
    {
        if (!_active.TryGetValue(id,out var a)) return;
        _active[id]=(a.Fix,a.Deadline,point,a.Conflict || a.Value.HasValue || !point.Valid);
    }

    internal bool Complete(int id,bool failed=false)
    {
        if (!_active.Remove(id,out var a)) return false;
        var point=failed || a.Conflict ? null : a.Value;
        if (_cache.Count>=512) _cache.Remove(_cache.Keys.First());
        _cache[a.Fix]=(point,point.HasValue ? long.MaxValue : Environment.TickCount64+60000);
        return point.HasValue;
    }
}

internal sealed partial class EfbConnection
{
    [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_AddToFacilityDefinition(nint h,uint definition,string field);
    [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_RequestFacilityData(nint h,uint definition,int id,string ident,string region);
    [DllImport(Dll,ExactSpelling=true)] static extern int SimConnect_RequestFacilityData_EX1(nint h,uint definition,int id,string ident,string region,byte type);
    private readonly HashSet<char> _defined = [];
    private void Request(int id,Fix fix)
    {
        uint def=fix.Type;
        if (!_defined.Contains(fix.Type))
        {
            string root=fix.Type switch { 'A'=>"AIRPORT",'N'=>"NDB",'V'=>"VOR",_=>"WAYPOINT" };
            string prefix=fix.Type=='V' ? "VOR_" : "";
            var fields=new List<string>{"OPEN "+root,prefix+"LATITUDE",prefix+"LONGITUDE"};
            if(fix.Type=='A') fields.Add("ALTITUDE");
            fields.Add("CLOSE "+root);
            foreach (var field in fields)
                Sent(SimConnect_AddToFacilityDefinition(_handle,def,field),"definition");
            _defined.Add(fix.Type);
        }
        Sent(fix.Type=='A'
            ? SimConnect_RequestFacilityData(_handle,def,id,fix.Ident,"")
            : SimConnect_RequestFacilityData_EX1(_handle,def,id,fix.Ident,fix.Region,(byte)fix.Type),"facility:"+id);
    }
}
