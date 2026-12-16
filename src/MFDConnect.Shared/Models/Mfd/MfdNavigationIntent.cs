namespace MFDConnect.Shared.Models.Mfd;

/// <summary>Resolved navigation intent — no physical button identity.</summary>
public enum MfdNavigationIntentKind
{
    None = 0,
    GoHome = 1,
    GoBack = 2,
    NavigatePage = 3,
    InvokePageAction = 4,
}

/// <summary>
/// Hardware-free navigation intent produced by the contextual binding layer.
/// </summary>
public sealed record MfdNavigationIntent(
    MfdNavigationIntentKind Kind,
    MfdPageKey? Page = null,
    string? ActionId = null);
