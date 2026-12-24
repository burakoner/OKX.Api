# Algo

[Docs Home](../index.md) | [REST Reference](./index.md) | [Trade](./trade.md) | [Grid](./grid.md)

Official OKX docs: [Order Book Trading](https://www.okx.com/docs-v5/en/#order-book-trading)

## Overview

`api.Algo` covers OKX algo-order workflows such as conditional and advanced order types.

All `Algo` methods are private and require credentials.

## Example Calls

```csharp
var place = await api.Algo.PlaceOrderAsync(
    "BTC-USDT",
    OkxTradeMode.Isolated,
    OkxTradeOrderSide.Sell,
    OkxAlgoOrderType.Conditional,
    size: 0.001m, slTriggerPrice: 40000m, slOrderPrice: -1m);

var order = await api.Algo.GetOrderAsync(algoOrderId: 1000001);
var open = await api.Algo.GetOpenOrdersAsync(OkxAlgoOrderType.OCO);
var history = await api.Algo.GetOrderHistoryAsync(
    OkxAlgoOrderType.Conditional,
    algoOrderState: OkxAlgoOrderState.Canceled);
```

Trigger-to-chase orders are not the same contract as standalone chase orders. A trigger-to-chase request sets `ordType=trigger`, `advanceOrdType=chase`, and sends chase values inside `advChaseParams`:

```csharp
var triggerChase = await api.Algo.PlaceOrderAsync(
    "BTC-USDT-SWAP",
    OkxTradeMode.Cross,
    OkxTradeOrderSide.Buy,
    OkxAlgoOrderType.Trigger,
    size: 2m,
    triggerPrice: 90000m,
    triggerPriceType: OkxAlgoPriceType.Mark,
    triggerOrderType: OkxAlgoTriggerOrderType.Chase,
    advancedChaseParameters:
    [
        new()
        {
            ChaseType = OkxAlgoChaseType.Distance,
            ChaseValue = 25m,
            MaximumChaseType = OkxAlgoChaseType.Ratio,
            MaximumChaseValue = 0.02m
        }
    ]);
```

For this form, `orderPrice` and `attachedAlgoOrders` are invalid. Before the trigger fires, `OkxAlgoOrder.SubAlgoIdList` is empty. After it fires, that list contains the spawned chase algo ID and `OrderIdList` remains empty. Standalone `ordType=chase` continues to use the root `chaseType`, `chaseVal`, `maxChaseType`, and `maxChaseVal` arguments.

Only `NewChaseValue` and `NewMaximumChaseValue` can be amended before the trigger fires. Chase types cannot be changed. The server also prevents switching the original chase value between direct best-price tracking (`0`) and distance mode (`>0`), and allows a maximum amendment only when the original request enabled one.

The same current Place/List/History contracts now expose smart iceberg orders:

```csharp
var smartIceberg = await api.Algo.PlaceOrderAsync(
    "BTC-USDT-SWAP",
    OkxTradeMode.Cross,
    OkxTradeOrderSide.Buy,
    OkxAlgoOrderType.SmartIceberg,
    size: 100m,
    sizeLimit: 5m,
    priceLimit: 85000m,
    limitOrderNumber: 20,
    aggressiveness: OkxAlgoSmartIcebergAggressiveness.Mid,
    smartIcebergTriggerParameters:
    [
        new()
        {
            TriggerAction = OkxAlgoSmartIcebergTriggerAction.Start,
            TriggerStrategy = OkxAlgoSmartIcebergTriggerStrategy.RSI,
            TriggerCondition = OkxAlgoSmartIcebergTriggerCondition.CrossDown,
            TimeFrame = OkxAlgoSmartIcebergTimeFrame.ThirtyMinutes,
            Threshold = 30,
            TimePeriod = 14
        }
    ]);
```

An omitted or empty `smartIcebergTriggerParameters` list starts immediately. For RSI triggers, the threshold range is 1–100 and the current fixed calculation period is 14.

Pending and historical queries also accept the one documented multi-type filter:

```csharp
var stops = await api.Algo.GetOpenOrdersAsync(
    [OkxAlgoOrderType.Conditional, OkxAlgoOrderType.OCO]);
```

No other order-type combination is valid. History requires either `algoOrderState` (`Effective`, `Canceled`, or `Failed`) or `algoId`. Both query endpoints accept only SPOT, MARGIN, SWAP, and FUTURES instrument filters.

## TWAP inputs

For [TWAP placement](https://www.okx.com/docs-v5/en/#order-book-trading-algo-trading-post-place-algo-order), supply exactly one of `priceVarianceRatio` (a fraction from 0.0001 through 0.01) or `priceSpread` (a fixed price difference, zero or greater). The price limit may be zero. Size, average size and interval in seconds must be positive. Numeric fields are sent as decimal strings.

```csharp
// Example only. 0.001 means 0.1%, sent as "pxVar": "0.001".
var twap = await api.Algo.PlaceTwapOrderAsync(
    "BTC-USDT-SWAP", OkxTradeMode.Cross, OkxTradeOrderSide.Buy,
    size: 10m, sizeLimit: 1m, priceLimit: 40000m, timeInterval: 10,
    priceVarianceRatio: 0.001m, positionSide: OkxTradePositionSide.Net);
```

**Migration:** The existing `PlaceOrderAsync` signature is unchanged. TWAP callers using `priceSpread` can keep it, with or without the legacy `OkxPriceVariance.Spread` selector. `OkxPriceVariance.Variance` has no numeric value for the wire ratio and now throws locally. Use the method above with an explicit ratio; the wrapper does not infer one.

## Place and amend acknowledgements

Pass attached orders and trigger-to-chase settings directly to `PlaceOrderAsync` or `AmendOrderAsync`. The client reads each sequence once and copies each row before advancing the iterator. The same applies to Smart Iceberg start triggers on placement. Validation and signing use those copies. Null rows are rejected before sending. If an iterator reuses a mutable object, calling `ToList()` on it yourself before passing it to the client can already lose earlier values.

Supply a positive size or, for eligible conditional/OCO full-close market TP/SL orders, `closeFraction: 1m` without size. Explicit net position side requires `reduceOnly: true` for full close. OKX checks product and account eligibility. Amend needs an instrument, a positive exchange ID or nonblank client ID, and a change. `algoId` is sent as a string. `newSize` must be positive when provided; zero TP/SL deletion and market price `-1` are not sizes.

[Place](https://www.okx.com/docs-v5/en/#order-book-trading-algo-trading-post-place-algo-order) and [Amend](https://www.okx.com/docs-v5/en/#order-book-trading-algo-trading-post-amend-algo-order) require zero `code`, exactly one row with zero `sCode` and a nonblank, nonzero string `algoId`. Placement preserves the exchange ID as text even outside the Int64 range. The expected client field is `algoClOrdId`, not deprecated `clOrdId`. Amend gives `algoId` priority over `algoClOrdId` and checks `reqId` independently when supplied.

A rejection can omit IDs. An inconsistent or incomplete reply fails the call even if a readable row is retained in `Data`. Reconcile with the exchange before retrying; the client does not resubmit.

## Cancel algo orders

[`CancelOrderAsync` and `CancelOrdersAsync`](https://www.okx.com/docs-v5/en/#order-book-trading-algo-trading-post-cancel-algo-order) use the same signed `POST /api/v5/trade/cancel-algos` array. Send 1–10 unfilled orders. For each, supply `InstrumentId` and at least one of `AlgoOrderId` or [`AlgoClientOrderId`](https://www.okx.com/docs-v5/log_en/#2025-09-26). Both IDs are strings on the wire. OKX gives `algoId` priority when both are present. For a client ID alone, use a one-item batch.

**Compatibility:** Leave an unused ID null, not blank. Missing targets, blank identifiers, null entries and invalid batch sizes are rejected before sending. The client reads the source once, copies each row before advancing the iterator, and never splits or replays a batch.

The [OKX limit](https://www.okx.com/docs-v5/en/#order-book-trading-algo-trading-post-cancel-algo-order) is 20 **orders** per two seconds per user and instrument, or per user and option family. The local guard groups [option contract names](https://www.okx.com/en-gb/help/i-okx-options-introduction) by the prefix before expiry, strike and C/P, keeping USD and USD_UM separate. A mixed batch reserves all scopes together. Pending calls count through completion and for two seconds afterwards. `RateLimitingBehavior.Wait` waits with cancellation support; `Fail` returns a local `ClientRateLimitError` before submission. The guard uses `RateLimiterEnabled` and is scoped to one `OkxRestApiOptions` instance. Coordinate other clients and keys for the same user separately. Existing HTTP limits still apply.

Check both the call and every returned row:

- One cancellation with a rejected `sCode` fails the call and retains the rejection. For a multi-order batch, `Success=true` means a complete code-zero response, not that every item succeeded. Check `ErrorCode` and `ErrorMessage` for each item. Aggregate failures 1 and 2 retain readable rows.
- Each accepted item needs a nonblank string `algoId`. Missing or extra rows, invalid codes and inconsistent exchange IDs fail the check. Row order is not assumed. Rejections can lack IDs. A client-only request cannot be fully correlated from this response: OKX deprecates the response fields `algoClOrdId`, `clOrdId` and `tag`, exposed as `ClientAlgoOrderId`, `ClientOrderId` and `Tag`.
- Inspect `Data` even on failure. A partial response does not establish which orders remain open. Confirm the final state with [algo order details](https://www.okx.com/docs-v5/en/#order-book-trading-algo-trading-get-algo-order-details) or [algo order updates](https://www.okx.com/docs-v5/en/#order-book-trading-algo-trading-ws-algo-orders-channel) before considering another cancellation.

## Method Catalog

- `PlaceOrderAsync`
- [PlaceTwapOrderAsync](#twap-inputs)
- `CancelOrderAsync`
- `CancelOrdersAsync`
- `AmendOrderAsync`
- `GetOrderAsync`
- `GetOpenOrdersAsync`
- `GetOrderHistoryAsync`

## Tips

- Keep algo order identifiers and client identifiers in your own storage; they matter for cancel and amend flows.
- If you need regular limit or market orders, use `api.Trade` instead of `api.Algo`.
- `advanceOrdType=chase` is currently limited by OKX to FUTURES and SWAP. The Place endpoint accepts only `instId`, not `instType`, so the client cannot prove the product type locally; OKX performs that check.
- The REST details/list/history endpoints and `orders-algo` WebSocket channel share `OkxAlgoOrder`, including `AdvancedChaseParameters`, `SubAlgoIdList`, smart iceberg fields, WebSocket amendment metadata, and the current order tag.

Official contracts: [Place algo order](https://www.okx.com/docs-v5/en/#order-book-trading-algo-trading-post-place-algo-order), [Amend algo order](https://www.okx.com/docs-v5/en/#order-book-trading-algo-trading-post-amend-algo-order), [Algo order details](https://www.okx.com/docs-v5/en/#order-book-trading-algo-trading-get-algo-order-details), [Algo order list](https://www.okx.com/docs-v5/en/#order-book-trading-algo-trading-get-algo-order-list), [Algo order history](https://www.okx.com/docs-v5/en/#order-book-trading-algo-trading-get-algo-order-history), and [Algo orders channel](https://www.okx.com/docs-v5/en/#order-book-trading-algo-trading-ws-algo-orders-channel).


