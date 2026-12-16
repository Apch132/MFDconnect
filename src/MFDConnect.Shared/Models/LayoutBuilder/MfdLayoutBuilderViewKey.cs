namespace MFDConnect.Shared.Models.LayoutBuilder;

/// <summary>
/// Internal Layout Builder surfaces (014.x shell — not final CarrierAce chrome).
/// </summary>
public enum MfdLayoutBuilderViewKey
{
    /// <summary>CarrierAce-faithful virtual MFD (49 inputs · screen · OSB · axis · switch).</summary>
    VirtualMfd = 0,

    /// <summary>Assign one main page per navigation / physical key.</summary>
    PageDistribution = 1,

    /// <summary>Assign page-scoped functions (catalogue-filtered only).</summary>
    FunctionDistribution = 2,

    /// <summary>Learn-by-press location capture (virtual click ≡ hardware press).</summary>
    LearnByPress = 3,

    /// <summary>Layout diagnostics (source · validation · projection).</summary>
    Diagnostics = 4,
}
