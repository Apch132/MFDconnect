using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;
using System.Globalization;
using System.Text;

namespace MFDConnect.SimConnect.Efb;

// Single worker owns all state, including the nonce across a multi-packet snapshot.
public sealed class RouteInbox(IEfbMapSink target, TimeProvider clock)
{
    public string Status { get; private set; } = "NO SOURCE";
    public string? Pending { get; private set; }
    public string? Version { get; private set; }
    private string? _wireVersion;
    public int Responses { get; private set; }
    public int Legs { get; private set; }
    public int Resolved { get; private set; }
    public string Gaps { get; private set; } = "";
    private string?[]? _parts;
    private long _start;
    private long? _stamp;
    private string? _last;
    public double Age => _stamp is long s ? clock.GetElapsedTime(s).TotalSeconds : -1;
    public string Begin()
    {
        if (Pending != null) return Pending;
        _parts = null;
        _wireVersion = null;
        _start = clock.GetTimestamp();
        return Pending = Guid.NewGuid().ToString("N");
    }

    public static byte[] Encode(string nonce,bool version3=false) =>
        nonce.Length == 32 && nonce.All(char.IsAsciiHexDigitLower)
            ? Encoding.ASCII.GetBytes(nonce + (version3 ? "3\0" : "\0")) : throw new ArgumentException("Invalid nonce");

    public void Clear(string reason)
    {
        Pending = null;
        _stamp = null;
        _complete = null;
        _parts = null;
        Legs = Resolved = 0;
        Gaps = "";
        if (_last != null || Status != reason) target.ReplaceRoute([], [], reason);
        Status = reason;
        if (reason is "DISCONNECTED" or "NO SOURCE" or "UPDATE REQUIRED") Version=null;
        _last = null;
    }

    public void Tick()
    {
        if (Age >= 10) Clear("STALE");
        if (Pending == null || clock.GetElapsedTime(_start).TotalSeconds < 2) return;
        Pending = null;
        if (_parts != null) Clear("INVALID");
    }

    public void Accept(string packet)
    {
        if (Pending == null || packet.Length > 1024) return;
        var a = packet.TrimEnd('\0').Split('|');
        if (a.Length < 2 || a[1] != Pending) return;
        if (a[0] is not ("1" or "2" or "3")) { Clear("UPDATE REQUIRED"); return; }
        if (a.Length != 5 || !int.TryParse(a[2], out var i) || !int.TryParse(a[3], out var count)
            || count is < 1 or > 258 || i < 0 || i >= count || (_parts != null && _wireVersion != a[0]))
        { Clear("INVALID"); return; }
        _wireVersion = a[0];
        _parts ??= new string[count];
        if (_parts.Length != count || (_parts[i] is string old && old != a[4])) { Clear("INVALID"); return; }
        _parts[i] = a[4];
        if (_parts.Any(p => p == null)) return;
        Pending = null;
        Version=_wireVersion;
        Responses++;
        if (count == 1 && a[4] is "EMPTY" or "UNKNOWN" or "LIMIT")
        {
            Clear(a[4]);
            _stamp = clock.GetTimestamp();
            return;
        }
        _stamp = clock.GetTimestamp();
        if (Status=="READY" && _complete!=null && _complete.SequenceEqual(_parts)
            && _last?.StartsWith(Version+"|",StringComparison.Ordinal)==true) return;
        _complete = _parts;
        Project();
    }

    internal Facilities Resolver { get; } = new();
    private string?[]? _complete;
    internal void Refresh()
    {
        if (_stamp.HasValue && _complete!=null && Age<10) Project();
    }
    private static string Text(string hex)
    {
        if (hex.Length>192) throw new FormatException();
        var value=Encoding.UTF8.GetString(Convert.FromHexString(hex)).Trim();
        if (value.Any(char.IsControl)) throw new FormatException();
        return value;
    }
    private void Project()
    {
        try { ProjectLegs(); }
        catch (FormatException) { Clear("INVALID"); }
    }

