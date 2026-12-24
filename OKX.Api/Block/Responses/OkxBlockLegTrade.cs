namespace OKX.Api.Block;

/// <summary>
/// OKX Block Leg Execution
/// </summary>
public record OkxBlockLegTrade
{
    /// <summary>
    /// The price the leg executed
    /// </summary>
    [JsonProperty("px")]
    public decimal Price { get; set; }

    /// <summary>
    /// Size of the leg in contracts or spot.
    /// </summary>
    [JsonProperty("sz")]
    public decimal Size { get; set; }

    /// <summary>
    /// Instrument ID, e.g. BTC-USDT-SWAP
    /// </summary>
    [JsonProperty("instId")]
    public string InstrumentId { get; set; } = string.Empty;
    
    /// <summary>
    /// The direction of the leg from the Takers perspective. Valid value can be buy or sell.
    /// </summary>
    [JsonProperty("side")]
    public OkxTradeOrderSide Side { get; set; }
    
    /// <summary>
    /// Fee for the individual leg.
    /// Negative fee represents the user transaction fee charged by the platform. Positive fee represents rebate.
    /// </summary>
    [JsonProperty("fee")]
    public decimal Fee { get; set; }
    
    /// <summary>
    /// Fee currency. To be read in conjunction with fee
    /// </summary>
    [JsonProperty("feeCcy")]
    public string FeeCurrency { get; set; } = string.Empty;

    /// <summary>
    /// Last traded ID.
    /// </summary>
    [JsonIgnore]
    public long TradeId
    {
        get => long.TryParse(TradeIdText, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0;
        set => TradeIdText = value.ToOkxString();
    }

    /// <summary>Exact OKX identifier. Prefer this over the numeric projection, which returns zero for missing or non-Int64 IDs.</summary>
    [JsonProperty("tradeId")]
    public string TradeIdText { get; set; } = string.Empty;

    /// <summary>
    /// The quote currency used for trading. Only applicable to SPOT.
    /// The default value is the quote currency of the instId, for example: for BTC-USD, the default is USD.
    /// </summary>
    [JsonProperty("tradeQuoteCcy")]
    public string TradeQuoteCurrency { get; set; } = string.Empty;
}
