# Affiliate

[Docs Home](../index.md) | [REST Reference](./index.md) | [Broker](./broker.md)

Official OKX docs: [Affiliate](https://www.okx.com/docs-v5/en/#affiliate)

## Overview

`api.Affiliate` exposes private affiliate performance, invitee, link, and sub-affiliate reporting. It requires credentials.

## Example Calls

```csharp
var summary = await api.Affiliate.GetPerformanceSummaryAsync(
    new OkxAffiliatePerformanceSummaryRequest
    {
        PeriodType = OkxAffiliatePeriodType.Last30Days
    });

var invitees = await api.Affiliate.GetInviteesAsync(
    new OkxAffiliateInviteeListRequest
    {
        Page = 1,
        Limit = 100,
        UserIds = ["835449167911924693", "835449167911924700"],
        JoinTimeBegin = DateTimeOffset.UtcNow.AddDays(-30).ToUnixTimeMilliseconds(),
        JoinTimeEnd = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        KycStatus = OkxAffiliateKycStatus.Verified,
        OrderBy = OkxAffiliateSortField.Volume,
        OrderDirection = OkxAffiliateSortDirection.Descending
    });

Console.WriteLine($"Pages: {invitees.Data?.TotalPages}");
foreach (var invitee in invitees.Data?.Items ?? [])
    Console.WriteLine($"{invitee.UserId}: {invitee.TotalVolume} USDT");

var inviteeDetail = await api.Affiliate.GetInviteeAsync(
    new OkxAffiliateInviteeDetailRequest
    {
        UserId = "835449167911924693",
        PeriodType = OkxAffiliatePeriodType.Last30Days
    });

Console.WriteLine($"30-day volume: {inviteeDetail.Data?.PeriodVolume} USDT");
```

## Method Catalog

- `GetPerformanceSummaryAsync`
- `GetInviteeAsync`
- `GetInviteesAsync`
- `GetInviteeRelationAsync`
- `GetAffiliateLinksAsync`
- `GetCoInviterLinksAsync`
- `GetSubAffiliatesAsync`
- `GetRebateInformationAsync`

## Tips

- Paginated responses return `OkxPaginatedResult<T>` so the root-level `totalPage` value is not lost. Use `TotalPages` and `Items` to continue paging.
- [GetInviteeRelationAsync](https://www.okx.com/docs-v5/en/#affiliate-rest-api-get-invitee-relation) checks a single direct relationship independently of the incentive model. Check `Success` first. Unknown or invalid UIDs may return `IsInvitedByMe=false`. [Invitee detail](https://www.okx.com/docs-v5/en/#affiliate-rest-api-get-the-invitee-39-s-detail) returns the channel name in `AffiliateCode`, falling back to its ID or an empty string.
- The [invitee list](https://www.okx.com/docs-v5/en/#affiliate-rest-api-get-invitee-list) allows 1–1000 rows per page and defaults to 100. Do not set the removed `Keyword` property. Channel-name search is unavailable. The commission, volume, fee and deposit amounts reflect the selected window even when a property starts with Total.
- For list and [summary](https://www.okx.com/docs-v5/en/#affiliate-rest-api-get-performance-summary) statistics, supply `Begin` and `End` together in Unix milliseconds. Set `PeriodType` to Custom or leave it unset. An explicit preset rejects bounds. With all three omitted the window is lifetime. OKX extracts inclusive UTC dates while keeping UTC+8 business-day aggregation. Join-time bounds retain time of day. List statistics and join filters each allow 90 days with starts within the last 180 days.
- `UserIds` sends one or up to 100 exact external UIDs through the comma-separated `uid` parameter. Unknown UIDs are skipped by OKX; when none resolve, the endpoint returns an empty page rather than the unfiltered invitee list.
- `GetInviteeAsync` accepts a typed request when `PeriodType` and `PeriodVolume` are needed. `Custom` is not supported for detail queries, and `PeriodVolume` is omitted/null when no period is requested.
- The current Affiliate reporting endpoints have separate limits of 3 requests per second per User ID; the client registers each documented endpoint limit.
- `GetRebateInformationAsync` is a legacy endpoint that OKX marks for removal. Prefer `GetInviteeAsync`.


