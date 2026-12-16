namespace MFDConnect.Shared.Models.Hardware;

/// <summary>How a configured hardware target was resolved to an observed device.</summary>
public enum HardwareResolutionMethod
{
    Unresolved = 0,
    PersistedIdentity = 1,
    ManualAssociation = 2,
    UniqueConfirmed = 3,
    UniqueProbable = 4,
}
