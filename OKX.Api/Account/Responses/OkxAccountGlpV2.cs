namespace OKX.Api.Account;

/// <summary>Active GLP-A and GLP-B enrollments for the master account.</summary>
public record OkxAccountGlpOverview
{
    /// <summary>Programs.</summary>
    [JsonProperty("programs")]
    public List<OkxAccountGlpEnrollment> Programs { get; set; } = [];
}

/// <summary>Current enrollment and estimated next assessment outcome.</summary>
public record OkxAccountGlpEnrollment
{
    /// <summary>Business Id.</summary>
    [JsonProperty("bizId")]
    public string BusinessId { get; set; } = string.Empty;

    /// <summary>Program.</summary>
    [JsonProperty("program")]
    public string Program { get; set; } = string.Empty;

    /// <summary>Side.</summary>
    [JsonProperty("side")]
    public string Side { get; set; } = string.Empty;

    /// <summary>Instrument.</summary>
    [JsonProperty("instrument")]
    public string Instrument { get; set; } = string.Empty;

    /// <summary>Current Tier.</summary>
    [JsonProperty("currentTier")]
    public string CurrentTier { get; set; } = string.Empty;

    /// <summary>Estimated Next Tier.</summary>
    [JsonProperty("estNextTier")]
    public string EstimatedNextTier { get; set; } = string.Empty;

    /// <summary>Estimated Next Status.</summary>
    [JsonProperty("estNextStatus")]
    public string EstimatedNextStatus { get; set; } = string.Empty;

    /// <summary>Earliest possible downgrade, in Unix milliseconds.</summary>
    [JsonProperty("gracePeriodEndTime")]
    public long? GracePeriodEndTimestamp { get; set; }

    /// <summary>Requirements.</summary>
    [JsonProperty("requirement")]
    public List<OkxAccountGlpRequirement> Requirements { get; set; } = [];

    /// <summary>Performance.</summary>
    [JsonProperty("performance")]
    public List<OkxAccountGlpOverviewPerformance> Performance { get; set; } = [];
}

/// <summary>Share threshold as a decimal fraction.</summary>
public record OkxAccountGlpRequirement
{
    /// <summary>Tier.</summary>
    [JsonProperty("tier")]
    public string Tier { get; set; } = string.Empty;

    /// <summary>Share.</summary>
    [JsonProperty("share"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? Share { get; set; }
}

/// <summary>Week-to-date performance by trading date.</summary>
public record OkxAccountGlpOverviewPerformance
{
    /// <summary>Date Timestamp.</summary>
    [JsonProperty("date")]
    public long? DateTimestamp { get; set; }

    /// <summary>Assessment Period.</summary>
    [JsonProperty("assessPeriod")]
    public string AssessmentPeriod { get; set; } = string.Empty;

    /// <summary>Share.</summary>
    [JsonProperty("share"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? Share { get; set; }

    /// <summary>Volume.</summary>
    [JsonProperty("vol"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? Volume { get; set; }
}

/// <summary>Current GLP assessment week.</summary>
public record OkxAccountGlpAssessmentDetails
{
    /// <summary>Assessment Start Timestamp.</summary>
    [JsonProperty("assessStartTime")]
    public long? AssessmentStartTimestamp { get; set; }

    /// <summary>Assessment End Timestamp.</summary>
    [JsonProperty("assessEndTime")]
    public long? AssessmentEndTimestamp { get; set; }

    /// <summary>Performance.</summary>
    [JsonProperty("performance")]
    public List<OkxAccountGlpDailyAssessment> Performance { get; set; } = [];
}

/// <summary>Daily and week-to-date volumes and fractional shares. Missing metrics remain null.</summary>
public record OkxAccountGlpDailyAssessment
{
    /// <summary>Date Timestamp.</summary>
    [JsonProperty("date")]
    public long? DateTimestamp { get; set; }

    /// <summary>Original Volume.</summary>
    [JsonProperty("origVol"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? OriginalVolume { get; set; }

    /// <summary>Original Share.</summary>
    [JsonProperty("origShare"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? OriginalShare { get; set; }

    /// <summary>Adjusted Volume.</summary>
    [JsonProperty("adjVol"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? AdjustedVolume { get; set; }

    /// <summary>Adjusted Share.</summary>
    [JsonProperty("adjShare"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? AdjustedShare { get; set; }

    /// <summary>Cumulative Original Volume.</summary>
    [JsonProperty("accOrigVol"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? CumulativeOriginalVolume { get; set; }

    /// <summary>Cumulative Original Share.</summary>
    [JsonProperty("accOrigShare"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? CumulativeOriginalShare { get; set; }

    /// <summary>Cumulative Adjusted Volume.</summary>
    [JsonProperty("accAdjVol"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? CumulativeAdjustedVolume { get; set; }

    /// <summary>Cumulative Adjusted Share.</summary>
    [JsonProperty("accAdjShare"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? CumulativeAdjustedShare { get; set; }
}

/// <summary>Weekly GLP results for one business ID.</summary>
public record OkxAccountGlpPerformanceHistory
{
    /// <summary>Performance.</summary>
    [JsonProperty("performance")]
    public List<OkxAccountGlpWeeklyAssessment> Performance { get; set; } = [];
}

/// <summary>Weekly GLP tier outcome and cumulative metrics.</summary>
public record OkxAccountGlpWeeklyAssessment
{
    /// <summary>Assessment Start Timestamp.</summary>
    [JsonProperty("assessStartTime")]
    public long? AssessmentStartTimestamp { get; set; }

    /// <summary>Assessment End Timestamp.</summary>
    [JsonProperty("assessEndTime")]
    public long? AssessmentEndTimestamp { get; set; }

    /// <summary>Tier.</summary>
    [JsonProperty("tier")]
    public string Tier { get; set; } = string.Empty;

    /// <summary>Next Tier.</summary>
    [JsonProperty("nextTier")]
    public string NextTier { get; set; } = string.Empty;

    /// <summary>Cumulative Original Volume.</summary>
    [JsonProperty("accOrigVol"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? CumulativeOriginalVolume { get; set; }

    /// <summary>Cumulative Original Share.</summary>
    [JsonProperty("accOrigShare"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? CumulativeOriginalShare { get; set; }

    /// <summary>Cumulative Adjusted Volume.</summary>
    [JsonProperty("accAdjVol"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? CumulativeAdjustedVolume { get; set; }

    /// <summary>Cumulative Adjusted Share.</summary>
    [JsonProperty("accAdjShare"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? CumulativeAdjustedShare { get; set; }

    /// <summary>Assessment Result.</summary>
    [JsonProperty("assessResult")]
    public string AssessmentResult { get; set; } = string.Empty;
}
