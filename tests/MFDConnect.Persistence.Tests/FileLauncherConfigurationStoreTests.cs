using MFDConnect.Core.Configuration;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Persistence;
using MFDConnect.Persistence.DependencyInjection;
using MFDConnect.Persistence.Stores;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Persistence.Tests;

public sealed class FileLauncherConfigurationStoreTests
{
    [Fact]
    public void FirstLaunch_FileAbsent_ServiceUsesDefault_WithoutWriting()
    {
        using var dir = TempDirectory.Create();
        var path = Path.Combine(dir.Path, LauncherConfigurationPaths.FileName);
        var store = new FileLauncherConfigurationStore(path);

        Assert.False(store.Exists());
        var load = store.Load();
        Assert.Equal(LauncherConfigurationLoadStatus.NotFound, load.Status);

        var service = new InMemoryLauncherConfigurationService(store);
        Assert.Equal(LauncherConfigurationLoadStatus.NotFound, service.LastLoadStatus);
        Assert.True(service.Validation.IsEditableValid);
        Assert.False(service.Validation.IsLaunchable);
        Assert.Contains(service.Current.Instances, i => i.Id == LauncherConfigurationFactory.PrimaryInstanceId);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Save_ThenReload_PreservesExactData()
    {
        using var dir = TempDirectory.Create();
        var path = Path.Combine(dir.Path, LauncherConfigurationPaths.FileName);
        var store = new FileLauncherConfigurationStore(path);
        var service = new InMemoryLauncherConfigurationService(store);

        var displayId = service.AddDisplayTarget(new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            "D1-A",
            AssociationMode.Manual,
            ExternalId: "ext-d1",
            WindowsDisplayNumber: 2,
            ExpectedWidth: 768,
            ExpectedHeight: 1024,
            AppliedGeometry: D1CalibrationConfiguration.Nominal));

        var hardwareId = service.AddHardwareTarget(new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(),
            "MFD-1",
            HardwareKind: "WinWingMfd",
            AssociationMode.Manual,
            ExternalId: "hid-1"));

        var instanceId = service.Current.Instances[0].Id;
        Assert.True(service.AssociateDisplay(instanceId, displayId));
        Assert.True(service.AssociateHardware(instanceId, hardwareId));
        Assert.True(service.RenameInstance(instanceId, "Persisted MFD"));
        service.AddFunctionBinding("nav.toggle", "osb.01");

        var before = service.Current;
        service.Save();
        Assert.True(store.Exists());

        var reloaded = new InMemoryLauncherConfigurationService(store);
        Assert.Equal(LauncherConfigurationLoadStatus.Loaded, reloaded.LastLoadStatus);
        Assert.True(reloaded.Validation.IsEditableValid);

