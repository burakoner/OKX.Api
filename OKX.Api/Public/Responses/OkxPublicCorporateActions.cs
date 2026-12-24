namespace OKX.Api.Public;

/// <summary>One page of corporate actions. Check DataStatus before using potentially stale results.</summary>
public record OkxPublicCorporateActions
{
    /// <summary>SUCCESS or PARTIAL_DATA.</summary>
    [JsonProperty("dataStatus")]
    public string DataStatus { get; set; } = string.Empty;

    /// <summary>UTC reference time.</summary>
    [JsonProperty("dataAsOf")]
    public DateTimeOffset? DataAsOf { get; set; }

    /// <summary>Exclusive pagination cursor, null on the last page.</summary>
    [JsonProperty("nextAfter")]
    public string? NextAfter { get; set; }

    /// <summary>Events.</summary>
    [JsonProperty("events")]
    public List<OkxPublicCorporateAction> Events { get; set; } = [];
}

/// <summary>An underlying stock event and the instruments affected by it.</summary>
public record OkxPublicCorporateAction
{
    /// <summary>Event Id.</summary>
    [JsonProperty("caEventId")]
    public string EventId { get; set; } = string.Empty;

    /// <summary>Event Version.</summary>
    [JsonProperty("eventVersion")]
    public int EventVersion { get; set; }

    /// <summary>Underlying.</summary>
    [JsonProperty("underlying")]
    public string Underlying { get; set; } = string.Empty;

    /// <summary>Bloomberg Global Id.</summary>
    [JsonProperty("bbGlobalId")]
    public string BloombergGlobalId { get; set; } = string.Empty;

    /// <summary>Exchange.</summary>
    [JsonProperty("exchange")]
    public string Exchange { get; set; } = string.Empty;

    /// <summary>Action Type.</summary>
    [JsonProperty("actionType")]
    public string ActionType { get; set; } = string.Empty;

    /// <summary>Action Class.</summary>
    [JsonProperty("caClass")]
    public string ActionClass { get; set; } = string.Empty;

    /// <summary>Dividend Size.</summary>
    [JsonProperty("dividendSize")]
    public string DividendSize { get; set; } = string.Empty;

    /// <summary>Currency and amount per share as returned by OKX.</summary>
    [JsonProperty("cashDividend")]
    public string? CashDividend { get; set; }

    /// <summary>Ratio From.</summary>
    [JsonProperty("ratioFrom")]
    public string RatioFrom { get; set; } = string.Empty;

    /// <summary>Ratio To.</summary>
    [JsonProperty("ratioTo")]
    public string RatioTo { get; set; } = string.Empty;

    /// <summary>Status.</summary>
    [JsonProperty("status")]
    public string Status { get; set; } = string.Empty;

    /// <summary>Planned Cutover At.</summary>
    [JsonProperty("plannedCutoverAt")]
    public DateTimeOffset? PlannedCutoverAt { get; set; }

    /// <summary>Instruments.</summary>
    [JsonProperty("instruments")]
    public List<OkxPublicCorporateActionInstrument> Instruments { get; set; } = [];
}

/// <summary>Affected instrument and trading state.</summary>
public record OkxPublicCorporateActionInstrument
{
    /// <summary>Instrument Id.</summary>
    [JsonProperty("instId")]
    public string InstrumentId { get; set; } = string.Empty;

    /// <summary>State.</summary>
    [JsonProperty("state")]
    public string State { get; set; } = string.Empty;
}
