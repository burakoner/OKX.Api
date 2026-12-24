namespace OKX.Api.Trade;

/// <summary>
/// OKX Mass Cancel Request
/// </summary>
public record OkxTradeMassCancelRequest
{
    /// <summary>
    /// Instrument Type
    /// </summary>
    [JsonProperty("instType")]
    public OkxInstrumentType InstrumentType { get; set; }

    /// <summary>
    /// Instrument Family
    /// </summary>
    [JsonProperty("instFamily")]
    public string InstrumentFamily { get; set; } = string.Empty;

    /// <summary>Optional lock interval in milliseconds (0–10000). Zero unlocks immediately.</summary>
    [JsonProperty("lockInterval", NullValueHandling = NullValueHandling.Ignore)]
    [JsonConverter(typeof(IntAsStringNullableConverter))]
    public int? LockInterval { get; set; }

    internal static void Validate(OkxInstrumentType instrumentType, string instrumentFamily, int? lockInterval)
    {
        if (instrumentType != OkxInstrumentType.Option)
            throw new ArgumentException("Mass cancellation is available only for options.", nameof(instrumentType));
        if (string.IsNullOrWhiteSpace(instrumentFamily))
            throw new ArgumentException("Instrument family is required.", nameof(instrumentFamily));
        lockInterval?.ValidateIntBetween(nameof(lockInterval), 0, 10000);
    }
}
