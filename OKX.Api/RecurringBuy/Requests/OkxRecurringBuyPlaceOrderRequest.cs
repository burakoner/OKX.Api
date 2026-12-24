namespace OKX.Api.RecurringBuy;

/// <summary>Recurring buy placement, including optional funding sources and trigger type.</summary>
public record OkxRecurringBuyPlaceOrderRequest
{
    /// <summary>Bot name, up to 40 characters.</summary>
    public string StrategyName { get; set; } = string.Empty;
    /// <summary>Currency allocations and optional price limits.</summary>
    public IEnumerable<OkxRecurringBuyItem> RecurringList { get; set; } = [];
    /// <summary>Investment frequency.</summary>
    public OkxRecurringBuyPeriod Period { get; set; }
    /// <summary>Day of month (1–28) or week (1–7).</summary>
    public int? RecurringDay { get; set; }
    /// <summary>Hourly interval: 1, 4, 8 or 12.</summary>
    public int? RecurringHour { get; set; }
    /// <summary>Hour of day, 0–23. For hourly orders, the first investment hour.</summary>
    public int RecurringTime { get; set; }
    /// <summary>UTC offset as an integer string, -12 through 14.</summary>
    public string TimeZone { get; set; } = string.Empty;
    /// <summary>Quantity invested per cycle.</summary>
    public decimal Amount { get; set; }
    /// <summary>USDT or USDC.</summary>
    public string InvestmentCurrency { get; set; } = string.Empty;
    /// <summary>Cash or cross.</summary>
    public OkxTradeMode TradeMode { get; set; }
    /// <summary>Optional client ID, up to 32 case-sensitive letters and digits.</summary>
    public string? ClientOrderId { get; set; }
    /// <summary>Optional quote currency for trading.</summary>
    public string? TradeQuoteCurrency { get; set; }
    /// <summary>Funding sources: 1 = trading, 2 = funding, 3 = Simple Earn. Omit for OKX's trading account default.</summary>
    public IEnumerable<string>? SourceCodes { get; set; }
    /// <summary>Omit for custom time. Immediate can trigger an investment on placement.</summary>
    public OkxRecurringBuyTimeType? RecurringTimeType { get; set; }
}