    // V2 endpoint detail also carries a selected runway, which is not a procedure.
    // For runway-only endpoints, draw to the resolved airport centre (not the threshold).
    // Unknown detail, approach transitions and visual patterns remain discontinuities.
    private static bool IsRunwayOnly(Fix fix,string role,string detail)
    {
        if (fix.Type!='A') return false;
        var parts=detail.Split(':');
        static bool Number(string s) => int.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out _);
        if (role=="DEP" && parts.Length==4 && parts[0]=="RWY")
            return Number(parts[1]) && Number(parts[2]) && parts[3]=="0";
        if (role=="ARR" && parts.Length==9 && parts[0]=="APP")
            // FsApproachProcedureType_None = 0; empty suffix/transition; no visual pattern.
            return parts[1]=="0" && Number(parts[2]) && Number(parts[3])
                && parts[4].Length==0 && parts[5].Length==0
                && Number(parts[6]) && Number(parts[7]) && parts[8]=="0";
        return false;
    }

    private void ProjectLegs()
    {
        var segments = new List<MapFlightPlanSegment>();
        var fixes = new List<MapWaypointItem>();
        var run = new List<MapFlightPlanPoint>();
        var gaps = new List<string>();
        var ordered = new List<MapFlightPlanPoint>();
        double? cruise=null;
        static double? Altitude(string value)
        {
            if(value=="0:0") return null;
            var pair=value.Split(':');
            if(pair.Length!=2 || !int.TryParse(pair[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out int alt))
                throw new FormatException();
            double feet=pair[0] switch {"1"=>alt, "2"=>alt*100d, _=>throw new FormatException()};
            if(feet is <-2000 or >100000) throw new FormatException();
            return feet;
        }
        void Break()
        {
            if (run.Count > 1) segments.Add(new(segments.Count + 1, [..run]));
            run.Clear();
        }
        Legs = _complete!.Length;
        for (int n=0; n<Legs; n++)
        {
            var parts=_complete[n]!.Split(';');
            double? altitude=null;
            if(Version=="3")
            {
                if(parts.Length!=3) throw new FormatException();
                altitude=Altitude(parts[1]);
                var height=Altitude(parts[2]);
                if(n>0 && height!=cruise) throw new FormatException();
                cruise=height;
            }
            else if(parts.Length!=1) throw new FormatException();
            var fields = parts[0].Split(',');
            var key=$"efb-{n}";
            void Missing(string? ident,string? role=null,string? proc=null,string? type=null) =>
                ordered.Add(new(key,double.NaN,double.NaN,ident,type,n)
                    {Role=role,Procedure=proc,PlannedAltitudeFeet=altitude});
            if (fields[0] == "GAP" && fields.Length >= 2)
            {
                gaps.Add(fields[1] is "DEP" or "ARR" or "FIX" ? fields[1] : "OTHER");
                Missing("DISCONTINUITY"); Break(); continue;
            }
            string? name=null;
            string? role=null,procedure=null;
            string type="EFB";
            Geo point;
            bool breakAfter=false;
            if (fields[0]=="LL" && fields.Length is 3 or 5)
            {
                point=new(double.Parse(fields[1],NumberStyles.Float,CultureInfo.InvariantCulture),
                    double.Parse(fields[2],NumberStyles.Float,CultureInfo.InvariantCulture));
                if (fields.Length==5)
                {
                    name=Text(fields[3]);
                    if (Text(fields[4]).Length>0) { gaps.Add("AIRWAY"); Break(); }
                }
            }
            else if (Version is "2" or "3" && fields[0]=="FIX" && fields.Length==11 && fields[1].Length==1)
            {
                var fix=new Fix(fields[1][0],Text(fields[2]),Text(fields[3]),Text(fields[4]));
                name=fix.Ident.Length>0 ? fix.Ident : Text(fields[5]);
                type=fix.Type.ToString();
                if (Text(fields[6]).Length!=0) { gaps.Add("AIRWAY"); Break(); }
                if (fields[7] is not ("DEP" or "ARR" or "LEG")) throw new FormatException();
                role=fields[7]; procedure=Text(fields[8]);
                if(procedure.Length==0) procedure=null;
                if (fields[8].Length+fields[9].Length>0 ||
                    (fields[10]!="0" && !IsRunwayOnly(fix,fields[7],fields[10])))
                {
                    gaps.Add("PROCEDURE");
                    if (fields[7]=="DEP") breakAfter=true;
                    else Break();
                }
                if (Resolver.Lookup(fix) is not Geo match) { gaps.Add("UNRESOLVED"); Missing(name,role,procedure,type); Break(); continue; }
                point=match;
            }
            else if (Version is "2" or "3" && fields[0]=="PBD" && fields.Length==9)
            {
                gaps.Add("PBD"); Missing(Text(fields[7]),"LEG"); Break(); continue;
            }
            else throw new FormatException();
            if (!point.Valid) throw new FormatException();
            fixes.Add(new(key,point.Lat,point.Lon,name,type));
            var item=new MapFlightPlanPoint(key,point.Lat,point.Lon,name,type,n)
                {Role=role,Procedure=procedure,PlannedAltitudeFeet=altitude,FieldElevationFeet=point.ElevationFeet};
            ordered.Add(item);
            run.Add(item);
            if (breakAfter) Break();
        }
        Break();
        Gaps = string.Join(',',gaps.Distinct());
        Resolved = fixes.Count;
        Status = gaps.Count > 0 ? "PARTIAL" : "READY";
        var canonical = Version + "|" + string.Join('|',_complete) + "|" + Resolved;
        if (_last == canonical) return;
        _last = canonical;
        target.ReplaceRoute(segments,fixes,Status,ordered,cruise);
    }
}
