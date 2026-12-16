using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Persistence.Serialization;

/// <summary>
/// Maps between domain models and the versioned JSON document.
/// No business validation — that stays in Core.
/// </summary>
internal static class LauncherConfigurationDocumentMapper
{
    public static LauncherConfigurationDocument ToDocument(LauncherConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return new LauncherConfigurationDocument
        {
            SchemaVersion = configuration.SchemaVersion,
            ConfigurationId = configuration.Id.Value,
            DisplayName = configuration.DisplayName,
            Profile = new ProfileDocument
            {
                ActiveUxProfileId = configuration.ActiveUxProfileId.Value,
                UxProfiles = configuration.UxProfiles.Select(ToDocument).ToList(),
            },
            Instances = configuration.Instances.Select(ToDocument).ToList(),
            DisplayTargets = configuration.DisplayTargets.Select(ToDocument).ToList(),
            HardwareTargets = configuration.HardwareTargets.Select(ToDocument).ToList(),
            Bindings = configuration.FunctionBindings.Select(ToDocument).ToList(),
        };
    }

    public static LauncherConfiguration ToModel(LauncherConfigurationDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        return new LauncherConfiguration(
            Id: new ConfigurationId(document.ConfigurationId),
            SchemaVersion: document.SchemaVersion,
            DisplayName: document.DisplayName ?? "",
            ActiveUxProfileId: new UxProfileId(document.Profile.ActiveUxProfileId),
            UxProfiles: document.Profile.UxProfiles.Select(ToModel).ToList().AsReadOnly(),
            Instances: document.Instances.Select(ToModel).ToList().AsReadOnly(),
            DisplayTargets: document.DisplayTargets.Select(ToModel).ToList().AsReadOnly(),
            HardwareTargets: document.HardwareTargets.Select(ToModel).ToList().AsReadOnly(),
            FunctionBindings: document.Bindings.Select(ToModel).ToList().AsReadOnly());
    }

    private static UxProfileDocument ToDocument(UxProfileConfiguration profile) =>
        new()
        {
            Id = profile.Id.Value,
            Name = profile.Name,
            Theme = profile.Theme,
            BrightnessMode = profile.BrightnessMode.ToString(),
        };

    private static UxProfileConfiguration ToModel(UxProfileDocument document) =>
        new(
            Id: new UxProfileId(document.Id),
            Name: document.Name ?? "",
            Theme: document.Theme ?? "",
            BrightnessMode: ParseEnum(document.BrightnessMode, UxBrightnessMode.Night));

    private static InstanceDocument ToDocument(MfdInstanceConfiguration instance) =>
        new()
        {
            Id = instance.Id.Value,
            DisplayName = instance.DisplayName,
            DisplayOrder = instance.DisplayOrder,
            IsEnabled = instance.IsEnabled,
            DisplayTargetId = instance.DisplayTargetId?.Value,
            HardwareTargetId = instance.HardwareTargetId?.Value,
            Calibration = ToDocument(instance.Calibration),
            InitialDestination = ToDocument(instance.InitialDestination),
            UxProfileOverrideId = instance.UxProfileOverrideId?.Value,
            DisplayMode = instance.DisplayMode.ToString(),
        };

    private static MfdInstanceConfiguration ToModel(InstanceDocument document) =>
        new(
            Id: new MfdInstanceId(document.Id),
            DisplayName: document.DisplayName ?? "",
            DisplayOrder: document.DisplayOrder,
            IsEnabled: document.IsEnabled,
            DisplayTargetId: NullIfEmpty(document.DisplayTargetId) is { } d ? new DisplayTargetId(d) : null,
            HardwareTargetId: NullIfEmpty(document.HardwareTargetId) is { } h ? new HardwareTargetId(h) : null,
            Calibration: ToModel(document.Calibration),
            InitialDestination: ToModel(document.InitialDestination),
            UxProfileOverrideId: NullIfEmpty(document.UxProfileOverrideId) is { } u ? new UxProfileId(u) : null,
            DisplayMode: ParseEnum(document.DisplayMode, MfdDisplayMode.PhysicalD1));

