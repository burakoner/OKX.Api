namespace OKX.Api.Public;

/// <summary>
/// Security fund detail type
/// </summary>
public enum OkxPublicInsuranceFundDetailType : byte
{
    /// <summary>
    /// Undocumented real-time security fund snapshot row still observed in production responses after its documented removal
    /// </summary>
    [Map("regular_update")]
    RegularUpdate = 1,

    /// <summary>
    /// Liquidation balance deposit
    /// </summary>
    [Map("liquidation_balance_deposit")]
    LiquidationBalanceDeposit = 2,

    /// <summary>
    /// Bankruptcy loss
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
    /// ADL historical row. Removed by OKX. Historical values only.
    /// </summary>
    [Obsolete("OKX has deprecated adl. Removed from the current API.")]
    [Map("adl")]
    Adl = 5,
}
