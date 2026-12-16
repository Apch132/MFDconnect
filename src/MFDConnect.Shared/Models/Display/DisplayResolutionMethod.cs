namespace MFDConnect.Shared.Models.Display;

/// <summary>How a configured display target was resolved to an observed screen.</summary>
public enum DisplayResolutionMethod
{
    Unresolved = 0,
    PersistedIdentity = 1,
    ConfirmedD1 = 2,
    UniqueProbableD1 = 3,
    ManualAssociation = 4,
    WindowsDisplayNumber = 5,
}
