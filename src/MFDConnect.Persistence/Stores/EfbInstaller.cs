using MFDConnect.Shared.Contracts;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

namespace MFDConnect.Persistence.Stores;

public sealed class EfbInstaller(string bundle,string preferences,Func<bool>? running=null) : IEfbInstaller
{
    public const string Id="apch132-mfdconnect-efb-bridge";
    private const string Module="modules/mfdconnect-efb.wasm";
    private const string Sample="mycompany-module-standalone";
    private const string App="html_ui/efb_ui/efb_apps/mfdconnectchk";
    private const string Js=App+"/mfdconnectchk.js";
    private const string Css=App+"/mfdconnectchk.css";
    private static readonly string[] LegacyFiles=["manifest.json","layout.json",Module];
    private static readonly string[] CombinedFiles=[..LegacyFiles,Js,Css];
    private static string[] Files(Package info)
    {
        if (info.sha256 is null) throw new InvalidDataException("Missing hashes.");
        var files=info.sha256.Count==5?CombinedFiles:LegacyFiles;
        if (info.sha256.Count!=files.Length || files.Any(f=>!info.sha256.ContainsKey(f)))
            throw new InvalidDataException("Unexpected bridge files.");
        return files;
    }
    private static void VerifyTree(string dir,string[] files,string prefix="")
    {
        Safe(dir);
        var expected=files.Select(f=>f.Split('/')[0]).Distinct(StringComparer.Ordinal).ToArray();
        var actual=Directory.EnumerateFileSystemEntries(dir).ToArray();
        if (actual.Length!=expected.Length || actual.Any(p=>!expected.Contains(Path.GetFileName(p),StringComparer.Ordinal)))
            throw new InvalidDataException("Unexpected bridge contents.");
        foreach (var name in expected)
        {
            var path=Path.Combine(dir,name);
            Safe(path);
            var children=files.Where(f=>f.StartsWith(name+"/",StringComparison.Ordinal)).Select(f=>f[(name.Length+1)..]).ToArray();
            if (children.Length>0) VerifyTree(path,children,prefix+name+"/");
            else if (!File.Exists(path)) throw new InvalidDataException("Missing bridge file: "+prefix+name);
        }
    }
    private sealed record Package(string id,int protocol,string version,Dictionary<string,string> sha256);
    private sealed record Settings(int Schema,CommunitySelection Selection,string? Root=null,Package? Owned=null);
    private readonly object _gate=new();

    private static bool SimulatorOpen()
    {
        foreach (var name in new[]{"FlightSimulator2024","FlightSimulator","FlightSimulator2024DevMode"})
        {
            var processes=Process.GetProcessesByName(name);
            foreach (var p in processes) p.Dispose();
            if (processes.Length!=0) return true;
        }
        return false;
    }

