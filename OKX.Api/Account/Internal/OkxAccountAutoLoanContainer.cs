namespace OKX.Api.Account;

/// <summary>
/// Okx Auto Loan
/// </summary>
internal record OkxAccountAutoLoanContainer
{
    /// <summary>
    /// Auto Loan
    /// </summary>
    [JsonProperty("autoLoan", Required = Required.Always)]
    [JsonConverter(typeof(OkxStrictBooleanConverter))]
    public bool Payload { get; set; }
}
