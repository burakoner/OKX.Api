namespace OKX.Api.Account;

/// <summary>
/// OkxMaximumAvailableAmount
/// </summary>
public record OkxAccountMaximumAvailableAmount
{
    /// <summary>
    /// Instrument ID
    /// </summary>
    [JsonProperty("instId")]
    public string InstrumentId { get; set; } = string.Empty;

    /// <summary>
    /// Amount available to buy. FUTURES/SWAP long/short mode uses long-side capacity.
    /// </summary>
    [JsonProperty("availBuy")]
    public decimal AvailableBuy { get; set; }

    /// <summary>
    /// Amount available to sell. FUTURES/SWAP long/short mode uses short-side capacity.
    /// </summary>
    [JsonProperty("availSell")]
    public decimal AvailableSell { get; set; }
}
