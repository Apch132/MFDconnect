namespace MFDConnect.Shared.Models.Mfd;

/// <summary>Stable domain action ids for INFO / SIM STATUS (never HID button numbers).</summary>
public static class SimStatusActionIds
{
    public const string Overview = "info.overview";
    public const string Session = "info.session";
    public const string Aircraft = "info.aircraft";
    public const string Collector = "info.collector";
    public const string Systems = "info.systems";
    public const string Availability = "info.availability";
    public const string Capabilities = "info.capabilities";
    public const string NextGroup = "info.next-group";
    public const string PrevGroup = "info.prev-group";
    /// <summary>TEMPORARY (016.7.1A) — show ValueBag / residual probe section.</summary>
    public const string BagProbe = "info.bag-probe";
    /// <summary>TEMPORARY (016.7.1A) — one-shot dump to %LOCALAPPDATA%\MFDConnect\Diagnostics\.</summary>
    public const string DumpTelemetryBag = "info.dump-telemetry-bag";
}
