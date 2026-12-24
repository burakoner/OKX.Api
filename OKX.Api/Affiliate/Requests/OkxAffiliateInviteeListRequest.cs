namespace OKX.Api.Affiliate;

/// <summary>
/// Affiliate invitee list query.
/// </summary>
public record OkxAffiliateInviteeListRequest
{
    /// <summary>One-based page number.</summary>
    public int Page { get; set; } = 1;

    /// <summary>Items per page, from 1 through 1000. Defaults to 100.</summary>
    public int Limit { get; set; } = 100;

    /// <summary>Omit for a custom window with both bounds, or lifetime statistics without bounds.</summary>
    public OkxAffiliatePeriodType? PeriodType { get; set; }

    /// <summary>Unix milliseconds. The UTC calendar date is included and time of day is ignored.</summary>
    public long? Begin { get; set; }

    /// <summary>Unix milliseconds. The UTC calendar date is included even at midnight.</summary>
    public long? End { get; set; }

    /// <summary>Removed by OKX. Supplying this parameter rejects the request before sending.</summary>
    [Obsolete("Use UserIds for exact UID lookup. Channel search is no longer supported.")]
    public string? Keyword { get; set; }

    /// <summary>Commission calculation category.</summary>
    public OkxAffiliateCommissionCategory? CommissionCategory { get; set; }

    /// <summary>Sort field.</summary>
    public OkxAffiliateSortField? OrderBy { get; set; }

    /// <summary>Sort direction.</summary>
    public OkxAffiliateSortDirection? OrderDirection { get; set; }

    /// <summary>KYC status filter.</summary>
    public OkxAffiliateKycStatus? KycStatus { get; set; }

    /// <summary>External UID of a sub-affiliate whose invitees should be returned.</summary>
    public string? SubAffiliateUserId { get; set; }

    /// <summary>Up to 100 external invitee UIDs for exact matching.</summary>
    public IEnumerable<string>? UserIds { get; set; }

    /// <summary>Inclusive lower bound on relationship establishment time, as Unix milliseconds.</summary>
    public long? JoinTimeBegin { get; set; }

    /// <summary>Inclusive upper bound on relationship establishment time, as Unix milliseconds.</summary>
    public long? JoinTimeEnd { get; set; }
}
