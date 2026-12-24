namespace OKX.Api.Account;

/// <summary>Supported currency. APR is available even when auto earn is off.</summary>
public record OkxAccountAutoEarnInfo
{
    /// <summary>Currency.</summary>
    [JsonProperty("ccy")]
    public string Currency { get; set; } = string.Empty;

    /// <summary>Earn Type.</summary>
    [JsonProperty("earnType")]
    public OkxAccountAutoEarnType EarnType { get; set; }

    /// <summary>Decimal fraction.</summary>
    [JsonProperty("earnApr"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? AnnualPercentageRate { get; set; }

    /// <summary>Master and sub-accounts share this quota. Null when unlimited.</summary>
    [JsonProperty("earnQuota"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? Quota { get; set; }
}
