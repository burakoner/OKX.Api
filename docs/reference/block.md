# Block Trading

[Docs Home](../index.md) | [REST Reference](./index.md) | [Spread](./spread.md) | [Trade](./trade.md)

Official OKX docs: [Block Trading](https://www.okx.com/docs-v5/en/#block-trading)

## Overview

`api.Block` combines private RFQ and quote management with public block-trade market data.

It is a mixed section:

- RFQs, quotes, MMP, and private trade queries require credentials
- public block tickers and public block trade feeds do not

## Example Calls

```csharp
api.SetApiCredentials("YOUR-API-KEY", "YOUR-API-SECRET", "YOUR-API-PASSPHRASE");

var counterparties = await api.Block.GetCounterpartiesAsync();
var quoteProducts = await api.Block.GetQuoteProductsAsync();
var mmp = await api.Block.GetMmpAsync();
var rfqs = await api.Block.GetRfqsAsync();
var quotes = await api.Block.GetQuotesAsync();
```

Public examples:

```csharp
var tickers = await api.Block.GetTickersAsync(OkxInstrumentType.Option, instrumentFamily: "BTC-USD");
var ticker = await api.Block.GetTickerAsync("BTC-USD-240628-50000-C");
var publicTrades = await api.Block.GetPublicExecutedTradesAsync();
```

## Method Catalog

### RFQs and Quotes

- `GetCounterpartiesAsync`
- `CreateRfqAsync`
- `CancelRfqAsync`
- `CancelRfqsAsync`
- `CancelAllRfqsAsync`
- `ExecuteQuoteAsync`
- `GetQuoteProductsAsync`
- `SetQuoteProductsAsync`
- `CreateQuoteAsync`
- `CancelQuoteAsync`
- `CancelQuotesAsync`
- `CancelAllQuotesAsync`
- `CancelAllQuotesAfterAsync`

### MMP and Private Queries

- `ResetMmpAsync`
- `SetMmpAsync`
- `GetMmpAsync`
- `GetRfqsAsync`
- `GetQuotesAsync`
- `GetTradesAsync`

### Public Market Data

- `GetTickersAsync`
- `GetTickerAsync`
- `GetPublicExecutedTradesAsync`
- `GetPublicRecentTradesAsync`

### WebSocket Channels

- `SubscribeToRfqsUpdatesAsync`
- `SubscribeToUserStructureTradesAsync`
- `SubscribeToPublicStructureTradesAsync`

## Collection limits

[Create RFQ](https://www.okx.com/docs-v5/en/#block-trading-rest-api-create-rfq) supports up to 15 legs. Per-account allocations retain their own nested legs. [Cancel multiple RFQs](https://www.okx.com/docs-v5/en/#block-trading-rest-api-cancel-multiple-rfqs) and [cancel multiple quotes](https://www.okx.com/docs-v5/en/#block-trading-rest-api-cancel-multiple-quotes) require a list of 1–100 exchange or client IDs. When both lists are sent, exchange IDs take precedence.

## Command acknowledgements

Check `Success` before relying on `Data`. A failed call can still contain readable rows, including confirmed fills or cancellations. An incomplete, contradictory or unrelated reply is **not** proof that nothing happened. Reconcile through [Get RFQs](https://www.okx.com/docs-v5/en/#block-trading-rest-api-get-rfqs), [Get Quotes](https://www.okx.com/docs-v5/en/#block-trading-rest-api-get-quotes) or [Get Trades](https://www.okx.com/docs-v5/en/#block-trading-rest-api-get-trades) before deciding whether to act again. These methods do not retry a command.

- [Create RFQ](https://www.okx.com/docs-v5/en/#block-trading-rest-api-create-rfq) and [Create Quote](https://www.okx.com/docs-v5/en/#block-trading-rest-api-create-quote) require one matching result with the submitted legs, IDs and a live or filled state. For quotes this includes side and prices. For group RFQs check each allocation, not only the parent.
- [Cancel RFQ](https://www.okx.com/docs-v5/en/#block-trading-rest-api-cancel-rfq) and [Cancel Quote](https://www.okx.com/docs-v5/en/#block-trading-rest-api-cancel-quote) require a matching target and `sCode=0`. An RFQ ID alone does not identify a quote. For batch cancellations, use distinct IDs. Success requires one confirmation per target in any order. A repeated exchange ID cannot confirm two client IDs. Check individual rows even on partial failure (`code=2`).
- [Cancel all RFQs](https://www.okx.com/docs-v5/en/#block-trading-rest-api-cancel-all-rfqs), [Cancel all quotes](https://www.okx.com/docs-v5/en/#block-trading-rest-api-cancel-all-quotes) and [Reset MMP status](https://www.okx.com/docs-v5/en/#block-trading-rest-api-reset-mmp-status) return a timestamp, not per-target results. [Cancel all after](https://www.okx.com/docs-v5/en/#block-trading-rest-api-cancel-all-after) accepts 10–120 seconds or 0 to disable. Check the returned deadline; a successful countdown request does not mean quotes are already cancelled.
- [Set MMP](https://www.okx.com/docs-v5/en/#block-trading-rest-api-set-mmp) confirms the requested interval, freeze duration and attempt count. Intervals are in milliseconds. A monitoring window of 0 disables MMP; the maximum is 600,000. A freeze duration of 0 requires manual reset when triggered. [Set quote products](https://www.okx.com/docs-v5/en/#block-trading-rest-api-set-quote-products) requires Boolean `result: true`. Use `instId` for spot entries and `instFamily` for derivatives.

## RFQ inputs and execution

- Invalid inputs can now throw before sending. Use alphanumeric client IDs (1–32 characters) and tags (1–16). Leg sizes and prices must be positive. RFQ, quote and execution legs are captured once before dispatch. Supply RFQ `LimitPrice` on **every** leg to enable automatic execution at the specified price or better, or omit it on all legs.
- Only the master account can create a group RFQ. Allocate to at most ten subaccounts; use `"0"` for the master. Each account must receive the same proportion of every leg, and allocations must sum to the requested size of each instrument. OKX ignores `allowPartialExecution` for a group: a child account can fail independently.
- Quote the entire RFQ. Optional expiry is 10–120 seconds. **A new quote automatically cancels the previous active quote on that RFQ**; simultaneous two-sided quoting is not supported. Wait for creation to finish before cancelling. Racing a replacement can return `70400` for the old ID.
- [Execute Quote](https://www.okx.com/docs-v5/en/#block-trading-rest-api-execute-quote) accepts optional sizes in the original leg ratio. Group RFQs require full sizes. OKX enforces the original quantities; the wrapper can compare only the sizes you supply and the fills OKX reports. The local limit is two requests per three seconds. OKX counts requests by user ID across clients.
- A confirmed group execution returns one trade. Parent IDs can be blank. Each reported account must have a successful status, a block trade ID and one fill with a trade ID per instrument. Legs can arrive in any order. An omitted child `instId` is accepted only for a single-leg group.
- Each instrument's filled sizes must add up exactly to its parent size. Signed fees (charges and rebates) must also balance when all amounts and currencies are present. Missing fee information skips only that instrument's fee comparison; it is not treated as zero. Conflicting currencies on reported fees prevent confirmation.
- On a mismatch, `Success` and the returned trade's `IsSuccessful` are false. Inspect `AccountLevelAllocations` for readable fills and reconcile them before taking further action. The wrapper never automatically replays the command.
- [Trade history](https://www.okx.com/docs-v5/en/#block-trading-rest-api-get-trades) can return `IsSuccessful=true` when **only one** account filled. Read each allocation's `Code` (`sCode` for execution, `errorCode` for history). Never resubmit the full group just because one account failed.
- Use `RfqIdText`, `QuoteIdText`, `BlockTradeIdText` and leg `TradeIdText` where available to preserve exact IDs. Numeric projections remain for compatibility and can lose leading zeros or return zero (null for block trade IDs) when an ID cannot be represented. Execute Quote and Cancel All After show ten-digit seconds in examples; the wrapper converts these to milliseconds and accepts millisecond responses as well.

## RFQ State and Trade Mapping Semantics

- `filled` means the RFQ was executed against that maker's quote.
- `traded_away` is maker-only. A taker can execute Maker A's quote, so Maker A sees `filled` while another invited Maker B sees the same RFQ as `traded_away`.
- The private `struc-block-trades` channel pushes only to the taker and the executing maker. A maker that sees `traded_away` does not receive that trade update.
- In the public `public-struc-block-trades` channel, a normal RFQ has a one-to-one `blockTdId` to `rfqId` relationship. A Group RFQ can map one `rfqId` to multiple `blockTdId` values; counterparties can cross-reference both identifiers through the private structure channel.
- Parent-level Group RFQ structure updates can return empty `blockTdId` and leg `tradeId` values. The wrapper exposes those fields as nullable values and keeps the per-account identifiers in `AccountLevelAllocations`.


