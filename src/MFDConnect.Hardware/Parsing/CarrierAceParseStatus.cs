namespace MFDConnect.Hardware.Parsing;

/// <summary>Outcome of attempting to parse a raw HID input buffer.</summary>
public enum CarrierAceParseStatus
{
    /// <summary>Report ID 0x01 decoded into a <see cref="MFDConnect.Shared.Models.Hardware.CarrierAceState"/>.</summary>
    Success = 0,

    /// <summary>Recognized but unsupported report (e.g. vendor Report ID 0x02) — safely ignored.</summary>
    Ignored = 1,

    /// <summary>Buffer rejected (null/empty, wrong length, or unexpected Report ID).</summary>
    Rejected = 2,
}
