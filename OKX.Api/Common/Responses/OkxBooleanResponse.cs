namespace OKX.Api.Common;

/// <summary>
/// Okx Boolean Response
/// </summary>
public record OkxBooleanResponse
{
    /// <summary>
    /// Result
    /// </summary>
    [JsonProperty("result", Required = Required.Always)]
    [JsonConverter(typeof(OkxStrictBooleanConverter))]
    public bool Result { get; set; }
}
