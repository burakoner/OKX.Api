namespace OKX.Api.Public;

/// <summary>
/// OKX Insurance Type
/// </summary>
public enum OkxPublicInsuranceType : byte
{
    /// <summary>
    /// All current types. The client omits the type filter.
    /// </summary>
    [Map("all")]
    All = 1,

    /// <summary>
    /// LiquidationBalanceDeposit
    /// </summary>
    [Map("liquidation_balance_deposit")]
    LiquidationBalanceDeposit = 2,

    /// <summary>
    /// BankruptcyLoss
    /// </summary>
    [Map("bankruptcy_loss")]
    BankruptcyLoss = 3,

    /// <summary>Signed daily net transfer between the security fund and other platform accounts.</summary>
    [Map("rebalance")]
    Rebalance = 6,

    /// <summary>
    /// Platform revenue. Removed by OKX. Historical values only.
    /// </summary>
    [Obsolete("OKX has deprecated platform_revenue. Removed from the current API.")]
    [Map("platform_revenue")]
    PlatformRevenue = 4,

    /// <summary>
    /// ADL history. Removed by OKX. Historical values only.
    /// </summary>
    [Obsolete("OKX has deprecated adl. Removed from the current API.")]
    [Map("adl")]
    Adl = 5,
}
