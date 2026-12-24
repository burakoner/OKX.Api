namespace OKX.Api.Grid;

/// <summary>
/// OKX Grid Amend Order Request
/// </summary>
public record OkxGridOrderAmendRequest
{
    /// <summary>
    /// Algo order ID
    /// </summary>
    [JsonProperty("algoId")]
    public long AlgoOrderId { get; set; }

    /// <summary>
    /// Instrument ID
    /// </summary>
    [JsonProperty("instId")]
    public string InstrumentId { get; set; } = string.Empty;

    /// <summary>
    /// Take profit trigger price
    /// </summary>
    [JsonProperty("tpTriggerPx", NullValueHandling = NullValueHandling.Ignore)]
    public decimal? TakeProfitTriggerPrice { get; set; }

    /// <summary>
    /// Stop loss trigger price
    /// </summary>
    [JsonProperty("slTriggerPx", NullValueHandling = NullValueHandling.Ignore)]
    public decimal? StopLossTriggerPrice { get; set; }

    /// <summary>
    /// Take profit ratio, 0.1 represents 10%
    /// </summary>
    [JsonProperty("tpRatio", NullValueHandling = NullValueHandling.Ignore)]
    public decimal? TakeProfitRatio { get; set; }

    /// <summary>
    /// Stop loss ratio, 0.1 represents 10%
    /// </summary>
    [JsonProperty("slRatio", NullValueHandling = NullValueHandling.Ignore)]
    public decimal? StopLossRatio { get; set; }

    /// <summary>Spot grid top-up amount.</summary>
    [JsonProperty("topUpAmt", NullValueHandling = NullValueHandling.Ignore)]
    public decimal? TopUpAmount { get; set; }

    /// <summary>Send an empty string to cancel TakeProfitTriggerPrice. Omission leaves the setting unchanged.</summary>
    [JsonIgnore]
    public bool ClearTakeProfitTriggerPrice { get; set; }

    /// <summary>Send an empty string to cancel StopLossTriggerPrice. Omission leaves the setting unchanged.</summary>
    [JsonIgnore]
    public bool ClearStopLossTriggerPrice { get; set; }

    /// <summary>Send an empty string to cancel TakeProfitRatio. Omission leaves the setting unchanged.</summary>
    [JsonIgnore]
    public bool ClearTakeProfitRatio { get; set; }

    /// <summary>Send an empty string to cancel StopLossRatio. Omission leaves the setting unchanged.</summary>
    [JsonIgnore]
    public bool ClearStopLossRatio { get; set; }
    
    /// <summary>
    /// Trigger parameters
    /// </summary>
    [JsonProperty("triggerParams", NullValueHandling = NullValueHandling.Ignore)]
    public List<OkxGridOrderAmendRequestTriggerParameters> TriggerParameters { get; set; } = [];
}

/// <summary>
/// OKX Grid Amend Trigger Parameters
/// </summary>
public record OkxGridOrderAmendRequestTriggerParameters
{
    /// <summary>
    /// Trigger action
    /// </summary>
    [JsonProperty("triggerAction")]
    public OkxGridAlgoTriggerAction TriggerAction { get; set; }

    /// <summary>
    /// Trigger strategy
    /// </summary>
    [JsonProperty("triggerStrategy")]
    public OkxGridTriggerStrategy TriggerStrategy { get; set; }

    /// <summary>
    /// Trigger price
    /// </summary>
    [JsonProperty("triggerPx", NullValueHandling = NullValueHandling.Ignore)]
    public string TriggerPrice { get; set; } = string.Empty;

    /// <summary>Only price triggers carry a trigger price.</summary>
    public bool ShouldSerializeTriggerPrice() => !string.IsNullOrEmpty(TriggerPrice);

    /// <summary>
    /// Spot algo stop type
    /// </summary>
    [JsonIgnore]
    public OkxGridSpotAlgoStopType? SpotAlgoStopType { get; set; }

    /// <summary>
    /// Contract algo stop type
    /// </summary>
    [JsonIgnore]
    public OkxGridContractAlgoStopType? ContractAlgoStopType { get; set; }

    /// <summary>
    /// Algo stop type
    /// </summary>
    [JsonProperty("stopType", NullValueHandling = NullValueHandling.Ignore)]
    public string AlgoStopType
    {
        get
        {
            if (SpotAlgoStopType is not null) return MapConverter.GetString(SpotAlgoStopType)!;
            if (ContractAlgoStopType is not null) return MapConverter.GetString(ContractAlgoStopType)!;
            return string.Empty;
        }
    }

    /// <summary>Omit an unspecified stop mode.</summary>
    public bool ShouldSerializeAlgoStopType() => SpotAlgoStopType.HasValue || ContractAlgoStopType.HasValue;

}
