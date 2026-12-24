# Account

[Docs Home](../index.md) | [REST Reference](./index.md) | [Trade](./trade.md) | [Funding](./funding.md)

Official OKX docs: [Trading Account](https://www.okx.com/docs-v5/en/#trading-account)

## Overview

`api.Account` covers trading-account state: balances, positions, leverage, fees, bills, margin settings, risk controls, and portfolio tools.

Use it through:

```csharp
var api = new OkxRestApiClient();
api.SetApiCredentials("YOUR-API-KEY", "YOUR-API-SECRET", "YOUR-API-PASSPHRASE");
```

All `Account` methods are private and require credentials.

## Example Calls

```csharp
var instruments = await api.Account.GetInstrumentsAsync(OkxInstrumentType.Spot);
var balances = await api.Account.GetBalancesAsync();
var positions = await api.Account.GetPositionsAsync();
var positionHistory = await api.Account.GetPositionsHistoryAsync();
var bills = await api.Account.GetBillHistoryAsync();
var config = await api.Account.GetConfigurationAsync();
var leverage = await api.Account.GetLeverageAsync("BTC-USD-240628", OkxAccountMarginMode.Isolated);
var feeRates = await api.Account.GetFeeRatesAsync(OkxInstrumentType.Spot);
var greeks = await api.Account.GetGreeksAsync();
var mmp = await api.Account.GetMmpAsync("BTC-USDT");
var programs = await api.Account.GetGlpV2OverviewAsync();
var autoEarn = await api.Account.GetAutoEarnInfoAsync("USDT");
```

Example configuration flow:

```csharp
await api.Account.SetPositionModeAsync(OkxTradePositionMode.LongShortMode);
await api.Account.SetLeverageAsync(5, instrumentId: "BTC-USDT-SWAP", marginMode: OkxAccountMarginMode.Cross);
await api.Account.SetGreeksAsync(OkxAccountGreeksType.GreeksInCoins);
await api.Account.SetTradingConfigAsync(OkxAccountStrategyType.DeltaNeutral);
```

Demo balance adjustment requires a demo client and changes the demo account balance. The operation is atomic. Increase requests are limited to three per user per UTC day; reduce requests have no request-count limit. A single increase request may add at most 1 BTC, 1 ETH, 5,000 USDT, and 100 OKB:

```csharp
var demoApi = new OkxRestApiClient(new OkxRestApiOptions
{
    DemoTradingService = true
});
demoApi.SetApiCredentials("DEMO-API-KEY", "DEMO-API-SECRET", "DEMO-API-PASSPHRASE");

var adjustment = await demoApi.Account.AdjustDemoAccountBalanceAsync(
    new OkxAccountDemoBalanceAdjustmentRequest
    {
        Type = OkxAccountDemoBalanceAdjustmentType.Increase,
        Adjustments =
        [
            new()
            {
                Currency = "USDT",
                Amount = 100m
            }
        ]
    });
```

## Method Catalog

### Bills, Balances, and Positions

- `GetBillTypesAsync`
- `GetInstrumentsAsync`
- `GetBalancesAsync`
- `GetPositionsAsync`
- `GetPositionsHistoryAsync`
- `GetPositionRiskAsync`
- `GetBillHistoryAsync`
- `GetBillArchiveAsync`
- `ApplyBillDataAsync`
- `GetBillDataAsync`

[ApplyBillDataAsync](https://www.okx.com/docs-v5/en/#trading-account-rest-api-apply-bills-details-since-2021) applies for unified-account bill data outside the current quarter. OKX specifies 12 applications per day per user ID. The default local limiter uses a rolling 24-hour window and fails immediately at capacity, even under `Wait`. It cannot track other clients or survive restarts. [GetBillDataAsync](https://www.okx.com/docs-v5/en/#trading-account-rest-api-get-bills-details-since-2021) has a separate limit of 10 queries per 2 seconds. Both methods require a four-digit year and a valid quarter, and accept multiple bill types which are sent as one comma-separated `type` value. Use `GetBillTypesAsync` for the runtime type/subtype mapping.

A successful `ApplyBillDataAsync` with `Data.Result=false` means generation is pending. The API documents the strings `"true"` and `"false"`; JSON Booleans are also accepted. For a pending file, OKX says to check the link after two hours; generation may take longer at peak load and support should be contacted if it is still unavailable after three hours. A generated download link expires after 5.5 hours, and OKX says the same quarter does not need to be applied for again within 30 days.

### Configuration and Leverage

- `ActivateFeatureAsync`
- `GetConfigurationAsync`
- `SetPositionModeAsync`
- `SetLeverageAsync`
- `GetLeverageAsync`
- `GetLeverageEstimatedInformationAsync`
- `SwitchPresetAccountModeAsync`
- `PrecheckAccountModeSwitchAsync`
- `SetTradingConfigAsync`
- `PrecheckSetDeltaNeutralAsync`
- `SetLevelAsync`

### Explicit USDC Feature Activation

`ActivateFeatureAsync(OkxAccountFeature.UsdcOrderBookTrading)` implements signed `POST /api/v5/account/activate-feature` with the required string `feature: "1"`. The complete [official contract](https://www.okx.com/docs-v5/en/#trading-account-rest-api-activate-feature) says to call it **only after order placement returns 54109**, not proactively for every account or instrument. It changes account state and is never called automatically by Trade methods.

Activation is shared by the master account and all its sub-accounts; the master or any one sub-account only needs to call once. Coordinate that choice across your application/accounts. No local activation cache, capability inference, order replay, or retry is introduced. Error `51773` means this activation feature is unsupported (the general error table describes regional availability); it does **not** prove Crypto-USDC trading is unavailable. Do not send a real order merely to probe that question.

Success contains `data: []` and no response parameters, so the method returns native dataless `RestCallResult`, preserving `Success`, numeric errors/messages and HTTP request/response metadata, without inventing a boolean or timestamp response. The SDK's dataless result has no `Raw` property. Missing credentials retain the existing client authentication exception convention; cancellation is forwarded normally.

The registered endpoint guard allows 5 requests per 2 seconds within the configured client limiter. The official key is User ID, so applications using multiple keys/clients/processes for the same account must coordinate their combined usage; this is not a global account limiter. See [Crypto-USDC migration](./trade.md#crypto-usd-to-crypto-usdc-migration) for account quote-currency selection.

### Limits, Fees, and Rates

- `GetMaximumOrderQuantityAsync`
- `GetMaximumAvailableAmountAsync`
- `GetMaximumLoanAmountAsync`
- `GetFeeRatesAsync`
- `GetInterestAccruedAsync`
- `GetInterestRateAsync`
- `GetInterestLimitsAsync`
- `GetMaximumWithdrawalsAsync`
- `GetRiskStateAsync`

### Directional limits and account settings

- For FUTURES/SWAP in long/short mode, compare buy and sell capacity separately. [Maximum quantity](https://www.okx.com/docs-v5/en/#trading-account-rest-api-get-maximum-order-quantity) and [available amount](https://www.okx.com/docs-v5/en/#trading-account-rest-api-get-maximum-available-balance-equity) accept one to five comma-separated instruments of one type. Pass the intended position side for [leverage estimates](https://www.okx.com/docs-v5/en/#trading-account-rest-api-get-leverage-estimated-info). The legacy name `EstimatedMaximumBaseLoan` represents contracts for FUTURES/SWAP and base currency for MARGIN.
- [GetConfigurationAsync](https://www.okx.com/docs-v5/en/#trading-account-rest-api-get-account-configuration) exposes `CorporateActionOrderMode` for splits and reverse splits. With `relist`, OKX cancels and replaces open limit orders at adjusted prices and sizes. With `cancel_only` there is no replacement. Missing values stay null. Read `Permissions` for the full comma-separated key permissions. The legacy enum only represents a single known permission.
- [GetAutoEarnInfoAsync](https://www.okx.com/docs-v5/en/#trading-account-rest-api-get-auto-earn-info) returns fractional APR even if earn is off. A blank quota means unlimited and maps to null. The quota is shared across master and sub-accounts.
- [GetLiquidityBoosterBudgetAsync](https://www.okx.com/docs-v5/en/#trading-account-rest-api-get-liquidity-booster-budget) requires a master key. The current UTC+8 month's budget and remaining amount are program-wide, updated hourly.

### Global Liquidity Program

For GLP-A/B, start with [GetGlpV2OverviewAsync](https://www.okx.com/docs-v5/en/#overview-global-liquidity-program-glp-a-glp-b-get-glp-v2-overview). Use the returned business ID for [GetGlpV2AssessmentDetailsAsync](https://www.okx.com/docs-v5/en/#overview-global-liquidity-program-glp-a-glp-b-get-glp-v2-assessment-details) or [GetGlpV2PerformanceHistoryAsync](https://www.okx.com/docs-v5/en/#overview-global-liquidity-program-glp-a-glp-b-get-glp-v2-performance-history). IDs 14–16 are maker programs and 17–19 are taker programs, each in SPOT, FUT_NTO, PERP order. Sub-account keys resolve to the master. Missing shares stay null. Each path allows five calls per two seconds.

[GLP-C](https://www.okx.com/docs-v5/en/#overview-global-liquidity-program-glp-c) requires a whitelisted account. Each endpoint allows five calls per second per user.

- `GetGlpCEligibleInstrumentsAsync` and `GetGlpCEnrollmentStatisticsAsync` use SPOT or PERP. Identify instruments by type and ID together. A missing page or a missing, null or non-Boolean `hasNextPage` fails the lookup; do not assume the last page was reached.
- `GetGlpCMinuteAssessmentAsync`, `GetGlpCHourlyInstrumentAssessmentAsync` and `GetGlpCHourlyAssessmentSummaryAsync` take inclusive UTC Unix milliseconds within the last 72 hours. Instrument code takes precedence over ID. Hourly summaries return SWAP for PERP. Treat in-progress hours as provisional and delayed data as unavailable.

#### GLP-C enrollment

[`EnrollGlpCInstrumentsAsync`](https://www.okx.com/docs-v5/en/#overview-global-liquidity-program-glp-c-post-enroll-glp-c-instruments) requires Trade permission and applies to the entire participant starting in the current minute. **Withdrawal is not supported.** OKX includes instruments already enrolled in `EnrolledInstruments`.

Send one or more distinct `(InstrumentType, InstrumentId)` pairs. The client rejects duplicate pairs before sending. SPOT and PERP with the same ID are distinct. Matching is exact and independent of response order.

- `Success=true` means OKX returned code zero, both lists and exactly one readable outcome per requested pair. **Check `FailedInstruments`**: some or even all pairs may have been rejected. In the official example, SPOT BTC-USDT is enrolled and PERP BTC-USDT is not.
- `Success=false` does not mean nothing changed. Missing, malformed, repeated, conflicting or unexpected entries fail the check. Inspect `Data` if present: readable rows are retained in their original lists, including duplicates or unexpected pairs, even on a server error. They are evidence for reconciliation, not a confirmed result. No readable rows means no `Data`.
- The client does not replay enrollment. Before another submission, [check registered instruments](https://www.okx.com/docs-v5/en/#overview-global-liquidity-program-glp-c-get-glp-c-eligible-instruments) with `GetGlpCEligibleInstrumentsAsync` (filter 2, separately for each type). Check every page. This query only lists instruments tradable by the account; absence alone does not establish rejection.

#### Deprecated GLP endpoints

- `GetGlpTodayPerformanceAsync`
- `GetGlpHistoricalPerformanceAsync`

These signed, read-only endpoints are available only to enrolled GLP accounts; when called with a sub-account API key, OKX resolves the master account. The client applies the documented, separate limit of five requests per two seconds to each endpoint.

`GetGlpTodayPerformanceAsync` returns daily and month-to-date volume/share metrics for all enrolled programs. `DataDate` is a UTC+8 `yyyy-MM-dd` snapshot date, normally T-1 and falling back to T-2 while T-1 is incomplete. When `DataReady` is false, `Programs` is empty. `FUT_NTO` maps to `OkxAccountGlpProgram.ExpiryAndNitro`; its Type A, Type B, and TradFi category objects can be null while `Total` remains present.

`GetGlpHistoricalPerformanceAsync` requires a program and returns newest-first daily rows. `begin` and `end` are inclusive Unix-millisecond filters interpreted by OKX as UTC+8 dates. Defaults are the first day of the current month and today; the default page size is 31 and the maximum is 100.

Legacy contracts are [today performance](https://www.okx.com/docs-v5/en/#overview-global-liquidity-program-deprecated-get-glp-today-performance) and [historical performance](https://www.okx.com/docs-v5/en/#overview-global-liquidity-program-deprecated-get-glp-historical-performance).

### Margin, Borrow, and Collateral

- `SetMarginBalanceAsync`
- `ManualBorrowRepayAsync`
- `ManualBorrowAsync`
- `ManualRepayAsync`
- `SetAutoRepayAsync`
- `GetBorrowRepayHistoryAsync`
- `SetAutoLoanAsync`
- `SetCollateralAssetsAsync`
- `GetCollateralAssetsAsync`
- `SetSettleCurrencyAsync`

[SetAutoLoanAsync](https://www.okx.com/docs-v5/en/#trading-account-rest-api-set-auto-loan) and [SetAutoRepayAsync](https://www.okx.com/docs-v5/en/#trading-account-rest-api-set-auto-repay) require a single Boolean matching the requested state. A mismatched value remains available in `Data` with `Success=false`. Disabling a setting successfully returns `Data=false`.

### Options, MMP, and Portfolio Tools

- `SetFeeTypeAsync`
- `SetGreeksAsync`
- `SetIsolatedMarginModeAsync`
- `PositionBuilderAsync`
- `SetRiskOffsetAmountAsync`
- `GetGreeksAsync`
- `GetPositionTiersAsync`
- `ActivateOptionAsync`
- `ResetMmpAsync`
- `SetMmpAsync`
- `GetMmpAsync`
- `MovePositionsAsync`
- `GetMovePositionsHistoryAsync`
- `SetAutoEarnAsync`

### Moving positions

[Move positions](https://www.okx.com/docs-v5/en/#trading-account-rest-api-move-positions) requires a VIP6 or higher master-account key and two different accounts under that master. Use `"0"` for the master. Margin positions are unsupported; the current table permits TradeFi positions including equity perpetuals/XPerp.

- Supply a case-sensitive alphanumeric client ID (1–32 characters) and 1–30 legs. Each leg needs a source position ID, positive contract quantity, explicit source side and destination object. The source must reduce the existing position: sell to reduce a long, buy to reduce a short. OKX checks the actual position and available quantity.
- Use `cross` or `isolated` for the destination trade mode. In one-way mode use `net`; in hedge mode select `long` or `short` deliberately. Omitting the position side in hedge mode opens a new position. The client never guesses account settings. Each yielded leg and both nested objects are copied before enumeration continues.
- With rate limiting enabled, the local limiter allows one move per second. Coordinate other clients and keys against OKX's master UID limit. OKX counts only successful moves toward the rolling limit of 15 per source account per 24 hours.
- `Success` requires one matching `filled` result with the same accounts and client ID and a confirmed outcome for both sides of every leg. Replies may be reordered. The example includes `to.sz` but the response table omits it; the client checks it when present. Use `BlockTradeIdText` and `From.PositionIdText` for exact identifiers. The numeric properties return zero for missing or non-Int64 IDs.
- On failure, inspect any readable `Data` and both leg codes before acting. The wrapper does not retry. [Move history](https://www.okx.com/docs-v5/en/#trading-account-rest-api-get-move-positions-history) shows pending and filled moves from the last three days, not failed moves. A missing row alone is not proof that retrying is safe.

### Demo Trading

- `AdjustDemoAccountBalanceAsync`

## Request-Model Overloads

The following `Account` methods have typed request-model overloads in addition to the shorter positional signatures:

- `GetPositionsHistoryAsync(OkxAccountPositionsHistoryRequest)`
- `GetBillHistoryAsync(OkxAccountBillQueryRequest)`
- `GetBillArchiveAsync(OkxAccountBillQueryRequest)`
- `SetLeverageAsync(OkxAccountSetLeverageRequest)`
- `GetMaximumLoanAmountAsync(OkxAccountMaximumLoanAmountRequest)`
- `GetInterestAccruedAsync(OkxAccountInterestAccruedRequest)`
- `GetBorrowRepayHistoryAsync(OkxAccountBorrowRepayHistoryRequest)`

## Request-Model Examples

```csharp
var positionHistoryRequest = new OkxAccountPositionsHistoryRequest
{
    InstrumentType = OkxInstrumentType.Swap,
    InstrumentId = "BTC-USDT-SWAP",
    MarginMode = OkxAccountMarginMode.Cross,
    Limit = 50
};

var positionHistory = await api.Account.GetPositionsHistoryAsync(positionHistoryRequest);

var billQuery = new OkxAccountBillQueryRequest
{
    Currency = "USDT",
    Begin = DateTimeOffset.UtcNow.AddDays(-7).ToUnixTimeMilliseconds(),
    Limit = 100
};

var billHistory = await api.Account.GetBillHistoryAsync(billQuery);
var billArchive = await api.Account.GetBillArchiveAsync(billQuery);

var leverageRequest = new OkxAccountSetLeverageRequest
{
    Leverage = 3,
    InstrumentId = "BTC-USDT-SWAP",
    MarginMode = OkxAccountMarginMode.Cross
};

await api.Account.SetLeverageAsync(leverageRequest);

var maximumLoan = await api.Account.GetMaximumLoanAmountAsync(new OkxAccountMaximumLoanAmountRequest
{
    MarginMode = OkxAccountMarginMode.Cross,
    InstrumentId = "BTC-USDT",
    MarginCurrency = "USDT"
});

var interestAccrued = await api.Account.GetInterestAccruedAsync(new OkxAccountInterestAccruedRequest
{
    Currency = "USDT",
    Limit = 20
});

var borrowRepayHistory = await api.Account.GetBorrowRepayHistoryAsync(new OkxAccountBorrowRepayHistoryRequest
{
    Currency = "USDT",
    Limit = 20
});
```

## Tips

- Prefer request-model overloads when a call takes many optional filters.
- `GetFeeRatesAsync` accepts `instId` only for SPOT/MARGIN and `instFamily` only for FUTURES/SWAP/OPTION; `groupId` cannot be combined with either selector. `feeGroup[].RpiMaker` is the current RPI rate, while `ElpMaker` preserves OKX's historical alias and `EffectiveRpiMaker` reads either form. The deprecated root fee fields remain available for payload compatibility. OKX limits this endpoint to 5 requests per 2 seconds per User ID.
- Maker/taker fee-rate signs follow OKX's contract: positive means rebate and negative means commission. Delivery and exercise rates use positive values for commission. Zero-fee trading is not reflected by this endpoint.
- `GetPositionTiersAsync` returns all rows that OKX sends; do not assume a single result.
- `PositionBuilderAsync` is useful for portfolio margin and delta-neutral tooling, not day-to-day spot usage.
- Private `GetInstrumentsAsync` requires `seriesId` for EVENTS and `instFamily` for OPTION. A `FUTURES` query also returns Pre-market X-Perps as `RuleType = PreMarket`, changing to `XPerp` after conversion. SWAP/FUTURES responses expose both USD `maxPlatOILmt` and coin-denominated `maxPlatOICoinLmt`; OKX reports platform-limit opening rejections with error `54031`.
- Private instruments expose `RpiMakerPermission`. `EffectiveRpiMakerPermission` prefers `rpi` and reads `elp` only for historical compatibility.
- For SPOT, private `TradeQuoteCurrencyList` supplies the quote currencies allowed for the account; the public quote symbol alone is not an account permission. Instruments request/schema parity and the retained conservative per-type-throttling boundary are documented in the [catalog reference](./public.md#instrument-catalog-and-incremental-updates).
- `AdjustDemoAccountBalanceAsync` is rejected locally unless `DemoTradingService` is enabled. It supports only BTC, ETH, USDT, and OKB; OKX validates the current precision for each currency server-side.
- OKX reports exhausted daily increase quota as `59691`, insufficient balance as `59692`, and insufficient transferable balance as `59693`.
- GLP endpoints return `50030` when the API key lacks access. Required/invalid or mismatched filters remain available through the standard OKX errors `50014`, `51000`, and `50016`.


