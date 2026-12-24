namespace OKX.Api.Funding;

/// <summary>Originator data for explicit Travel Rule unlock. Requirements depend on the account entity.</summary>
public sealed class OkxFundingTravelRuleQuestionnaire
{
    /// <summary>1 for self or 2 for a third party.</summary>
    [JsonProperty("personType")]
    public string PersonType { get; set; } = string.Empty;

    /// <summary>exchange or private.</summary>
    [JsonProperty("walletType")]
    public string WalletType { get; set; } = string.Empty;

    /// <summary>Use 0 for an unlisted exchange.</summary>
    [JsonProperty("exchId", NullValueHandling = NullValueHandling.Ignore)]
    public string? ExchangeId { get; set; }

    /// <summary>Exchange Name.</summary>
    [JsonProperty("exchName", NullValueHandling = NullValueHandling.Ignore)]
    public string? ExchangeName { get; set; }

    /// <summary>Originator First Name.</summary>
    [JsonProperty("origFirstName", NullValueHandling = NullValueHandling.Ignore)]
    public string? OriginatorFirstName { get; set; }

    /// <summary>Originator Last Name.</summary>
    [JsonProperty("origLastName", NullValueHandling = NullValueHandling.Ignore)]
    public string? OriginatorLastName { get; set; }

    /// <summary>Originator Company Name.</summary>
    [JsonProperty("origCompanyName", NullValueHandling = NullValueHandling.Ignore)]
    public string? OriginatorCompanyName { get; set; }

    /// <summary>ISO alpha-2 country code.</summary>
    [JsonProperty("origCountry", NullValueHandling = NullValueHandling.Ignore)]
    public string? OriginatorCountry { get; set; }

    /// <summary>Originator Address.</summary>
    [JsonProperty("origGeoAddress", NullValueHandling = NullValueHandling.Ignore)]
    public string? OriginatorAddress { get; set; }

    /// <summary>Birth or incorporation date, YYYY-MM-DD.</summary>
    [JsonProperty("origDob", NullValueHandling = NullValueHandling.Ignore)]
    public string? OriginatorDateOfBirth { get; set; }

    /// <summary>ISO alpha-2 country code.</summary>
    [JsonProperty("origPob", NullValueHandling = NullValueHandling.Ignore)]
    public string? OriginatorPlaceOfBirth { get; set; }

    /// <summary>ISO alpha-2 country code for a natural person.</summary>
    [JsonProperty("origNationality", NullValueHandling = NullValueHandling.Ignore)]
    public string? OriginatorNationality { get; set; }

    /// <summary>Annex III code.</summary>
    [JsonProperty("origCompanyType", NullValueHandling = NullValueHandling.Ignore)]
    public string? OriginatorCompanyType { get; set; }

    /// <summary>Annex I below USD 50,000 or Annex II otherwise.</summary>
    [JsonProperty("brazilClassificationCode", NullValueHandling = NullValueHandling.Ignore)]
    public string? BrazilClassificationCode { get; set; }
}
