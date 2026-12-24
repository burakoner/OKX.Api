namespace OKX.Api.Block;

/// <summary>
/// OKX Block Trading Cancel RFQ Response
/// </summary>
public record OkxBlockCancelRfqResponse : OkxRestApiErrorBase
{
    /// <summary>
    /// RFQ ID
    /// </summary>
    [JsonIgnore]
    public long RfqId
    {
        get => long.TryParse(RfqIdText, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0;
        set => RfqIdText = value.ToOkxString();
    }

    /// <summary>Exact OKX identifier. Prefer this over the numeric projection, which returns zero for missing or non-Int64 IDs.</summary>
    [JsonProperty("rfqId")]
    public string RfqIdText { get; set; } = string.Empty;

    /// <summary>
    /// Client-supplied RFQ ID.
    /// </summary>
    [JsonProperty("clRfqId")]
    public string ClientRfqId { get; set; } = string.Empty;
}
