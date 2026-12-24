namespace OKX.Api.Grid;

/// <summary>
/// OKX Grid Order Response
/// </summary>
public record OkxGridOrderCloseResponse : OkxRestApiErrorBase
{
    /// <summary>
    /// Algo Order Id
    /// </summary>
    [JsonProperty("algoId")]
    public string AlgoOrderId { get; set; } = string.Empty;

    /// <summary>
    /// Algo Client Order Id
    /// </summary>
    [JsonProperty("algoClOrdId")]
    public string AlgoClientOrderId { get; set; } = string.Empty;

    /// <summary>Order tag.</summary>
    [JsonProperty("tag")]
    public string Tag { get; set; } = string.Empty;

    /// <summary>
    /// Close position order ID
    /// If mktClose is true, the parameter will return "".
    /// </summary>
    [JsonProperty("ordId"), JsonConverter(typeof(LongAsStringNullableConverter))]
    public long? OrderId { get; set; }
}