    private static void Safe(string path)
    {
        for (string? p=Path.GetFullPath(path);p!=null;p=Path.GetDirectoryName(p))
            if ((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Redirected paths are not supported.");
    }

    // Only the user-selected Community root (and its sibling for duplicate checks)
    // may traverse directory links. Package contents, source and receipts still use Safe.
    private static string ResolveCommunityDirectory(string path)
    {
        int remaining=32;
        string Resolve(string input)
        {
            // ResolveLinkTarget may return an extended DOS path on Windows.
            if (OperatingSystem.IsWindows() && input.StartsWith(@"\\?\",StringComparison.Ordinal)
                && input.Length>=7 && char.IsAsciiLetter(input[4]) && input[5]==':' && input[6]=='\\')
                input=input[4..];
            if (!Path.IsPathFullyQualified(input) || input.StartsWith(@"\\",StringComparison.Ordinal))
                throw new IOException("Community must resolve to an absolute local directory.");
            var full=Path.GetFullPath(input);
            var volume=Path.GetPathRoot(full)!;
            var current=volume;
            foreach (var part in full[volume.Length..].Split(
                [Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar],StringSplitOptions.RemoveEmptyEntries))
            {
                current=Path.Combine(current,part);
                var attributes=File.GetAttributes(current);
                if ((attributes&FileAttributes.ReparsePoint)!=0)
                {
                    if (--remaining<0) throw new IOException("Too many Community directory links.");
                    var link=Directory.ResolveLinkTarget(current,false)
                        ?? throw new IOException("Unsupported Community directory redirection.");
                    current=Resolve(link.FullName);
                }
                if (!Directory.Exists(current))
                    throw new IOException("Community directory link target is missing or not a directory.");
            }
            return Path.TrimEndingDirectorySeparator(current);
        }
        var resolved=Resolve(path);
        Safe(resolved);
        return resolved;
    }

    private static bool SamePath(string a,string b) =>
        string.Equals(a,b,OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal);

    private static void CheckCommunityRoot(string selected,string resolved)
    {
        if (!SamePath(ResolveCommunityDirectory(selected),resolved))
            throw new IOException("Community destination changed. Refresh before proceeding.");
    }

    private static bool Exists(string path)
    {
        try { File.GetAttributes(path); return true; }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }

    private static byte[] ReadFile(string path,int limit=65536)
    {
        Safe(path);
        using var stream=File.OpenRead(path);
        if (stream.Length is 0 || stream.Length>limit) throw new InvalidDataException("Unexpected file size.");
        var bytes=new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    private static T Json<T>(string file) where T:class =>
        JsonSerializer.Deserialize<T>(ReadFile(file)) ?? throw new InvalidDataException("Invalid document.");

    private Settings Load()
    {
        if (!Exists(preferences)) return new(1,new());
        var s=Json<Settings>(preferences);
        if (s.Schema!=1 || s.Selection==null || !Enum.IsDefined(s.Selection.Choice) ||
            s.Selection.Custom==null || (s.Owned==null)!=(s.Root==null))
            throw new InvalidDataException("Invalid EFB settings. Original preserved.");
        return s;
    }

    public CommunitySelection Read() { lock (_gate) return Load().Selection; }

    private void Save(Settings s)
    {
        var dir=Path.GetDirectoryName(Path.GetFullPath(preferences))!;
        Directory.CreateDirectory(dir);
        var temp=preferences+"."+Guid.NewGuid().ToString("N");
        try
        {
            using (var stream=File.Open(temp,FileMode.CreateNew,FileAccess.Write)) JsonSerializer.Serialize(stream,s);
            File.Move(temp,preferences,true);
        }
        finally { File.Delete(temp); }
    }

    private static void Verify(string dir,Package info)
    {
        if (info.id!=Id || info.protocol!=2 || !Version.TryParse(info.version,out var version) ||
            version.Build<0)
            throw new InvalidDataException("Incompatible or modified bridge.");
        var expected=Files(info);
        VerifyTree(dir,expected);
        foreach (string name in expected)
        {
            string path=Path.Combine(dir,name);
            var bytes=ReadFile(path,name==Module||name==Js?8*1024*1024:65536);
            if (!info.sha256.TryGetValue(name,out var hash) || Convert.ToHexString(SHA256.HashData(bytes))!=hash)
                throw new InvalidDataException("Bridge SHA256 mismatch.");
            if (name==Module)
            {
                if (!bytes.AsSpan().StartsWith("\0asm\u0001\0\0\0"u8) ||
                    bytes.AsSpan().IndexOf("mfd_efb_protocol_2"u8)<0 || bytes.AsSpan().IndexOf("__stack_chk_fail"u8)>=0)
                    throw new InvalidDataException("Incorrect WASM protocol or imports.");
                continue;
            }
            if (name==Js)
            {
                if (bytes.AsSpan().IndexOf("MFDConnect-CHK-Runtime"u8)<0 ||
                    bytes.AsSpan().IndexOf("checkedDiff="u8)<0 ||
                    bytes.AsSpan().IndexOf("groupsChecked="u8)<0 ||
                    bytes.AsSpan().IndexOf("MFDConnect-CHK-Isolated-Probe"u8)>=0)
                    throw new InvalidDataException("Incorrect checklist runtime.");
                continue;
            }
            if (name==Css) continue;
            using var doc=JsonDocument.Parse(bytes);
            var root=doc.RootElement;
            if (name=="manifest.json")
            {
                if (root.GetProperty("creator").GetString()!="Apch132" ||
                    root.GetProperty("title").GetString()!="MFDConnect EFB Bridge" ||
                    string.IsNullOrEmpty(root.GetProperty("content_type").GetString()) ||
                    !Version.TryParse(root.GetProperty("minimum_game_version").GetString(),out _) ||
                    root.GetProperty("package_version").GetString()!=info.version)
                    throw new InvalidDataException("Wrong manifest.");
            }
            else
            {
                var files=root.GetProperty("content");
                var assets=expected.Skip(2).ToHashSet(StringComparer.Ordinal);
                if (files.GetArrayLength()!=assets.Count) throw new InvalidDataException("Wrong layout.");
                foreach (var entry in files.EnumerateArray())
                {
                    var rel=entry.GetProperty("path").GetString();
                    if (rel is null || !assets.Remove(rel)) throw new InvalidDataException("Wrong layout path.");
                    var asset=new FileInfo(Path.Combine(dir,rel));
                    if (entry.GetProperty("size").GetInt64()!=asset.Length ||
                        entry.GetProperty("date").GetInt64()!=asset.LastWriteTimeUtc.ToFileTimeUtc())
                        throw new InvalidDataException("Wrong layout metadata.");
                }
            }
        }
    }

    public EfbInspection Execute(CommunitySelection selection,EfbAction action)
    {
        lock (_gate)
        {
            var state=Load();
            var folder=selection.Folder.Trim();
            if (selection.Choice==CommunityChoice.Custom && folder.Length==0)
            {
                if (state.Selection!=selection) Save(state with {Selection=selection});
                throw new IOException("Browse to the active Community folder.");
            }
            if (!Path.IsPathFullyQualified(folder) || folder.StartsWith(@"\\") ||
                folder.Split(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar).Any(x=>x.EndsWith('.') || x.EndsWith(' ')))
                throw new IOException("Select an absolute local Community folder.");
            var root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
            var leaf=Path.GetFileName(root);
            if (leaf is not ("Community" or "Community2024")) throw new IOException("Select Community2024 or Community explicitly.");
            if (selection.Choice==CommunityChoice.Custom) selection=selection with {Custom=root};
            if (state.Selection!=selection) Save(state=state with {Selection=selection});
            var sibling=Path.Combine(Path.GetDirectoryName(root)!,leaf=="Community"?"Community2024":"Community");
            if (!Directory.Exists(root))
                throw new IOException("Folder absent. Use Custom to select the actual Community2024 or Community directory.");
            var selectedRoot=root;
            root=ResolveCommunityDirectory(selectedRoot);
            if (Exists(sibling)) sibling=ResolveCommunityDirectory(sibling);
            if (state.Root!=null && !SamePath(state.Root,root))
                throw new IOException("Uninstall the previous bridge first: "+state.Root);
            var target=Path.Combine(root,Id);
            Package? source=null;
            string? problem=null;
            try
            {
                var candidate=Json<Package>(Path.Combine(bundle,"bridge.json"));
                var abi=Json<Layout>(Path.Combine(bundle,"abi.json"));
                if (abi is not {Bus: >0, Data: >=24 and <=128, Facility: >0, End: >0, Payload: >=16 and <=128, Conflict: >0} ||
                    new[]{abi.EventId,abi.Index,abi.Total}.Any(x=>x<12 || x>abi.Data-4))
                    throw new InvalidDataException("Invalid ABI.");
                Verify(Path.Combine(bundle,Id),candidate);
                source=candidate;
            }
            catch (Exception ex) { problem="Package source unavailable. Run tools/EfbBridge/Build.ps1. "+ex.Message; }
            // A manually tested combined package may be adopted only if it matches the trusted
            // bundle exactly and the old receipt identifies the same FPL module. Explicit Update
            // with MSFS closed is still required; an unrelated/unmanaged install is never adopted.
            var old=state.Owned;
            bool adopt=false;
            if (Exists(target))
            {
                if (old==null) throw new IOException("Incompatible or unmanaged package. Nothing overwritten.");
                try { Verify(target,old); }
                catch (InvalidDataException) when (source!=null && old.id==Id && old.protocol==2 && old.sha256?.Count==3 &&
                    source.sha256.Count==5 && Version.Parse(source.version)>=Version.Parse(old.version) &&
                    old.sha256.TryGetValue(Module,out var oldModule) && oldModule==source.sha256[Module])
                {
                    Verify(target,source);
                    adopt=true;
                }
            }
            else if (old!=null) throw new IOException("Recorded installation is missing. Restore it before proceeding.");
            if (Exists(Path.Combine(root,"mycompany-efb-templateapp")) || Exists(Path.Combine(sibling,"mycompany-efb-templateapp")))
                problem="Remove the isolated EFB template manually with MSFS closed before installing.";
            if (Exists(Path.Combine(root,Sample)) || Exists(Path.Combine(sibling,Sample)))
                problem="Remove mycompany-module-standalone manually with MSFS closed before installing.";
            if (!SamePath(root,sibling) && Exists(Path.Combine(sibling,Id))) problem="Duplicate bridge in "+sibling;
            bool update=old!=null && source!=null && (Version.Parse(source.version)>Version.Parse(old.version) ||
                (source.version==old.version && (source.sha256.Count!=old.sha256.Count ||
                    source.sha256.Any(kv=>!old.sha256.TryGetValue(kv.Key,out var hash)||hash!=kv.Value))));
            // Do not downgrade a combined install to an FPL-only developer bundle.
            if (old?.sha256.Count==5 && source?.sha256.Count==3) update=false;
            var status=new EfbInspection(problem ?? (adopt?"Test package verified · Update to adopt":old==null?"Absent":update?"Update available":old.sha256.Count==5?"Installed · FPL + CHK":"Installed · FPL only"),
                old?.version,source?.version,problem==null && old==null,problem==null && update,old!=null && !adopt);
            if (action==EfbAction.Inspect) return status;
            if (!(action switch {EfbAction.Install=>status.Install,EfbAction.Update=>status.Update,
                EfbAction.Uninstall=>status.Uninstall,_=>false})) throw new IOException(status.State);
            if ((running??SimulatorOpen)()) throw new IOException("Close MSFS before changing the bridge.");
            if (adopt && action==EfbAction.Update)
            {
                CheckCommunityRoot(selectedRoot,root);
                Verify(target,source!);
                if ((running??SimulatorOpen)()) throw new IOException("MSFS started. Operation cancelled.");
                Save(state with {Root=root,Owned=source});
            }
            else Change(selectedRoot,root,target,state,action==EfbAction.Uninstall?null:source);
            return Execute(selection,EfbAction.Inspect);
        }
    }

    private sealed record Layout(int Bus,int EventId,int Index,int Total,int Data,int Facility,int End,int Payload,int Conflict);

    private static void RemoveKnown(string dir)
    {
        Safe(dir);
        foreach (var name in CombinedFiles)
        {
            var file=Path.Combine(dir,name);
            if (Exists(file)) { Safe(file); File.Delete(file); }
        }
        foreach (var rel in new[]{App,"html_ui/efb_ui/efb_apps","html_ui/efb_ui","html_ui","modules"})
        {
            var folder=Path.Combine(dir,rel);
            if (Exists(folder)) { Safe(folder); Directory.Delete(folder); }
        }
        Directory.Delete(dir);
    }

    private void Change(string selectedRoot,string root,string target,Settings state,Package? next)
    {
        CheckCommunityRoot(selectedRoot,root);
        var stage=Path.Combine(root,".mfd-stage-"+Guid.NewGuid().ToString("N"));
        var backup=Path.Combine(root,".mfd-previous-"+Guid.NewGuid().ToString("N"));
        bool moved=false,installed=false;
        try
        {
            if (next!=null)
            {
                Directory.CreateDirectory(Path.Combine(stage,"modules"));
                Safe(Path.Combine(stage,"modules"));
                foreach (var file in Files(next))
                {
                    var from=Path.Combine(bundle,Id,file);
                    var to=Path.Combine(stage,file);
                    Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                    Safe(Path.GetDirectoryName(to)!);
                    File.Copy(from,to,false);
                    File.SetLastWriteTimeUtc(to,File.GetLastWriteTimeUtc(from));
                }
                Verify(stage,next);
            }
            if ((running??SimulatorOpen)()) throw new IOException("MSFS started. Operation cancelled.");
            CheckCommunityRoot(selectedRoot,root);
            if (state.Owned!=null)
            {
                Verify(target,state.Owned);
                Directory.Move(target,backup);
                moved=true;
            }
            if (next!=null)
            {
                Directory.Move(stage,target);
                installed=true;
                Verify(target,next);
            }
            Save(state with {Root=next==null?null:root,Owned=next});
        }
        catch
        {
            if (installed) Directory.Move(target,stage);
            if (moved) Directory.Move(backup,target);
            throw;
        }
        finally { if (Exists(stage)) RemoveKnown(stage); }
        if (moved)
        {
            Verify(backup,state.Owned!);
            RemoveKnown(backup);
        }
    }
}
