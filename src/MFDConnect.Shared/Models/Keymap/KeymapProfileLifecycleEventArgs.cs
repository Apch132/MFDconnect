namespace MFDConnect.Shared.Models.Keymap;

/// <summary>Event payload for Runtime Keymap profile lifecycle notifications.</summary>
public sealed class KeymapProfileLifecycleEventArgs : EventArgs
{
    public KeymapProfileLifecycleEventArgs(
        KeymapProfileLifecycleKind kind,
        string? previousProfileId,
        string? activeProfileId,
        KeymapProfileActivationResult result,
        KeymapRuntimeProfileDiagnostics diagnostics)
    {
        Kind = kind;
        PreviousProfileId = previousProfileId;
        ActiveProfileId = activeProfileId;
        Result = result ?? throw new ArgumentNullException(nameof(result));
        Diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
    }

    public KeymapProfileLifecycleKind Kind { get; }

    public string? PreviousProfileId { get; }

    public string? ActiveProfileId { get; }

    public KeymapProfileActivationResult Result { get; }

    public KeymapRuntimeProfileDiagnostics Diagnostics { get; }
}
