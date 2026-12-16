namespace MFDConnect.Shared.Models.Hardware;

/// <summary>
/// Functional button identities for the CarrierAce MFD C (44 push-buttons).
/// Order is stable and independent of HID report bit layout.
/// </summary>
public enum CarrierAceButton
{
    Left1 = 0,
    Left2 = 1,
    Left3 = 2,
    Left4 = 3,
    Left5 = 4,
    Left6 = 5,
    Left7 = 6,
    Left8 = 7,
    Left9 = 8,

    Bottom1 = 9,
    Bottom2 = 10,
    Bottom3 = 11,
    Bottom4 = 12,
    Bottom5 = 13,
    Bottom6 = 14,
    Bottom7 = 15,
    Bottom8 = 16,
    Bottom9 = 17,

    /// <summary>Right column, topmost.</summary>
    Right1 = 18,
    Right2 = 19,
    Right3 = 20,
    Right4 = 21,
    Right5 = 22,
    Right6 = 23,
    Right7 = 24,
    Right8 = 25,
    /// <summary>Right column, bottommost.</summary>
    Right9 = 26,

    /// <summary>Top row, leftmost.</summary>
    Top1 = 27,
    Top2 = 28,
    Top3 = 29,
    Top4 = 30,
    Top5 = 31,
    Top6 = 32,
    Top7 = 33,
    Top8 = 34,
    /// <summary>Top row, rightmost.</summary>
    Top9 = 35,

    GainUp = 36,
    GainDown = 37,
    ContUp = 38,
    ContDown = 39,
    SymUp = 40,
    SymDown = 41,
    Day = 42,
    Ngt = 43,
}
