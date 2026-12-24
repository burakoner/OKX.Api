namespace OKX.Api.Account;

/// <summary>
/// Okx Auto Repay
/// </summary>
internal record OkxAccountAutoRepayContainer
{
    /// <summary>
    /// Auto Repay
    /// </summary>
    [JsonProperty("autoRepay", Required = Required.Always)]
    [JsonConverter(typeof(OkxStrictBooleanConverter))]
    public bool Payload { get; set; }
}
