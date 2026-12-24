namespace OKX.Api.RecurringBuy;

/// <summary>
/// Recurring Buy Item
/// </summary>
public record OkxRecurringBuyItem
{
    /// <summary>
    /// Recurring currency, e.g. BTC
    /// </summary>
    [JsonProperty("ccy")]
    public string Currency { get; set; } = string.Empty;

    /// <summary>
    /// Proportion of recurring currency assets, e.g. "0.2" representing 20%
    /// </summary>
    [JsonProperty("ratio")]
    public string Ratio { get; set; } = string.Empty;

    /// <summary>Minimum price. Omit with null; an empty string means no limit.</summary>
    [JsonProperty("minPx", NullValueHandling = NullValueHandling.Ignore)]
    public string? MinimumPrice { get; set; }

    /// <summary>Maximum price. Omit with null; an empty string means no limit.</summary>
    [JsonProperty("maxPx", NullValueHandling = NullValueHandling.Ignore)]
    public string? MaximumPrice { get; set; }
}