    private static CalibrationDocument ToDocument(D1CalibrationConfiguration calibration) =>
        new()
        {
            OffsetX = calibration.OffsetX,
            OffsetY = calibration.OffsetY,
            Width = calibration.Width,
            Height = calibration.Height,
            SafeInset = calibration.SafeInset,
            State = calibration.State.ToString(),
        };

    private static D1CalibrationConfiguration ToModel(CalibrationDocument? document)
    {
        if (document is null)
        {
            return D1CalibrationConfiguration.Nominal;
        }

        return new D1CalibrationConfiguration(
            OffsetX: document.OffsetX,
            OffsetY: document.OffsetY,
            Width: document.Width,
            Height: document.Height,
            SafeInset: document.SafeInset,
            State: ParseEnum(document.State, CalibrationState.Nominal));
    }

    private static DestinationDocument ToDocument(InitialDestinationConfiguration destination) =>
        new()
        {
            Kind = destination.Kind.ToString(),
            Key = destination.Key,
            DisplayName = destination.DisplayName,
        };

    private static InitialDestinationConfiguration ToModel(DestinationDocument? document)
    {
        if (document is null)
        {
            return new InitialDestinationConfiguration(DestinationKind.Page, "home", "Home");
        }

        return new InitialDestinationConfiguration(
            Kind: ParseEnum(document.Kind, DestinationKind.Page),
            Key: document.Key ?? "",
            DisplayName: document.DisplayName);
    }

    private static DisplayTargetDocument ToDocument(DisplayTargetConfiguration target) =>
        new()
        {
            Id = target.Id.Value,
            DisplayName = target.DisplayName,
            AssociationMode = target.AssociationMode.ToString(),
            ExternalId = target.ExternalId,
            WindowsDisplayNumber = target.WindowsDisplayNumber,
            ExpectedWidth = target.ExpectedWidth,
            ExpectedHeight = target.ExpectedHeight,
            AppliedGeometry = target.AppliedGeometry is null ? null : ToDocument(target.AppliedGeometry),
        };

    private static DisplayTargetConfiguration ToModel(DisplayTargetDocument document) =>
        new(
            Id: new DisplayTargetId(document.Id),
            DisplayName: document.DisplayName ?? "",
            AssociationMode: ParseEnum(document.AssociationMode, AssociationMode.Unresolved),
            ExternalId: document.ExternalId,
            WindowsDisplayNumber: document.WindowsDisplayNumber,
            ExpectedWidth: document.ExpectedWidth,
            ExpectedHeight: document.ExpectedHeight,
            AppliedGeometry: document.AppliedGeometry is null ? null : ToModel(document.AppliedGeometry));

    private static HardwareTargetDocument ToDocument(HardwareTargetConfiguration target) =>
        new()
        {
            Id = target.Id.Value,
            DisplayName = target.DisplayName,
            HardwareKind = target.HardwareKind,
            AssociationMode = target.AssociationMode.ToString(),
            ExternalId = target.ExternalId,
        };

    private static HardwareTargetConfiguration ToModel(HardwareTargetDocument document) =>
        new(
            Id: new HardwareTargetId(document.Id),
            DisplayName: document.DisplayName ?? "",
            HardwareKind: document.HardwareKind ?? "",
            AssociationMode: ParseEnum(document.AssociationMode, AssociationMode.Unresolved),
            ExternalId: document.ExternalId);

    private static BindingDocument ToDocument(FunctionBindingConfiguration binding) =>
        new()
        {
            Id = binding.Id.Value,
            FunctionId = binding.FunctionId,
            PhysicalCommandId = binding.PhysicalCommandId,
        };

    private static FunctionBindingConfiguration ToModel(BindingDocument document) =>
        new(
            Id: new FunctionBindingId(document.Id),
            FunctionId: document.FunctionId ?? "",
            PhysicalCommandId: document.PhysicalCommandId ?? "");

    private static TEnum ParseEnum<TEnum>(string? value, TEnum fallback)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        return Enum.TryParse<TEnum>(value, ignoreCase: true, out var parsed) ? parsed : fallback;
    }

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
