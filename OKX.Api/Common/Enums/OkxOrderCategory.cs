namespace OKX.Api.Common;

/// <summary>
/// OKX Order Category
/// </summary>
public enum OkxOrderCategory : byte
{
    /// <summary>
    /// Normal
    /// </summary>
    [Map("normal")]
    Normal = 1,

    /// <summary>
    /// TWAP
    /// </summary>
    [Map("twap")]
    TWAP = 2,

    /// <summary>
    /// ADL
    /// </summary>
    [Map("adl")]
    ADL = 3,

    /// <summary>
    /// FullLiquidation
    /// </summary>
    [Map("full_liquidation")]
    FullLiquidation = 4,

    /// <summary>
    /// PartialLiquidation
    /// </summary>
    [Map("partial_liquidation")]
    PartialLiquidation = 5,

    /// <summary>
    /// Delivery
    /// </summary>
    [Map("delivery")]
    Delivery = 6,

    /// <summary>
    /// DDH
    /// </summary>
    [Map("ddh")]
    DDH = 7,

    /// <summary>
    /// Automatic conversion.
    /// </summary>
    [Map("auto_conversion")]
    AutoConversion = 8,

    /// <summary>Position close or open resulting from a corporate action. Response only.</summary>
    [Map("rebase")]
    Rebase = 9,
}
