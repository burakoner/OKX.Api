namespace OKX.Api.Account;

/// <summary>GLP-C eligibility page.</summary>
public record OkxGlpCInstrumentPage
{
    /// <summary>Page.</summary>
    [JsonProperty("page")]
    public int Page { get; set; }

    /// <summary>Page Size.</summary>
    [JsonProperty("pageSize")]
    public int PageSize { get; set; }

    /// <summary>Total.</summary>
    [JsonProperty("total")]
    public int Total { get; set; }

    /// <summary>Start Index.</summary>
    [JsonProperty("startIndex")]
    public int StartIndex { get; set; }

    /// <summary>Has Next Page.</summary>
    [JsonProperty("hasNextPage", Required = Required.Always)]
    [JsonConverter(typeof(OkxStrictBooleanConverter))]
    public bool HasNextPage { get; set; }

    /// <summary>Rows.</summary>
    [JsonProperty("rows")]
    public List<OkxGlpCEligibleInstrument> Rows { get; set; } = [];
}

/// <summary>Currently tradable instrument with GLP-C registration and qualification metrics.</summary>
public record OkxGlpCEligibleInstrument
{
    /// <summary>Instrument Type.</summary>
    [JsonProperty("instType")]
    public string InstrumentType { get; set; } = string.Empty;

    /// <summary>Instrument Id.</summary>
    [JsonProperty("instId")]
    public string InstrumentId { get; set; } = string.Empty;

    /// <summary>Instrument Group.</summary>
    [JsonProperty("instGroup")]
    public string InstrumentGroup { get; set; } = string.Empty;

    /// <summary>Registered Client Count.</summary>
    [JsonProperty("registeredClientCount")]
    public int RegisteredClientCount { get; set; }

