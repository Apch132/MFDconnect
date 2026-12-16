using MFDConnect.Shared.Contracts;
using MFDConnect.Persistence.Stores;
using Xunit;

namespace MFDConnect.Persistence.Tests;

public sealed class AircraftIconsTests
{
    [Fact]
    public void Titles_profiles_and_windows_are_independent()
    {
        using var temp = new Temporary();
        var store = new FileAircraftIconStore(temp.Path);
        IconScope scope = new("id","profile","left");
        Assert.Equal(new AircraftIcons(),store.Read(scope,null));
        store.Save(scope,"  Test   Rafale ",new("pack-RFAL",150,70));
        var again = new FileAircraftIconStore(temp.Path);
        Assert.Equal(new AircraftIcons("pack-RFAL",150,70),again.Read(scope,"test rafale"));
        Assert.Null(again.Read(scope,"test-rafale").OverrideId);
        Assert.Equal(new AircraftIcons(),again.Read(scope with { Profile="other" },"test rafale"));
        Assert.Equal(new AircraftIcons(),again.Read(scope with { Instance="right" },"test rafale"));
        again.Save(scope,"other",new("generic-uav",110,90));
        again.Save(scope,"test rafale",new(null,110,90));
        Assert.Null(new FileAircraftIconStore(temp.Path).Read(scope,"test rafale").OverrideId);
        Assert.Equal("generic-uav",again.Read(scope,"other").OverrideId);
    }

    [Fact]
    public void Rejects_bad_sizes_ids_and_preserves_unreadable_file()
    {
        using var temp = new Temporary();
        IconScope scope = new("id","profile","left");
        var store = new FileAircraftIconStore(temp.Path);
        foreach (var value in new AircraftIcons[]{new(null,49,100),new(null,100,201),new("../bad")})
            Assert.Throws<ArgumentException>(()=>store.Save(scope,"test",value));
        Assert.Throws<ArgumentException>(()=>store.Save(scope," ",new("pack-A320")));
        File.WriteAllText(temp.Path,"bad");
        store = new FileAircraftIconStore(temp.Path);
        Assert.NotNull(store.Error);
        Assert.Equal(new AircraftIcons(),store.Read(scope,"test"));
        Assert.Throws<InvalidOperationException>(()=>store.Save(scope,"test",new()));
        Assert.Equal("bad",File.ReadAllText(temp.Path));
    }

    private sealed class Temporary : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid()+".json");
        public void Dispose() => File.Delete(Path);
    }
}
