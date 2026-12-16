using MFDConnect.SimConnect.Checklist;

namespace MFDConnect.SimConnect.Tests;

public sealed class NativeChecklistTests
{
    const string Valid = """
        {"v":1,"pages":[{"group":"ID_NORMAL","id":0,"title":"Start","loaded":true,"rows":[{"id":1,"subject":"Switch","expectation":"ON","checked":true,"level":1}]}]}
        """;

    [Fact]
    public void Complete_snapshot_only_and_manual_state_not_imported()
    {
        var inbox=new ChecklistInbox();
        var nonce=inbox.Begin();
        Assert.Null(inbox.Accept($"old|0|1|{Valid}"));
        int split=Valid.Length/2;
        Assert.Null(inbox.Accept($"{nonce}|0|2|{Valid[..split]}"));
        var result=inbox.Accept($"{nonce}|1|2|{Valid[split..]}");
        Assert.NotNull(result);
        Assert.Equal("MSFS CHK",result.SourceLabel);
        var page=Assert.Single(result.Definitions);
        Assert.False(page.IsDemo);
        Assert.Equal("ON",Assert.Single(page.Steps).ExpectedValue);
        Assert.Null(inbox.Pending);
    }

    [Fact]
    public void Native_v2_checked_state_and_response_token_are_authoritative()
    {
        var inbox=new ChecklistInbox();
        var id=inbox.Begin();
        var json=Valid.Replace("\"v\":1", "\"v\":2,\"token\":\""+id+"\",\"command\":\"CONFIRMED\"");
        var result=inbox.Accept($"{id}|0|1|{json}");
        Assert.NotNull(result);
        Assert.Equal("2",result.Version);
        Assert.True(Assert.Single(Assert.Single(result.Definitions).Steps).NativeChecked);
        Assert.Equal("CONFIRMED",result.NativeCommandStatus);
        var next=inbox.Begin();
        Assert.Throws<InvalidDataException>(()=>inbox.Accept($"{next}|0|1|{json}"));
    }

    [Fact]
    public void Missing_or_conditional_pages_not_flattened()
    {
        var catalog=ChecklistInbox.Parse("""
            {"v":1,"pages":[{"group":"ID_NORMAL","id":0,"title":"Missing","loaded":false,"rows":[]},{"group":"ID_NORMAL","id":1,"title":"Conditional","loaded":true,"rows":[{"id":0,"children":[]}]}]}
            """);
        Assert.Equal("N/A",catalog.SourceLabel);
        Assert.Empty(catalog.Definitions);
    }

    [Fact]
    public void Rejects_bad_order_and_unresolved_text()
    {
        var inbox=new ChecklistInbox();
        var id=inbox.Begin();
        Assert.Throws<InvalidDataException>(()=>inbox.Accept($"{id}|1|2|x"));
        Assert.Null(inbox.Pending);
        Assert.Empty(ChecklistInbox.Parse(Valid.Replace("Switch","@asset,TT:KEY")).Definitions);
    }
}
