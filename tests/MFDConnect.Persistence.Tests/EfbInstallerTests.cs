using MFDConnect.Persistence.Stores;
using MFDConnect.Shared.Contracts;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Xunit;

namespace MFDConnect.Persistence.Tests;

public sealed class EfbInstallerTests : IDisposable
{
    private readonly string _base=Directory.CreateTempSubdirectory().FullName;
    private string Root=>Path.Combine(_base,"Community2024");
    private string Bundle=>Path.Combine(_base,"bundle");
    private string Target=>Path.Combine(Root,EfbInstaller.Id);
    private string Config=>Path.Combine(_base,"config.json");
    private CommunitySelection Custom=>new(CommunityChoice.Custom,Root);
    private EfbInstaller Create(Func<bool>? active=null)=>new(Bundle,Config,active??(()=>false));
    private void Fixture(string version="1.0.0",string creator="Apch132",string path="modules/mfdconnect-efb.wasm",bool combined=false)
    {
        const string module="modules/mfdconnect-efb.wasm";
        string dir=Path.Combine(Bundle,EfbInstaller.Id);
        Directory.CreateDirectory(Path.Combine(dir,"modules"));
        void Write(string file,object data)=>File.WriteAllText(Path.Combine(dir,file),JsonSerializer.Serialize(data));
        // Synthetic byte marker for installer unit tests, never a deployable WASM.
        File.WriteAllBytes(Path.Combine(dir,module),"\0asm\u0001\0\0\0mfd_efb_protocol_2"u8.ToArray());
        Write("manifest.json",new {creator,title="MFDConnect EFB Bridge",package_version=version,content_type="MISC",minimum_game_version="1.0.0"});
        var assets=new List<string>{module};
        const string app="html_ui/efb_ui/efb_apps/mfdconnectchk";
        if (combined)
        {
            Directory.CreateDirectory(Path.Combine(dir,app));
            File.WriteAllText(Path.Combine(dir,app,"mfdconnectchk.js"),"MFDConnect-CHK-Runtime checkedDiff= groupsChecked=");
            File.WriteAllText(Path.Combine(dir,app,"mfdconnectchk.css"),"body{}");
            assets.Add(app+"/mfdconnectchk.js");
            assets.Add(app+"/mfdconnectchk.css");
        }
        Write("layout.json",new {content=assets.Select(a=>{
            var file=new FileInfo(Path.Combine(dir,a));
            return new {path=a==module?path:a,size=file.Length,date=file.LastWriteTimeUtc.ToFileTimeUtc()};
        }).ToArray()});
        var hashes=assets.Concat(new[]{"manifest.json","layout.json"}).ToDictionary(x=>x,x=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(dir,x)))));
        Write(Path.Combine(Bundle,"bridge.json"),new {id=EfbInstaller.Id,protocol=2,version,sha256=hashes});
        Write(Path.Combine(Bundle,"abi.json"),new {Bus=50,EventId=24,Index=16,Total=20,Data=28,Facility=40,End=41,Payload=37,Conflict=42});
    }
    public EfbInstallerTests()=>Directory.CreateDirectory(Root);
    public void Dispose()=>Directory.Delete(_base,true);

    [Fact]
    public void Install_update_remove_only_owned_files()
    {
        var i=Create();
        Assert.False(i.Execute(Custom,EfbAction.Inspect).Install);
        Fixture();
        File.WriteAllText(Path.Combine(Root,"other"),"safe");
        Assert.Throws<IOException>(()=>Create(()=>true).Execute(Custom,EfbAction.Install));
        Assert.Equal("1.0.0",i.Execute(Custom,EfbAction.Install).Installed);
        Assert.Equal(Custom,Create().Read());
        Fixture("1.1.0");
        Assert.True(i.Execute(Custom,EfbAction.Inspect).Update);
        Assert.Equal("1.1.0",i.Execute(Custom,EfbAction.Update).Installed);
        Directory.Delete(Bundle,true);
        Assert.Null(i.Execute(Custom,EfbAction.Uninstall).Installed);
        Assert.Equal("safe",File.ReadAllText(Path.Combine(Root,"other")));
        Assert.False(Directory.Exists(Target));
    }

    [Fact]
    public void Rejects_unknown_packages_bad_manifest_traversal_and_duplicates()
    {
        var i=Create();
        Fixture(creator:"other");
        Assert.False(i.Execute(Custom,EfbAction.Inspect).Install);
        Fixture(path:"../bad");
        Assert.False(i.Execute(Custom,EfbAction.Inspect).Install);
        Fixture();
        Assert.Throws<IOException>(()=>i.Execute(Custom with {Custom=Root+"/../Community2024"},EfbAction.Install));
        var sample=Directory.CreateDirectory(Path.Combine(Root,"mycompany-module-standalone"));
        Assert.False(i.Execute(Custom,EfbAction.Inspect).Install);
        Assert.True(sample.Exists);
        sample.Delete();
        var other=Directory.CreateDirectory(Path.Combine(_base,"Community",EfbInstaller.Id));
        Assert.False(i.Execute(Custom,EfbAction.Inspect).Install);
        other.Delete();
        Directory.CreateDirectory(Target);
        Assert.Throws<IOException>(()=>i.Execute(Custom,EfbAction.Uninstall));
        Assert.True(Directory.Exists(Target));
    }

    [Fact]
    public void Failed_receipt_write_restores_old_directory()
    {
        Fixture();
        Create().Execute(Custom,EfbAction.Install);
        Fixture("1.1.0");
        string receipt=File.ReadAllText(Config);
        int check=0;
        var i=Create(()=>{
            if (++check==2) { File.Delete(Config); Directory.CreateDirectory(Config); }
            return false;
        });
        // Windows reports access denied when the receipt destination is a directory;
        // other platforms may report an IOException. Both must exercise the rollback.
        var error=Record.Exception(()=>i.Execute(Custom,EfbAction.Update));
        Assert.True(error is IOException or UnauthorizedAccessException, error?.ToString() ?? "Expected receipt write failure.");
        Directory.Delete(Config);
        File.WriteAllText(Config,receipt);
        Assert.Equal("1.0.0",Create().Execute(Custom,EfbAction.Inspect).Installed);
        Assert.Single(Directory.GetDirectories(Root));
    }

    private static void LinkDirectory(string alias,string target)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(alias,target);
            return;
        }
        // NTFS junctions do not require Developer Mode or elevation.
        using var process=Process.Start(new ProcessStartInfo("cmd.exe",$"/d /c mklink /J \"{alias}\" \"{target}\"")
        {
            UseShellExecute=false,CreateNoWindow=true
        })!;
        process.WaitForExit();
        Assert.Equal(0,process.ExitCode);
        Assert.True((File.GetAttributes(alias)&FileAttributes.ReparsePoint)!=0);
    }

    [Fact]
    public void Install_update_uninstall_through_redirected_parent()
    {
        Fixture();
        var physical=Directory.CreateDirectory(Path.Combine(_base,"physical")).FullName;
        var community=Directory.CreateDirectory(Path.Combine(physical,"Community2024")).FullName;
        var alias=Path.Combine(_base,"LocalCache");
        LinkDirectory(alias,physical);
        var choice=new CommunitySelection(CommunityChoice.Custom,Path.Combine(alias,"Community2024"));
        var actual=Path.Combine(community,EfbInstaller.Id);
        try
        {
            var other=Path.Combine(community,"other");
            File.WriteAllText(other,"safe");
            var duplicate=Directory.CreateDirectory(Path.Combine(physical,"Community",EfbInstaller.Id));
            Assert.False(Create().Execute(choice,EfbAction.Inspect).Install);
            duplicate.Delete();
            Assert.Equal("1.0.0",Create().Execute(choice,EfbAction.Install).Installed);
            Assert.True(Directory.Exists(actual));
            Assert.Equal(choice,Create().Read());
            Fixture("1.1.0");
            Assert.Equal("1.1.0",Create().Execute(choice,EfbAction.Update).Installed);
            Assert.Null(Create().Execute(choice,EfbAction.Uninstall).Installed);
            Assert.False(Directory.Exists(actual));
            Assert.Equal("safe",File.ReadAllText(other));
        }
        finally { Directory.Delete(alias); }
    }

    [Fact]
    public void Refuses_retargeted_community_after_install()
    {
        Fixture();
        var first=Directory.CreateDirectory(Path.Combine(_base,"first","Community2024")).FullName;
        var second=Directory.CreateDirectory(Path.Combine(_base,"second","Community2024")).FullName;
        var alias=Path.Combine(_base,"Community");
        var choice=new CommunitySelection(CommunityChoice.Custom,alias);
        LinkDirectory(alias,first);
        try
        {
            Create().Execute(choice,EfbAction.Install);
            Directory.Delete(alias);
            LinkDirectory(alias,second);
            Assert.Throws<IOException>(()=>Create().Execute(choice,EfbAction.Uninstall));
            Assert.True(Directory.Exists(Path.Combine(first,EfbInstaller.Id)));
            Assert.False(Directory.Exists(Path.Combine(second,EfbInstaller.Id)));
        }
        finally { Directory.Delete(alias); }
    }

    [Fact]
    public void Still_rejects_junction_inside_owned_package()
    {
        Fixture();
        Create().Execute(Custom,EfbAction.Install);
        var modules=Path.Combine(Target,"modules");
        var outside=Path.Combine(_base,"outside");
        Directory.Move(modules,outside);
        LinkDirectory(modules,outside);
        try
        {
            Assert.Throws<IOException>(()=>Create().Execute(Custom,EfbAction.Uninstall));
            Assert.True(File.Exists(Path.Combine(outside,"mfdconnect-efb.wasm")));
        }
        finally { Directory.Delete(modules); }
    }

    [Fact]
    public void Same_version_updates_legacy_to_combined_and_removes_only_known_files()
    {
        Fixture();
        var i=Create();
        i.Execute(Custom,EfbAction.Install);
        Fixture(combined:true);
        Assert.True(i.Execute(Custom,EfbAction.Inspect).Update);
        i.Execute(Custom,EfbAction.Update);
        Assert.Equal(5,Directory.GetFiles(Target,"*",SearchOption.AllDirectories).Length);
        Assert.False(i.Execute(Custom,EfbAction.Inspect).Update);
        i.Execute(Custom,EfbAction.Uninstall);
        Assert.False(Directory.Exists(Target));
    }

    [Fact]
    public void Exact_test_package_requires_explicit_update_to_adopt()
    {
        Fixture();
        Create().Execute(Custom,EfbAction.Install);
        Fixture(combined:true);
        foreach (var file in Directory.GetFiles(Path.Combine(Bundle,EfbInstaller.Id),"*",SearchOption.AllDirectories))
        {
            var to=Path.Combine(Target,Path.GetRelativePath(Path.Combine(Bundle,EfbInstaller.Id),file));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(file,to,true);
            File.SetLastWriteTimeUtc(to,File.GetLastWriteTimeUtc(file));
        }
        var i=Create();
        var status=i.Execute(Custom,EfbAction.Inspect);
        Assert.True(status.Update);
        Assert.False(status.Uninstall);
        Assert.Throws<IOException>(()=>Create(()=>true).Execute(Custom,EfbAction.Update));
        Assert.False(i.Execute(Custom,EfbAction.Update).Update);
        Assert.True(i.Execute(Custom,EfbAction.Inspect).Uninstall);
    }

    [Fact]
    public void Combined_rejects_unknown_file_and_legacy_downgrade()
    {
        Fixture(combined:true);
        var i=Create();
        i.Execute(Custom,EfbAction.Install);
        Directory.Delete(Bundle,true);
        Fixture("1.1.0");
        Assert.False(i.Execute(Custom,EfbAction.Inspect).Update);
        File.WriteAllText(Path.Combine(Target,"unexpected.txt"),"do not touch");
        Assert.Throws<InvalidDataException>(()=>i.Execute(Custom,EfbAction.Uninstall));
        Assert.True(File.Exists(Path.Combine(Target,"unexpected.txt")));
    }

    [Fact]
    public void Combined_rejects_modified_checklist()
    {
        Fixture(combined:true);
        Create().Execute(Custom,EfbAction.Install);
        File.AppendAllText(Path.Combine(Target,"html_ui/efb_ui/efb_apps/mfdconnectchk/mfdconnectchk.js"),"changed");
        Assert.Throws<InvalidDataException>(()=>Create().Execute(Custom,EfbAction.Uninstall));
        Assert.True(Directory.Exists(Target));
    }

    [Fact]
    public void Rejects_modified_module()
    {
        Fixture();
        Create().Execute(Custom,EfbAction.Install);
        File.AppendAllText(Path.Combine(Target,"modules","mfdconnect-efb.wasm"),"changed");
        Assert.Throws<InvalidDataException>(()=>Create().Execute(Custom,EfbAction.Uninstall));
        Assert.True(Directory.Exists(Target));
    }
}
