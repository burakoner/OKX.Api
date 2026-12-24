namespace OKX.Api.Block;

/// <summary>
/// OKX Block Trading Cancel Quote Response
/// </summary>
public record OkxBlockCancelQuoteResponse : OkxRestApiErrorBase
{
    /// <summary>
    /// Quote ID
    /// </summary>
    [JsonIgnore]
    public long QuoteId
    {
        get => long.TryParse(QuoteIdText, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0;
        set => QuoteIdText = value.ToOkxString();
    }

    /// <summary>Exact OKX identifier. Prefer this over the numeric projection, which returns zero for missing or non-Int64 IDs.</summary>
    [JsonProperty("quoteId")]
    public string QuoteIdText { get; set; } = string.Empty;

    /// <summary>
    /// Client-supplied Quote ID.
    /// </summary>
    [JsonProperty("clQuoteId")]
    public string ClientQuoteId { get; set; } = string.Empty;
}
