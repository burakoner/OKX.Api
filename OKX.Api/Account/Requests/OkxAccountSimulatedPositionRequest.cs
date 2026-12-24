namespace OKX.Api.Account;

/// <summary>
/// Okx Simulated Position Request
/// </summary>
public record OkxAccountSimulatedPositionRequest
{
    /// <summary>
    /// Instrument ID
    /// </summary>
    [JsonProperty("instId")]
    public string InstrumentId { get; set; } = string.Empty;

    /// <summary>
    /// Quantity of positions
    /// </summary>
    [JsonProperty("pos")]
    [JsonConverter(typeof(DecimalAsStringConverter))]
    public decimal Quantity { get; set; }

    /// <summary>
    /// Average open price
    /// </summary>
    [JsonProperty("avgPx")]
    [JsonConverter(typeof(DecimalAsStringConverter))]
    public decimal AveragePrice { get; set; }

    /// <summary>
    /// leverage
    /// </summary>
    [JsonProperty("lever", NullValueHandling = NullValueHandling.Ignore)]
    [JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? Leverage { get; set; }
}
