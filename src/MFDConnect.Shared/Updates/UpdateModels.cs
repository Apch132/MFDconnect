namespace MFDConnect.Shared.Updates;

public enum UpdateLampState
{
    Unknown,
    Checking,
    Disabled,
    UpToDate,
    UpdateAvailable,
    Unreachable,
    CheckError,
    NoRelease,
}

public enum UpdatePhase
{
    Idle,
    Checking,
    Ready,
    Downloading,
    Verifying,
    Verified,
    PreparingInstall,
    WaitingForClose,
    Failed,
}

public sealed record SoftwareUpdatePreferencesState(
    bool AutoCheck,
    bool AutoDownload,
    bool AutoInstall)
{
    public static SoftwareUpdatePreferencesState Defaults { get; } = new(true, false, false);

    public SoftwareUpdatePreferencesState Normalized()
    {
        var check = AutoCheck;
        var download = check && AutoDownload;
        var install = download && AutoInstall;
        return new(check, download, install);
    }
}

public sealed record UpdateSnapshot(
    UpdateLampState Lamp,
    UpdatePhase Phase,
    string InstalledVersion,
    OfficialRelease? Release,
    string Detail,
    long BytesReceived,
    long BytesTotal,
    string? DownloadedPath,
    bool IntegrityVerified,
    string IntegrityDetail,
    bool PanelOpen)
{
    public bool LampClickable => Lamp == UpdateLampState.UpdateAvailable;
    public double Progress => BytesTotal > 0 ? Math.Clamp((double)BytesReceived / BytesTotal, 0, 1) : 0;
}