        Assert.Equal(before.Id, reloaded.Current.Id);
        Assert.Equal(before.SchemaVersion, reloaded.Current.SchemaVersion);
        Assert.Equal(before.DisplayName, reloaded.Current.DisplayName);
        Assert.Equal(before.ActiveUxProfileId, reloaded.Current.ActiveUxProfileId);
        Assert.Equal(before.UxProfiles, reloaded.Current.UxProfiles);
        Assert.Equal(before.Instances, reloaded.Current.Instances);
        Assert.Equal(before.DisplayTargets, reloaded.Current.DisplayTargets);
        Assert.Equal(before.HardwareTargets, reloaded.Current.HardwareTargets);
        Assert.Equal(before.FunctionBindings, reloaded.Current.FunctionBindings);
    }

    [Fact]
    public void Save_IsAtomic_TargetNeverPartial()
    {
        using var dir = TempDirectory.Create();
        var path = Path.Combine(dir.Path, LauncherConfigurationPaths.FileName);
        var store = new FileLauncherConfigurationStore(path);
        var service = new InMemoryLauncherConfigurationService(store);
        service.RenameInstance(service.Current.Instances[0].Id, "Atomic");
        service.Save();

        var firstBytes = File.ReadAllBytes(path);
        Assert.NotEmpty(firstBytes);
        Assert.False(File.Exists(path + ".tmp"));

        service.RenameInstance(service.Current.Instances[0].Id, "Atomic-2");
        service.Save();

        var second = File.ReadAllText(path);
        Assert.Contains("Atomic-2", second, StringComparison.Ordinal);
        Assert.False(File.Exists(path + ".tmp"));
        Assert.False(File.Exists(path + ".bak"));
    }

    [Fact]
    public void Load_CorruptedFile_RecoversDefault_AndPersists()
    {
        using var dir = TempDirectory.Create();
        var path = Path.Combine(dir.Path, LauncherConfigurationPaths.FileName);
        File.WriteAllText(path, "{ this is not valid json");

        var store = new FileLauncherConfigurationStore(path);
        var load = store.Load();
        Assert.Equal(LauncherConfigurationLoadStatus.Corrupted, load.Status);

        var service = new InMemoryLauncherConfigurationService(store);
        Assert.Equal(LauncherConfigurationLoadStatus.Corrupted, service.LastLoadStatus);
        Assert.True(service.Validation.IsEditableValid);
        Assert.Contains(service.Current.Instances, i => i.DisplayName.Contains("MFD 1", StringComparison.Ordinal));

        var recovered = File.ReadAllText(path);
        Assert.Contains("schemaVersion", recovered, StringComparison.Ordinal);
        Assert.DoesNotContain("this is not valid json", recovered, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_UnknownVersion_UsesDefault_WithoutOverwritingFile()
    {
        using var dir = TempDirectory.Create();
        var path = Path.Combine(dir.Path, LauncherConfigurationPaths.FileName);
        const string original = """
            {
              "schemaVersion": 99,
              "configurationId": "keep-me",
              "displayName": "Future",
              "profile": { "activeUxProfileId": "x", "uxProfiles": [] },
              "instances": [],
              "displayTargets": [],
              "hardwareTargets": [],
              "bindings": []
            }
            """;
        File.WriteAllText(path, original);

        var store = new FileLauncherConfigurationStore(path);
        Assert.Equal(LauncherConfigurationLoadStatus.UnknownVersion, store.Load().Status);

        var service = new InMemoryLauncherConfigurationService(store);
        Assert.Equal(LauncherConfigurationLoadStatus.UnknownVersion, service.LastLoadStatus);
        Assert.True(service.Validation.IsEditableValid);
        Assert.Equal(original.Replace("\r\n", "\n").Trim(), File.ReadAllText(path).Replace("\r\n", "\n").Trim());
    }

    [Fact]
    public void Reset_ClearsFile_AndRestoresDefault()
    {
        using var dir = TempDirectory.Create();
        var path = Path.Combine(dir.Path, LauncherConfigurationPaths.FileName);
        var store = new FileLauncherConfigurationStore(path);
        var service = new InMemoryLauncherConfigurationService(store);
        service.AddInstance("Extra");
        service.Save();
        Assert.True(store.Exists());

        service.Reset();
        Assert.True(store.Exists());
        Assert.Single(service.Current.Instances);
        Assert.Equal(LauncherConfigurationFactory.PrimaryInstanceId, service.Current.Instances[0].Id);

        var reloaded = new InMemoryLauncherConfigurationService(store);
        Assert.Equal(LauncherConfigurationLoadStatus.Loaded, reloaded.LastLoadStatus);
        Assert.Single(reloaded.Current.Instances);
    }

    [Fact]
    public void Validation_RunsAfterLoad_EditableNotLaunchableAccepted()
    {
        using var dir = TempDirectory.Create();
        var path = Path.Combine(dir.Path, LauncherConfigurationPaths.FileName);
        var store = new FileLauncherConfigurationStore(path);
        var writer = new InMemoryLauncherConfigurationService(store);
        writer.Save();

        var reader = new InMemoryLauncherConfigurationService(store);
        Assert.Equal(LauncherConfigurationLoadStatus.Loaded, reader.LastLoadStatus);
        Assert.True(reader.Validation.IsEditableValid);
        Assert.False(reader.Validation.IsLaunchable);
    }

    [Fact]
    public void Store_HasNoUiAssemblyDependency()
    {
        var persistenceAsm = typeof(FileLauncherConfigurationStore).Assembly.GetName().Name;
        var referenced = typeof(FileLauncherConfigurationStore).Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name)
            .ToArray();

        Assert.Equal("MFDConnect.Persistence", persistenceAsm);
        Assert.DoesNotContain(referenced, n => n is not null && n.Contains("UI", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referenced, n => n is "MFDConnect.UI" or "Microsoft.WinUI" or "Microsoft.Windows.SDK.NET");
    }

    [Fact]
    public void AddMfdPersistence_ThenAddMfdCore_WiresStoreIntoService()
    {
        using var dir = TempDirectory.Create();
        var path = Path.Combine(dir.Path, "wired.json");

        var services = new ServiceCollection();
        services.AddMfdPersistence(path);
        services.AddMfdCore();

        using var provider = services.BuildServiceProvider();
        var store = provider.GetRequiredService<ILauncherConfigurationStore>();
        var service = provider.GetRequiredService<ILauncherConfigurationService>();

        Assert.IsType<FileLauncherConfigurationStore>(store);
        Assert.Equal(LauncherConfigurationLoadStatus.NotFound, service.LastLoadStatus);

        service.Save();
        Assert.True(File.Exists(path));
    }
}

internal sealed class TempDirectory : IDisposable
{
    private TempDirectory(string path) => Path = path;

    public string Path { get; }

    public static TempDirectory Create()
    {
        var path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "MFDConnect.Persistence.Tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return new TempDirectory(path);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }
}
