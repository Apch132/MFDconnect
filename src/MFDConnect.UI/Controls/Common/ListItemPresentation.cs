namespace MFDConnect.UI.Controls.Common;

/// <summary>Presentation-only list row model (no domain / Core types).</summary>
public sealed class ListItemPresentation
{
    public string PrimaryText { get; init; } = string.Empty;

    public string? SecondaryText { get; init; }

    public string? StateText { get; init; }

    public bool IsEnabled { get; init; } = true;
}
