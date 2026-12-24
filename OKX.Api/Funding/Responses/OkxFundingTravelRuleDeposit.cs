namespace OKX.Api.Funding;

/// <summary>Deposit locked under the Travel Rule.</summary>
public record OkxFundingTravelRuleDeposit
{
    /// <summary>Deposit Id.</summary>
    [JsonProperty("depId")]
    public string DepositId { get; set; } = string.Empty;

    /// <summary>Transaction Id.</summary>
    [JsonProperty("txId")]
    public string TransactionId { get; set; } = string.Empty;

    /// <summary>Address.</summary>
    [JsonProperty("addr")]
    public string Address { get; set; } = string.Empty;

    /// <summary>Currency.</summary>
    [JsonProperty("ccy")]
    public string Currency { get; set; } = string.Empty;

    /// <summary>Chain.</summary>
    [JsonProperty("chain")]
    public string Chain { get; set; } = string.Empty;

    /// <summary>Amount.</summary>
    [JsonProperty("amt"), JsonConverter(typeof(DecimalAsStringNullableConverter))]
    public decimal? Amount { get; set; }

    /// <summary>Timestamp.</summary>
    [JsonProperty("ts")]
    public long? Timestamp { get; set; }
}

/// <summary>Unlock confirmation returned by OKX.</summary>
public record OkxFundingTravelRuleUnlockResult
{
    /// <summary>True for accepted and previously unlocked deposits.</summary>
    [JsonProperty("result", Required = Required.Always)]
    [JsonConverter(typeof(OkxStrictBooleanConverter))]
    public bool Result { get; set; }
}
