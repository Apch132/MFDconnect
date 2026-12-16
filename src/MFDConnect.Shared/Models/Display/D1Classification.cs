namespace MFDConnect.Shared.Models.Display;

/// <summary>Confidence level for D1 recognition from observable signals only.</summary>
public enum D1Classification
{
    /// <summary>Strong multi-signal recognition (never claimed without real evidence).</summary>
    Confirmed = 0,

    /// <summary>Compatible portrait geometry and/or weak name hints — not certainty.</summary>
    Probable = 1,

    /// <summary>Any usable screen that may be associated manually.</summary>
    Generic = 2,

    /// <summary>Unavailable or unsuitable for MFD placement.</summary>
    Unsupported = 3,
}
