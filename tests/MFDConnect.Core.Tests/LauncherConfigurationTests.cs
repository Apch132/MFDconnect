using MFDConnect.Core.Configuration;
using MFDConnect.Core.Display;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Session;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Core.Tests;

public sealed class LauncherConfigurationTests
{
    [Fact]
    public void EmptyConfiguration_IsEditableValid_ButNotLaunchable()
    {
        var cfg = LauncherConfigurationFactory.CreateEmpty();
        var result = LauncherConfigurationValidator.Validate(cfg);

        Assert.True(result.IsEditableValid);
        Assert.False(result.IsLaunchable);
        Assert.Empty(cfg.Instances);
    }

    [Fact]
    public void DefaultConfiguration_HasDarkTacticalAndPrimaryInstance_NotLaunchable()
    {
        var cfg = LauncherConfigurationFactory.CreateDefault();
        var result = LauncherConfigurationValidator.Validate(cfg);

        Assert.Equal(LauncherConfiguration.CurrentSchemaVersion, cfg.SchemaVersion);
        Assert.Single(cfg.Instances);
        Assert.Equal(LauncherConfigurationFactory.PrimaryInstanceId, cfg.Instances[0].Id);
        Assert.Equal("MFD 1", cfg.Instances[0].DisplayName);
        Assert.Equal("Dark Tactical", cfg.UxProfiles[0].Name);
        Assert.True(result.IsEditableValid);
        Assert.False(result.IsLaunchable);
        Assert.True(cfg.Instances[0].Calibration.MatchesNominalGeometry);
    }

    [Fact]
    public void AddInstance_SupportsDynamicCollection()
    {
        var service = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());

        var a = service.AddInstance("Alpha");
        var b = service.AddInstance("Bravo");
        var c = service.AddInstance("Charlie");

