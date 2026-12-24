namespace OKX.Api.Affiliate;

/// <summary>
/// Affiliate performance summary query.
/// </summary>
public record OkxAffiliatePerformanceSummaryRequest
{
    /// <summary>
    /// Omit for a custom window with both bounds, or lifetime statistics without bounds.
    /// </summary>
    public OkxAffiliatePeriodType? PeriodType { get; set; }

    /// <summary>
    /// Unix milliseconds. The UTC calendar date is included and time of day is ignored.
    /// </summary>
    public long? Begin { get; set; }

    /// <summary>
    /// Unix milliseconds. The UTC calendar date is included even at midnight.
    /// </summary>
    public long? End { get; set; }
}
