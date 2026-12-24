# DCA

[Docs Home](../index.md) | [REST Reference](./index.md) | [Grid](./grid.md) | [Recurring Buy](./recurring-buy.md)

Official OKX docs: [Order Book Trading](https://www.okx.com/docs-v5/en/#order-book-trading)

## Overview

`api.DCA` manages dollar-cost averaging strategies exposed by OKX.

All `DCA` methods are private and require credentials.

## Command acknowledgements

All eight commands linked below require zero `code`, one row with zero `sCode` and a positive `algoId` string representable as `long`. Creation checks `algoClOrdId` when supplied; every change to an existing bot checks the submitted `algoId`. Rejections may lack an ID. Missing, extra or mismatched rows fail the call. A readable row in `Data` is not proof of success.

Check the bot and its transactions before retrying an unconfirmed operation, particularly a manual buy or margin change. No automatic replay. Read-only queries retain their empty-result behavior.

## Example Calls

```csharp
var type = OkxDcaAlgoOrderType.ContractDca;
var open = await api.DCA.GetOpenOrdersAsync(type);
var details = await api.DCA.GetPositionDetailsAsync(123456789, type);
var cycles = await api.DCA.GetCyclesAsync(123456789, type);
```

## Method Catalog

### Strategy Lifecycle

- [PlaceOrderAsync](https://www.okx.com/docs-v5/en/#order-book-trading-dca-trading-post-place-dca-algo-order)
- [AmendOrderAsync](https://www.okx.com/docs-v5/en/#order-book-trading-dca-trading-post-amend-spot-dca-basic-param)
- [StopOrderAsync](https://www.okx.com/docs-v5/en/#order-book-trading-dca-trading-post-stop-dca-algo-order)
- `GetOrderAsync`
- `GetOpenOrdersAsync`
- `GetOrderHistoryAsync`
- `GetSubOrdersAsync`

### Strategy Operations

- [ManualBuyAsync](https://www.okx.com/docs-v5/en/#order-book-trading-dca-trading-post-add-investment) accepts the optional order type (limit or market) and quote currency only for spot DCA. Omit both for contract DCA.
- [AmendReinvestmentAsync](https://www.okx.com/docs-v5/en/#order-book-trading-dca-trading-post-amend-dca-reinvestment)
- [AmendTakeProfitAsync](https://www.okx.com/docs-v5/en/#order-book-trading-dca-trading-post-amend-dca-take-profit-settings)
- `GetPositionDetailsAsync`
- `GetCyclesAsync`
- [AddMarginAsync](https://www.okx.com/docs-v5/en/#order-book-trading-dca-trading-post-add-dca-margin)
- [ReduceMarginAsync](https://www.okx.com/docs-v5/en/#order-book-trading-dca-trading-post-reduce-dca-margin)

## Request-Model Overloads

The following `DCA` methods have typed request-model overloads alongside their longer positional signatures:

- `PlaceOrderAsync(OkxDcaCreateOrderRequest)`
- `AmendOrderAsync(OkxDcaAmendOrderRequest)`

## Request-Model Examples

```csharp
var place = await api.DCA.PlaceOrderAsync(new OkxDcaCreateOrderRequest
{
    InstrumentId = "BTC-USDT",
    AlgoOrderType = OkxDcaAlgoOrderType.SpotDca,
    InitialOrderAmount = 25m,
    MaximumSafetyOrders = 3,
    TakeProfitTarget = 0.05m,
    TriggerParameters =
    [
        new OkxDcaTriggerParametersRequest
        {
            TriggerAction = OkxDcaTriggerAction.Start,
            TriggerStrategy = OkxDcaTriggerStrategy.Instant
        }
    ]
});

var amend = await api.DCA.AmendOrderAsync(new OkxDcaAmendOrderRequest
{
    AlgoOrderId = 123456789,
    PriceStepRatio = 0.01m,
    PriceStepMultiplier = 1.2m,
    VolumeMultiplier = 1.1m,
    TakeProfitTarget = 0.05m,
    StopLossTarget = 0.03m,
    InitialOrderAmount = 25m,
    SafetyOrderAmount = 15m,
    MaximumSafetyOrders = 3,
    ReserveFunds = true,
    TriggerParameters =
    [
        new OkxDcaTriggerParametersRequest
        {
            TriggerAction = OkxDcaTriggerAction.Start,
            TriggerStrategy = OkxDcaTriggerStrategy.Instant
        }
    ]
});
```

## Tips

- DCA strategies are account-changing operations; do not treat examples as safe read-only calls.
- Use the typed request models for production code because DCA payloads evolve frequently.