        Assert.Equal(3, service.Current.Instances.Count);
        Assert.Equal(3, new HashSet<string> { a.Value, b.Value, c.Value }.Count);
        Assert.DoesNotContain(service.Current.Instances, i => i.DisplayName is "Mfd1" or "Mfd2" or "Mfd3");
    }

    [Fact]
    public void RemoveInstance_RemovesByStableId()
    {
        var service = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());
        var id = service.AddInstance("Temp");

        Assert.True(service.RemoveInstance(id));
        Assert.Empty(service.Current.Instances);
        Assert.False(service.RemoveInstance(id));
    }

    [Fact]
    public void Identifiers_MustBeUnique()
    {
        var profile = LauncherConfigurationFactory.CreateDarkTacticalProfile();
        var duplicateId = MfdInstanceId.CreateNew();
        var cfg = new LauncherConfiguration(
            ConfigurationId.CreateNew(),
            LauncherConfiguration.CurrentSchemaVersion,
            "Dup",
            profile.Id,
            [profile],
            [
                new MfdInstanceConfiguration(
                    duplicateId, "One", 0, true, null, null,
                    D1CalibrationConfiguration.Nominal,
                    new InitialDestinationConfiguration(DestinationKind.Page, "home"),
                    null),
                new MfdInstanceConfiguration(
                    duplicateId, "Two", 1, true, null, null,
                    D1CalibrationConfiguration.Nominal,
                    new InitialDestinationConfiguration(DestinationKind.Page, "home"),
                    null),
            ],
            [],
            [],
            []);

        var result = LauncherConfigurationValidator.Validate(cfg);
        Assert.False(result.IsEditableValid);
        Assert.Contains(result.Issues, i => i.Code == "MFD_ID_DUP");
    }

    [Fact]
    public void RenameInstance_UpdatesDisplayName()
    {
        var service = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());
        var id = service.AddInstance("Old");

        Assert.True(service.RenameInstance(id, "New Name"));
        Assert.Equal("New Name", service.Current.Instances.Single().DisplayName);
        Assert.False(service.RenameInstance(id, "   "));
    }

    [Fact]
    public void SetInstanceEnabled_TogglesWithoutAffectingOthers()
    {
        var service = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());
        var a = service.AddInstance("A");
        var b = service.AddInstance("B");

        Assert.True(service.SetInstanceEnabled(a, false));
        Assert.False(service.Current.Instances.Single(i => i.Id == a).IsEnabled);
        Assert.True(service.Current.Instances.Single(i => i.Id == b).IsEnabled);
    }

    [Fact]
    public void ActiveUxProfile_IsShared_NotMergedWithRuntime()
    {
        var service = new InMemoryLauncherConfigurationService();
        var cfg = service.Current;

        Assert.All(cfg.Instances, i => Assert.Null(i.UxProfileOverrideId));
        Assert.Equal(LauncherConfigurationFactory.DarkTacticalProfileId, cfg.ActiveUxProfileId);
        Assert.DoesNotContain(typeof(SessionState).Name, cfg.GetType().GetProperties().Select(p => p.Name));
    }

    [Fact]
    public void AssociateDisplay_LinksExistingTarget()
    {
        var service = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());
        var instanceId = service.AddInstance("MFD");
        var displayId = service.AddDisplayTarget(new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            "D1 Intent",
            AssociationMode.Manual,
            ExternalId: "display-d1-sim",
            WindowsDisplayNumber: null,
            ExpectedWidth: D1Geometry.PhysicalWidth,
            ExpectedHeight: D1Geometry.PhysicalHeight,
            AppliedGeometry: D1CalibrationConfiguration.Nominal));

        Assert.True(service.AssociateDisplay(instanceId, displayId));
        Assert.Equal(displayId, service.Current.Instances.Single().DisplayTargetId);
    }

    [Fact]
    public void AssociateHardware_LinksExistingTarget()
    {
        var service = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());
        var instanceId = service.AddInstance("MFD");
        var hardwareId = service.AddHardwareTarget(new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(),
            "MFD Intent",
            "MFD",
            AssociationMode.Manual,
            ExternalId: "mfd-sim-1"));

        Assert.True(service.AssociateHardware(instanceId, hardwareId));
        Assert.Equal(hardwareId, service.Current.Instances.Single().HardwareTargetId);
    }

    [Fact]
    public void MissingTargetReference_IsReportedAsError()
    {
        var profile = LauncherConfigurationFactory.CreateDarkTacticalProfile();
        var missing = DisplayTargetId.CreateNew();
        var cfg = new LauncherConfiguration(
            ConfigurationId.CreateNew(),
            LauncherConfiguration.CurrentSchemaVersion,
            "Bad ref",
            profile.Id,
            [profile],
            [
                new MfdInstanceConfiguration(
                    MfdInstanceId.CreateNew(), "X", 0, true, missing, null,
                    D1CalibrationConfiguration.Nominal,
                    new InitialDestinationConfiguration(DestinationKind.Page, "home"),
                    null),
            ],
            [],
            [],
            []);

        var result = LauncherConfigurationValidator.Validate(cfg);
        Assert.Contains(result.Issues, i => i.Code == "MFD_DISPLAY_MISSING");
        Assert.False(result.IsEditableValid);
    }

    [Fact]
    public void NominalCalibration_MatchesDoctrineGeometry()
    {
        var cal = D1CalibrationConfiguration.Nominal;

        Assert.Equal(0, cal.OffsetX);
        Assert.Equal(256, cal.OffsetY);
        Assert.Equal(768, cal.Width);
        Assert.Equal(768, cal.Height);
        Assert.Equal(D1Geometry.PhysicalWidth, 768);
        Assert.Equal(D1Geometry.PhysicalHeight, 1024);
        Assert.True(cal.MatchesNominalGeometry);
        Assert.Equal(CalibrationState.Nominal, cal.State);
    }

    [Fact]
    public void InvalidCalibration_IsRejectedByService()
    {
        var service = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());
        var id = service.AddInstance("MFD");

        Assert.False(service.SetCalibration(id, new D1CalibrationConfiguration(0, 256, 0, 768, 8, CalibrationState.Custom)));
        Assert.True(service.Current.Instances.Single().Calibration.MatchesNominalGeometry);
    }

    [Fact]
    public void SetInitialDestination_AcceptsTypedDestination()
    {
        var service = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());
        var id = service.AddInstance("MFD");
        var destination = new InitialDestinationConfiguration(DestinationKind.Mode, "night-overlay", "Night overlay");

        Assert.True(service.SetInitialDestination(id, destination));
        Assert.Equal(DestinationKind.Mode, service.Current.Instances.Single().InitialDestination.Kind);
        Assert.Equal("night-overlay", service.Current.Instances.Single().InitialDestination.Key);
    }

    [Fact]
    public void FunctionBinding_DetectsFunctionConflict()
    {
        var service = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());
        service.AddFunctionBinding("fn.zoom", "osb.1");
        service.AddFunctionBinding("fn.zoom", "osb.2");

        var result = service.Validate();
        Assert.Contains(result.Issues, i => i.Code == "BIND_FUNCTION_CONFLICT");
        Assert.False(result.IsEditableValid);
    }

    [Fact]
    public void Default_IsEditableButNotLaunchable()
    {
        var service = new InMemoryLauncherConfigurationService();
        Assert.True(service.Validation.IsEditableValid);
        Assert.False(service.Validation.IsLaunchable);
    }

    [Fact]
    public void CompleteAssociations_MakeConfigurationLaunchable()
    {
        var service = CreateLaunchableService();
        Assert.True(service.Validation.IsLaunchable);
        Assert.True(service.Validation.IsEditableValid);
    }

    [Fact]
    public void ConfigurationChanged_NotifiesAfterMutation()
    {
        var service = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());
        var count = 0;
        service.ConfigurationChanged += (_, _) => count++;

        service.AddInstance("One");
        Assert.Equal(1, count);
    }

    [Fact]
    public void ExposedCollections_AreNotDirectlyMutable()
    {
        var service = new InMemoryLauncherConfigurationService();
        Assert.IsAssignableFrom<IReadOnlyList<MfdInstanceConfiguration>>(service.Current.Instances);
        Assert.ThrowsAny<Exception>(() =>
        {
            var list = (IList<MfdInstanceConfiguration>)service.Current.Instances;
            list.Clear();
        });
    }

    [Fact]
    public void Model_HasNoFixedMfdSlots()
    {
        var cfg = LauncherConfigurationFactory.CreateDefault();
        var names = typeof(LauncherConfiguration).GetProperties().Select(p => p.Name);
        Assert.DoesNotContain("Mfd1", names);
        Assert.DoesNotContain("Mfd2", names);
        Assert.DoesNotContain("Mfd3", names);
        Assert.IsAssignableFrom<IReadOnlyList<MfdInstanceConfiguration>>(cfg.Instances);
    }

    [Fact]
    public void Model_HasNoWindowsHidOrSimConnectDependencies()
    {
        var assembly = typeof(LauncherConfiguration).Assembly;
        var referenced = assembly.GetReferencedAssemblies().Select(a => a.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.DoesNotContain(referenced, n => n is not null && n.Contains("Microsoft.UI", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referenced, n => n is not null && n.Contains("SimConnect", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referenced, n => n is not null && n.Contains("Hid", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void FakeProviders_RemainDistinctFromConfiguration()
    {
        var displays = new FakeDisplayProvider();
        var hardware = new FakeHardwareProvider();
        var service = new InMemoryLauncherConfigurationService();

        Assert.Equal(2, displays.DisplayCount);
        Assert.Single(hardware.GetDevices());
        Assert.Empty(service.Current.DisplayTargets);
        Assert.Empty(service.Current.HardwareTargets);
    }

    [Fact]
    public async Task Start_WithNonLaunchableConfiguration_DoesNotBecomeRunning()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        var session = CreateOrchestrator(configuration);

        var result = await session.StartAsync();

        Assert.False(result.Succeeded);
        Assert.Equal(SessionState.Idle, session.State);
        Assert.Contains("not launchable", session.StatusLabel, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Start_WithLaunchableConfiguration_BecomesRunning()
    {
        var configuration = CreateLaunchableService();
        var session = CreateOrchestrator(configuration);

        var result = await session.StartAsync();

        Assert.True(result.Succeeded);
        Assert.Equal(SessionState.Running, session.State);
        Assert.Equal("Running", session.StatusLabel);

        await session.StopAsync();
        Assert.Equal(SessionState.Stopped, session.State);
    }

    [Fact]
    public void AssociateDisplay_RejectsUnknownTarget()
    {
        var service = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());
        var instanceId = service.AddInstance("MFD");

        Assert.False(service.AssociateDisplay(instanceId, DisplayTargetId.CreateNew()));
        Assert.Null(service.Current.Instances.Single().DisplayTargetId);
    }

    private static LauncherSessionOrchestrator CreateOrchestrator(ILauncherConfigurationService configuration)
    {
        var displays = new FakeDisplayProvider();
        return new(
            configuration,
            displays,
            new SessionStartValidator(),
            new SessionPlanner(displays, new DisplayTargetResolver()),
            new FakeSessionSharedResourceFactory(),
            new FakeMfdRuntimeInstanceFactory());
    }

    private static InMemoryLauncherConfigurationService CreateLaunchableService()
    {
        var service = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());
        var instanceId = service.AddInstance("Ready MFD");
        var displayId = service.AddDisplayTarget(new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            "D1",
            AssociationMode.Manual,
            "ext-d1",
            2,
            D1Geometry.PhysicalWidth,
            D1Geometry.PhysicalHeight,
            D1CalibrationConfiguration.Nominal));
        var hardwareId = service.AddHardwareTarget(new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(),
            "MFD",
            "MFD",
            AssociationMode.Manual,
            "ext-mfd"));

        Assert.True(service.AssociateDisplay(instanceId, displayId));
        Assert.True(service.AssociateHardware(instanceId, hardwareId));
        return service;
    }
}
