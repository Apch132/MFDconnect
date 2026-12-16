using System.Text;
using System.Text.Json;
using MFDConnect.Shared.Models.Checklist;

namespace MFDConnect.SimConnect.Checklist;

// One outstanding nonce; complete, bounded snapshots only. No raw text logging or disk writes.
internal sealed class ChecklistInbox
{
    private readonly StringBuilder _text = new();
    private int _next, _total;
    public string? Pending { get; private set; }
    public string Begin()
    {
        Clear();
        return Pending=Guid.NewGuid().ToString("N");
    }
    public void Clear() { Pending=null; _text.Clear(); _next=_total=0; }
    public ChecklistCatalog? Accept(string frame)
    {
        if(Pending is null) return null;
        var f=frame.Split('|',4);
        if(f.Length!=4||f[0]!=Pending) return null;
        if(!int.TryParse(f[1],out var index)||!int.TryParse(f[2],out var count)||
            count is <1 or >69||index!=_next||(_next!=0&&count!=_total)||f[3].Length>700||
            _text.Length+f[3].Length>48000)
        { Clear(); throw new InvalidDataException("CHK framing"); }
        _total=count;_text.Append(f[3]);
        if(++_next!=count) return null;
        var json=_text.ToString();
        string? nonce=Pending;
        Clear();
        var result=Parse(json);
        if(result.Version=="2"&&result.NativeToken!=nonce) throw new InvalidDataException("CHK token mismatch");
        return result;
    }
    internal static ChecklistCatalog Parse(string json)
    {
        using var doc=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=20});
        var root=doc.RootElement;
        int version=root.GetProperty("v").GetInt32();
        if(version is not (1 or 2)||root.TryGetProperty("error",out _))
            throw new InvalidDataException("CHK source");
        var pages=root.GetProperty("pages");
        if(pages.GetArrayLength()>128) throw new InvalidDataException("CHK pages");
        var definitions=new List<ChecklistDefinition>();
        var ids=new HashSet<string>(StringComparer.Ordinal);
        int omitted=0,budget=2000;
        foreach(var page in pages.EnumerateArray())
        {
            string group=ReadText(page,"group",128);
            int id=page.GetProperty("id").GetInt32();
            string title=ReadText(page,"title",512);
            if(id<0||string.IsNullOrWhiteSpace(group)||!ids.Add(group+":"+id))
                throw new InvalidDataException("CHK page id");
            var rows=page.GetProperty("rows");
            int count=rows.GetArrayLength();
            budget-=count;
            if(budget<0) throw new InvalidDataException("CHK rows");
            if(!page.GetProperty("loaded").GetBoolean()||count==0||!Displayable(title))
            { omitted++;continue; }
            var steps=new List<ChecklistStepDefinition>();
            var stepIds=new HashSet<int>();
            bool supported=true;
            foreach(var row in rows.EnumerateArray())
            {
                // Do not flatten conditional branches into a misleading sequence.
                if(row.TryGetProperty("children",out _)){supported=false;break;}
                int stepId=row.GetProperty("id").GetInt32();
                string subject=ReadText(row,"subject",512), expectation=ReadText(row,"expectation",512);
                if(stepId<0||!stepIds.Add(stepId)||!Displayable(subject)||
                    (!string.IsNullOrWhiteSpace(expectation)&&!Displayable(expectation)))
                {supported=false;break;}
                bool? checkedState=null;
                bool skipped=false;
                if(version==2)
                {
                    if(row.TryGetProperty("checked",out var check))
                        checkedState=check.ValueKind switch {JsonValueKind.True=>true,JsonValueKind.False=>false,JsonValueKind.Null=>null,_=>throw new InvalidDataException("CHK checked")};
                    if(row.TryGetProperty("skipped",out var skip)) skipped=skip.GetBoolean();
                }
                steps.Add(new ChecklistStepDefinition(stepId.ToString(System.Globalization.CultureInfo.InvariantCulture),subject,expectation)
                    {NativeChecked=checkedState,NativeSkipped=skipped});
            }
            if(!supported){omitted++;continue;}
            string category=group switch {"ID_NORMAL"=>"NORMAL","ID_SPECIAL"=>"SPECIAL","ID_EMERGENCY"=>"EMERGENCY",_=>group};
            definitions.Add(new("msfs:"+group+":"+id,title,category,steps.AsReadOnly()));
        }
        string source=definitions.Count==0?"N/A":omitted==0?"MSFS CHK":"MSFS PARTIAL";
        if(version==1)return new("msfs.native","MSFS native",source,definitions.AsReadOnly());
        string token=ReadText(root,"token",32),status=ReadText(root,"command",32);
        if(token.Length!=32||token.Any(c=>!(c is >= '0' and <= '9' or >= 'a' and <= 'f'))||
            status is not ("NONE" or "CONFIRMED" or "REJECTED" or "NOT CONFIRMED"))
            throw new InvalidDataException("CHK token/status");
        return new("msfs.native","MSFS native",source,definitions.AsReadOnly(),"2")
            {NativeToken=token,NativeCommandStatus=status};
    }
    private static string ReadText(JsonElement row,string key,int max)
    {
        var value=row.GetProperty(key).GetString()??throw new InvalidDataException("CHK text");
        if(value.Length>max||value.Any(char.IsControl)) throw new InvalidDataException("CHK text");
        return value;
    }
    private static bool Displayable(string value)=>!string.IsNullOrWhiteSpace(value)&&
        !value.StartsWith("@",StringComparison.Ordinal)&&!value.StartsWith("TT:",StringComparison.OrdinalIgnoreCase);
}
