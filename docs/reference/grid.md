# Grid

[Docs Home](../index.md) | [REST Reference](./index.md) | [DCA](./dca.md) | [Signal Bot](./signal-bot.md)

Official OKX docs: [Grid trading](https://www.okx.com/docs-v5/en/#order-book-trading-grid-trading)

## Overview

`api.Grid` manages OKX grid strategies for both spot and contract grid trading.

Grid commands, account queries and the margin estimate need credentials. The AI and planning helpers listed below are public.

## Command acknowledgements

Check `Success` before using `Data`. A successful command acknowledges the request, not the final position or fill. On a timeout, ambiguous reply or partial failure, reconcile the strategy and any open orders before retrying. Do not automatically resend an investment, withdrawal, copy or close.

- [Place](https://www.okx.com/docs-v5/en/#order-book-trading-grid-trading-post-place-grid-algo-order), [copy](https://www.okx.com/docs-v5/en/#order-book-trading-grid-trading-post-copy-grid-algo-order), [amend](https://www.okx.com/docs-v5/en/#order-book-trading-grid-trading-post-amend-grid-algo-order) and [stop](https://www.okx.com/docs-v5/en/#order-book-trading-grid-trading-post-stop-grid-algo-order) require a matching strategy identifier and successful item status. Place and copy return a new ID; a supplied client ID must match exactly. The copy source is not the new strategy.
- [Basic amendment](https://www.okx.com/docs-v5/en/#order-book-trading-grid-trading-post-amend-grid-algo-order-basic-param), [instant trigger](https://www.okx.com/docs-v5/en/#order-book-trading-grid-trading-post-instant-trigger-grid-algo-order), [margin adjustment](https://www.okx.com/docs-v5/en/#order-book-trading-grid-trading-post-adjust-margin-balance) and [add investment](https://www.okx.com/docs-v5/en/#order-book-trading-grid-trading-post-add-investment) return a strategy ID without a required item status. The same applies to the following three commands. If supplied, a malformed or failed item status cannot confirm success.
- [Contract close](https://www.okx.com/docs-v5/en/#order-book-trading-grid-trading-post-close-position-for-contract-grid): `marketClose: true` closes **all** positions. Omit size and price; OKX returns an empty order ID (exposed as `null`). For a partial close pass `false`, positive size and price. Save the resulting order ID. [Cancel close](https://www.okx.com/docs-v5/en/#order-book-trading-grid-trading-post-cancel-close-position-order-for-contract-grid) checks both IDs.
- [Spot withdrawal](https://www.okx.com/docs-v5/en/#order-book-trading-grid-trading-post-spot-grid-withdraw-income) requires an explicit, representable profit amount, including zero. Missing profit is not zero.

Each single command expects one row. Empty open-order lists remain valid.

## Inputs and migration

Existing method signatures remain available. Invalid combinations can now throw before dispatch.

- Place: supply quote and/or base investment for spot; use size, direction and leverage for contracts. Omit `basePosition` for neutral grids. For contract copies, automatic reserve requires total size; manual reserve requires actual margin and allows extra margin.
- Stop: select a matching spot or contract stop mode explicitly. No sale or liquidation is inferred. `StopOrderAsync` sends a one-element array. `StopOrdersAsync` accepts 1–10 distinct strategies. Inspect readable rows even on failure; match by ID, not response position.
- Amend: supply a change. A missing protection value leaves it unchanged. To cancel it, use `ClearTakeProfitTriggerPrice`, `ClearStopLossTriggerPrice`, `ClearTakeProfitRatio` or `ClearStopLossRatio` on `OkxGridOrderAmendRequest`; never set and clear the same value. These flags instruct the client to send empty strings. The table asks for a trigger price, but OKX also shows a trigger-only amendment. The client permits this. Contract ratio fields use `tpRatio` and `slRatio`.
- Spot top-ups use `TopUpAmount` on the amendment model or `TriggerOrderWithTopUpAsync` (`topUpAmt`). The original `TriggerOrderAsync` omits it.
- **Contract basic amendment:** omitted or zero `topupAmount` lets OKX automatically increase the investment by the required amount. Zero is **not** a spending cap. Errors 55124 and 55186 may include funding amounts in `Data` for the matching strategy. OKX's example shows different IDs; the client never attributes another strategy's amounts to this request.
- Margin changes require one positive amount or percentage. The investment page describes a contract-only operation but a spot-only `allowReinvestProfit` flag. The client omits this string flag unless specified. Confirm eligibility with OKX before relying on it.

## Example Calls

```csharp
var place = await api.Grid.PlaceOrderAsync(new OkxGridPlaceOrderRequest
{
    InstrumentId = "BTC-USDT",
    AlgoOrderType = OkxGridAlgoOrderType.SpotGrid,
    MaximumPrice = 5000,
    MinimumPrice = 400,
    GridNumber = 10,
    GridRunType = OkxGridRunType.Arithmetic,
    QuoteSize = 25
});

var history = await api.Grid.GetOrdersHistoryAsync(OkxGridAlgoOrderType.SpotGrid);
var ai = await api.Grid.GetAIParameterAsync(OkxGridAlgoOrderType.SpotGrid, "BTC-USDT");
```

## Method Catalog

### Strategy Lifecycle

- `PlaceOrderAsync`
- `AmendOrderAsync`
- `AmendBasicParametersAsync`
- `StopOrderAsync`
- `StopOrdersAsync`
- `ClosePositionAsync`
- `CancelClosePositionAsync`
- `CopyOrderAsync`
- `TriggerOrderAsync`
- `TriggerOrderWithTopUpAsync`

### Queries

- `GetOpenOrdersAsync`
- `GetOrdersHistoryAsync`
- `GetOrderAsync`
- `GetSubOrdersAsync`
- `GetPositionsAsync`

### Margin and Capital Management

- `WithdrawIncomeAsync`
- `ComputeMarginBalanceAsync`
- `AdjustMarginBalanceAsync`
- `AddInvestmentAsync`

### AI and Planning Helpers

- `GetAIParameterAsync`
- `ComputeMinimumInvestmentAsync`
- `RsiBacktestAsync`
- `GetMaximumGridQuantityAsync`

## Request-Model Overloads

The following `Grid` methods have typed request-model overloads alongside their longer positional signatures:

- `PlaceOrderAsync(OkxGridPlaceOrderRequest)`
- `AmendOrderAsync(OkxGridOrderAmendRequest)`

## Request-Model Examples

```csharp
var place = await api.Grid.PlaceOrderAsync(new OkxGridPlaceOrderRequest
{
    InstrumentId = "BTC-USDT",
    AlgoOrderType = OkxGridAlgoOrderType.SpotGrid,
    MaximumPrice = 50000m,
    MinimumPrice = 40000m,
    GridNumber = 10,
    GridRunType = OkxGridRunType.Arithmetic,
    QuoteSize = 25m
});

var amend = await api.Grid.AmendOrderAsync(new OkxGridOrderAmendRequest
{
    AlgoOrderId = 123456789,
    InstrumentId = "BTC-USDT",
    TakeProfitTriggerPrice = 52000m,
    StopLossTriggerPrice = 39000m
});
```

## Tips

- The grid client has both simple positional overloads and rich request-model flows.
- Contract grid and spot grid parameters differ; prefer the typed request models when building production strategies.


