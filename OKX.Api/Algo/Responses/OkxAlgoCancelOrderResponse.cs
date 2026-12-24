namespace OKX.Api.Algo;

/// <summary>
/// OKX Algo Order Cancel Response
/// </summary>
public record OkxAlgoCancelOrderResponse : OkxRestApiErrorBase
{
    /// <summary>
    /// Algo Order ID
    /// </summary>
    [JsonProperty("algoId")]
    public string AlgoOrderId { get; set; } = string.Empty;

    /// <summary>Deprecated client order ID. May be empty or absent.</summary>
    [JsonProperty("clOrdId")]
    public string ClientOrderId { get; set; } = string.Empty;

    /// <summary>Deprecated in cancellation responses only. Do not rely on an echo of the requested client algo ID.</summary>
    [JsonProperty("algoClOrdId")]
    public string ClientAlgoOrderId { get; set; } = string.Empty;

    /// <summary>Deprecated order tag. May be empty or absent.</summary>
    [JsonProperty("tag")]
    public string Tag { get; set; } = string.Empty;
}