    /// <summary>Daily Average Platform Volume7d.</summary>
    [JsonProperty("dailyAvgPlatTv7d"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? DailyAveragePlatformVolume7d { get; set; }

    /// <summary>Third Level Spread Basis Points.</summary>
    [JsonProperty("b3PriceLevel"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? ThirdLevelSpreadBasisPoints { get; set; }

    /// <summary>Top Three Quote Size Usd.</summary>
    [JsonProperty("b3PriceQuoteSize"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? TopThreeQuoteSizeUsd { get; set; }

    /// <summary>Required Market Share.</summary>
    [JsonProperty("requiredMarketShare"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? RequiredMarketShare { get; set; }

    /// <summary>Required Uptime.</summary>
    [JsonProperty("requiredUptime"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? RequiredUptime { get; set; }
}

/// <summary>Instrument identity for GLP-C enrollment. Use SPOT or PERP.</summary>
public record OkxGlpCInstrument
{
    /// <summary>Instrument Type.</summary>
    [JsonProperty("instType")]
    public string InstrumentType { get; set; } = string.Empty;

    /// <summary>Instrument Id.</summary>
    [JsonProperty("instId")]
    public string InstrumentId { get; set; } = string.Empty;
}

/// <summary>Both lists must be checked even on a successful response.</summary>
public record OkxGlpCEnrollment
{
    /// <summary>Enrolled Instruments.</summary>
    [JsonProperty("enrolledInsts", Required = Required.Always)]
    public List<OkxGlpCInstrument> EnrolledInstruments { get; set; } = [];

    /// <summary>Failed Instruments.</summary>
    [JsonProperty("failedInsts", Required = Required.Always)]
    public List<OkxGlpCInstrument> FailedInstruments { get; set; } = [];
}

/// <summary>Counts reported by OKX. Available count is independent of the other two counts.</summary>
public record OkxGlpCEnrollmentStatistics
{
    /// <summary>Total Instrument Count.</summary>
    [JsonProperty("totalInstCount")]
    public int TotalInstrumentCount { get; set; }

    /// <summary>Registered Instrument Count.</summary>
    [JsonProperty("registeredInstCount")]
    public int RegisteredInstrumentCount { get; set; }

    /// <summary>Available Instrument Count.</summary>
    [JsonProperty("availableInstCount")]
    public int AvailableInstrumentCount { get; set; }
}

/// <summary>One assessed minute. Missing minutes are omitted by OKX.</summary>
public record OkxGlpCMinuteAssessment
{
    /// <summary>Instrument Id Code.</summary>
    [JsonProperty("instIdCode")]
    public string InstrumentIdCode { get; set; } = string.Empty;

    /// <summary>Instrument Type.</summary>
    [JsonProperty("instType")]
    public string InstrumentType { get; set; } = string.Empty;

    /// <summary>Instrument Id.</summary>
    [JsonProperty("instId")]
    public string InstrumentId { get; set; } = string.Empty;

    /// <summary>Minute Timestamp.</summary>
    [JsonProperty("minuteTs")]
    public long? MinuteTimestamp { get; set; }

    /// <summary>Minute Status.</summary>
    [JsonProperty("minuteStatus")]
    public string MinuteStatus { get; set; } = string.Empty;

    /// <summary>Reason Code.</summary>
    [JsonProperty("reasonCode")]
    public string ReasonCode { get; set; } = string.Empty;

    /// <summary>Bilateral Weighted Share.</summary>
    [JsonProperty("bilateralWeightedShare"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? BilateralWeightedShare { get; set; }

    /// <summary>Threshold.</summary>
    [JsonProperty("threshold"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? Threshold { get; set; }

    /// <summary>Participant Bid Original Quote Size Usd.</summary>
    [JsonProperty("participantBidOriginalQuoteSizeUsd"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? ParticipantBidOriginalQuoteSizeUsd { get; set; }

    /// <summary>Participant Ask Original Quote Size Usd.</summary>
    [JsonProperty("participantAskOriginalQuoteSizeUsd"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? ParticipantAskOriginalQuoteSizeUsd { get; set; }

    /// <summary>Participant Bid Weighted Quote Size Usd.</summary>
    [JsonProperty("participantBidWeightedQuoteSizeUsd"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? ParticipantBidWeightedQuoteSizeUsd { get; set; }

    /// <summary>Participant Ask Weighted Quote Size Usd.</summary>
    [JsonProperty("participantAskWeightedQuoteSizeUsd"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? ParticipantAskWeightedQuoteSizeUsd { get; set; }

    /// <summary>Levels.</summary>
    [JsonProperty("levels")]
    public List<OkxGlpCQuoteLevel> Levels { get; set; } = [];
}

/// <summary>Per-level quote weights and sizes in USD.</summary>
public record OkxGlpCQuoteLevel
{
    /// <summary>Level.</summary>
    [JsonProperty("level")]
    public int? Level { get; set; }

    /// <summary>Multiplier.</summary>
    [JsonProperty("multiplier"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? Multiplier { get; set; }

    /// <summary>Bid Quote Size Usd.</summary>
    [JsonProperty("bidQuoteSizeUsd"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? BidQuoteSizeUsd { get; set; }

    /// <summary>Ask Quote Size Usd.</summary>
    [JsonProperty("askQuoteSizeUsd"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? AskQuoteSizeUsd { get; set; }

    /// <summary>Bid Multiplied Size Usd.</summary>
    [JsonProperty("bidMultipliedSizeUsd"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? BidMultipliedSizeUsd { get; set; }

    /// <summary>Ask Multiplied Size Usd.</summary>
    [JsonProperty("askMultipliedSizeUsd"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? AskMultipliedSizeUsd { get; set; }
}

/// <summary>One completed hour, potentially still awaiting finalization.</summary>
public record OkxGlpCHourlyInstrumentAssessment
{
    /// <summary>Instrument Id Code.</summary>
    [JsonProperty("instIdCode")]
    public string InstrumentIdCode { get; set; } = string.Empty;

    /// <summary>Instrument Type.</summary>
    [JsonProperty("instType")]
    public string InstrumentType { get; set; } = string.Empty;

    /// <summary>Instrument Id.</summary>
    [JsonProperty("instId")]
    public string InstrumentId { get; set; } = string.Empty;

    /// <summary>Assessment Hour Timestamp.</summary>
    [JsonProperty("assessmentHour")]
    public long? AssessmentHourTimestamp { get; set; }

    /// <summary>Instrument Group.</summary>
    [JsonProperty("instGroup")]
    public string InstrumentGroup { get; set; } = string.Empty;

    /// <summary>Threshold.</summary>
    [JsonProperty("threshold"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? Threshold { get; set; }

    /// <summary>Required Hourly Uptime.</summary>
    [JsonProperty("requiredHourlyUptime"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? RequiredHourlyUptime { get; set; }

    /// <summary>Qualified Minutes.</summary>
    [JsonProperty("qualifiedMinutes")]
    public int? QualifiedMinutes { get; set; }

    /// <summary>Not Qualified Minutes.</summary>
    [JsonProperty("notQualifiedMinutes")]
    public int? NotQualifiedMinutes { get; set; }

    /// <summary>Hourly Uptime.</summary>
    [JsonProperty("hourlyUptime"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? HourlyUptime { get; set; }

    /// <summary>Hour Status.</summary>
    [JsonProperty("hourStatus")]
    public string HourStatus { get; set; } = string.Empty;

    /// <summary>Intended Effective Hour Timestamp.</summary>
    [JsonProperty("intendedEffectiveHour")]
    public long? IntendedEffectiveHourTimestamp { get; set; }

    /// <summary>Finalized Timestamp.</summary>
    [JsonProperty("finalizedAt")]
    public long? FinalizedTimestamp { get; set; }

    /// <summary>Minute Status Details.</summary>
    [JsonProperty("minuteStatusDetail")]
    public List<OkxGlpCMinuteStatus> MinuteStatusDetails { get; set; } = [];
}

/// <summary>Minute qualification result.</summary>
public record OkxGlpCMinuteStatus
{
    /// <summary>Minute Timestamp.</summary>
    [JsonProperty("minuteTs")]
    public long? MinuteTimestamp { get; set; }

    /// <summary>Minute Status.</summary>
    [JsonProperty("minuteStatus")]
    public string MinuteStatus { get; set; } = string.Empty;

    /// <summary>Reason Code.</summary>
    [JsonProperty("reasonCode")]
    public string ReasonCode { get; set; } = string.Empty;
}

/// <summary>Calculated tier including provisional results. Actual fees can differ.</summary>
public record OkxGlpCHourlySummary
{
    /// <summary>Assessment Hour Timestamp.</summary>
    [JsonProperty("assessmentHour")]
    public long? AssessmentHourTimestamp { get; set; }

    /// <summary>SPOT or SWAP. Perpetual requests use PERP.</summary>
    [JsonProperty("instType")]
    public string InstrumentType { get; set; } = string.Empty;

    /// <summary>State.</summary>
    [JsonProperty("state")]
    public string State { get; set; } = string.Empty;

    /// <summary>Registered Instrument Count.</summary>
    [JsonProperty("registeredInstCount")]
    public int? RegisteredInstrumentCount { get; set; }

    /// <summary>Qualified Instrument Count.</summary>
    [JsonProperty("qualifiedInstCount")]
    public int? QualifiedInstrumentCount { get; set; }

    /// <summary>Qualified Instrument Ratio.</summary>
    [JsonProperty("qualifiedInstRatio"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? QualifiedInstrumentRatio { get; set; }

    /// <summary>Tier.</summary>
    [JsonProperty("tier")]
    public string Tier { get; set; } = string.Empty;

    /// <summary>Intended Effective Hour Timestamp.</summary>
    [JsonProperty("intendedEffectiveHour")]
    public long? IntendedEffectiveHourTimestamp { get; set; }
}
