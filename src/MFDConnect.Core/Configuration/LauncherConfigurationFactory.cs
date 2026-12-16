using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Core.Configuration;

/// <summary>
/// Builds default and empty launcher configurations.
/// Choice documented: Core owns defaults (Configuration project remains a future settings shell).
/// Default includes one real primary MFD instance with no associations — editable, not launchable until bound.
/// </summary>
public static class LauncherConfigurationFactory
{
    public static readonly UxProfileId DarkTacticalProfileId = new("ux-dark-tactical");

    /// <summary>Primary physical MFD instance for the nominal D1 path.</summary>
    public static readonly MfdInstanceId PrimaryInstanceId = new("mfd-1");

    /// <summary>Legacy id kept for migration of pre-0.8.6.1 configs.</summary>
    public static readonly MfdInstanceId LegacyDemoInstanceId = new("mfd-demo-1");

    [Obsolete("Use PrimaryInstanceId.")]
    public static readonly MfdInstanceId DemoInstanceId = PrimaryInstanceId;

    public static LauncherConfiguration CreateEmpty()
    {
        var profile = CreateDarkTacticalProfile();
        return new LauncherConfiguration(
            Id: ConfigurationId.CreateNew(),
            SchemaVersion: LauncherConfiguration.CurrentSchemaVersion,
            DisplayName: "Empty",
            ActiveUxProfileId: profile.Id,
            UxProfiles: [profile],
            Instances: [],
            DisplayTargets: [],
            HardwareTargets: [],
            FunctionBindings: []);
    }

    public static LauncherConfiguration CreateDefault()
    {
        var profile = CreateDarkTacticalProfile();
        var primary = new MfdInstanceConfiguration(
            Id: PrimaryInstanceId,
            DisplayName: LauncherConfigurationNormalizer.PrimaryInstanceDisplayName,
            DisplayOrder: 0,
            IsEnabled: true,
            DisplayTargetId: null,
            HardwareTargetId: null,
            Calibration: D1CalibrationConfiguration.Nominal,
            InitialDestination: new InitialDestinationConfiguration(
                DestinationKind.Page,
                Key: "home",
                DisplayName: "Home"),
            UxProfileOverrideId: null);

        return new LauncherConfiguration(
            Id: ConfigurationId.CreateNew(),
            SchemaVersion: LauncherConfiguration.CurrentSchemaVersion,
            DisplayName: "Default",
            ActiveUxProfileId: profile.Id,
            UxProfiles: [profile],
            Instances: [primary],
            DisplayTargets: [],
            HardwareTargets: [],
            FunctionBindings: []);
    }

    public static UxProfileConfiguration CreateDarkTacticalProfile() =>
        new(
            Id: DarkTacticalProfileId,
            Name: "Dark Tactical",
            Theme: "DarkTactical",
            BrightnessMode: UxBrightnessMode.Night);
}
