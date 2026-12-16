using CommunityToolkit.Mvvm.ComponentModel;
using MFDConnect.Shared;

namespace MFDConnect.UI.ViewModels;

/// <summary>
/// Root ViewModel for the native development shell (no business features).
/// Values are explicit development placeholders — not live providers.
/// </summary>
public partial class ShellViewModel : ObservableObject
{
    public string ProductName { get; } = ProductInfo.Name;

    public string ProductVersion { get; } = ProductInfo.Version;

    public string ModeLabel { get; } = "DEV";

    public string ActivePageLabel { get; } = "Development Shell";

    public string SimConnectStatus { get; } = "Non connecté";

    public string HardwareStatus { get; } = "Non détecté";

    public string ProfileStatus { get; } = "Aucun profil actif";

    public string ThemeLabel { get; } = "MFDConnect";

    public string PhysicalGeometryLabel { get; } =
        $"{D1Geometry.PhysicalWidth} × {D1Geometry.PhysicalHeight}";

    public string HiddenGeometryLabel { get; } =
        $"{D1Geometry.PhysicalWidth} × {D1Geometry.HiddenHeight} · y = 0";

    public string VisibleGeometryLabel { get; } =
        $"{D1Geometry.VisibleWidth} × {D1Geometry.VisibleHeight} · y = {D1Geometry.VisibleOffsetY}";

    public string SafeGeometryLabel { get; } =
        $"{D1Geometry.SafeWidth} × {D1Geometry.SafeHeight} · inset {D1Geometry.SafeInsetX} px";

    public string DataProvenanceLabel { get; } = "Données de développement (placeholders)";

    public string HeaderSubtitle { get; } = "Coquille native de développement";

    public IReadOnlyList<string> ModulePlaceholders { get; } =
    (string[])[
        "HUD",
        "MAP",
        "ENGINE",
        "SYSTEMS",
        "RADIO",
        "HARDWARE",
        "SETTINGS",
    ];
}
