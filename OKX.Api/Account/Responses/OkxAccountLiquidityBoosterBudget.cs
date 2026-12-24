namespace OKX.Api.Account;

/// <summary>Program-wide monthly budget shared by all enrolled accounts.</summary>
public record OkxAccountLiquidityBoosterBudget
{
    /// <summary>Program Id.</summary>
    [JsonProperty("programId")]
    public string ProgramId { get; set; } = string.Empty;

    /// <summary>Program Name.</summary>
    [JsonProperty("programName")]
    public string ProgramName { get; set; } = string.Empty;

    /// <summary>Calendar month in UTC+8.</summary>
    [JsonProperty("month")]
    public string Month { get; set; } = string.Empty;

    /// <summary>Currency.</summary>
    [JsonProperty("ccy")]
    public string Currency { get; set; } = string.Empty;

    /// <summary>Budget Total.</summary>
    [JsonProperty("budgetTotal"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? BudgetTotal { get; set; }

    /// <summary>Budget Remaining.</summary>
    [JsonProperty("budgetRemaining"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? BudgetRemaining { get; set; }

    /// <summary>Unix milliseconds at last calculation.</summary>
    [JsonProperty("uTime")]
    public long? UpdateTimestamp { get; set; }
}
