namespace OKX.Api.Affiliate;

/// <summary>Current direct invite relationship, independent of the affiliate incentive model.</summary>
public record OkxAffiliateInviteeRelation
{
    /// <summary>True for a currently valid direct invite. A lookup error is returned separately.</summary>
    [JsonProperty("isInvitedByMe", Required = Required.Always)]
    [JsonConverter(typeof(OkxStrictBooleanConverter))]
    public bool IsInvitedByMe { get; set; }
}
