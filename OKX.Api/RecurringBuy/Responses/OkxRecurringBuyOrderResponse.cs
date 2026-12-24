namespace OKX.Api.RecurringBuy;

/// <summary>
/// Recurring Buy Order Response
/// </summary>
public record OkxRecurringBuyOrderResponse : OkxRestApiErrorBase
{
    /// <summary>
    /// Algo ID. Zero if OKX omitted the identifier on a rejection.
    /// </summary>
    [JsonIgnore]
    public long OrderId { get; set; }

    // Keep the existing public long while allowing empty or null IDs on rejected rows.
    [JsonProperty("algoId"), JsonConverter(typeof(LongAsStringNullableConverter))]
    private long? WireOrderId
    {
        get => OrderId == 0 ? null : OrderId;
        set => OrderId = value ?? 0;
    }

    /// <summary>
    /// Client-supplied Algo ID
    /// </summary>
    [JsonProperty("algoClOrdId")]
    public string ClientOrderId { get; set; } = string.Empty;

    /// <summary>Order tag returned on placement; deprecated on stop replies.</summary>
    [JsonProperty("tag")]
    public string? Tag { get; set; }
}
