namespace OKX.Api.SignalBot;

/// <summary>
/// Signal order type
/// </summary>
public enum OkxSignalBotOrderType : byte
{
    /// <summary>
    /// Limit Order
    /// </summary>
    [Map("1", "limit")]
    LimitOrder = 1,

    /// <summary>
    /// Market Order
    /// </summary>
    [Map("2", "market")]
    MarketOrder = 2,

    /// <summary>Immediate or cancel. Returned on sub-orders only.</summary>
    [Map("ioc")]
    ImmediateOrCancel = 3,

    /// <summary>
    /// TradingView Signal
    /// </summary>
    [Map("9")]
    TradingView = 9,
}
