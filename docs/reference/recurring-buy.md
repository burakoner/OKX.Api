# Recurring Buy

[Docs Home](../index.md) | [REST Reference](./index.md) | [DCA](./dca.md) | [Signal Bot](./signal-bot.md)

Official OKX docs: [Recurring Buy](https://www.okx.com/docs-v5/en/#order-book-trading-recurring-buy)

## Overview

`api.RecurringBuy` manages recurring buy strategies.

All `RecurringBuy` methods are private and require credentials.

## Placement and scheduling

The existing positional overload is unchanged. It omits `source` and `recurringTimeType`, leaving OKX's trading account and custom-time defaults in effect. The request model also supports ordered `SourceCodes` (`"1"` trading, `"2"` funding, `"3"` Simple Earn) and `RecurringTimeType`. Choose sources deliberately. `Immediate` can trigger an investment on placement.

```csharp
// Example only: creates a strategy. Check your account and amounts before submitting.
var place = await api.RecurringBuy.PlaceOrderAsync(new OkxRecurringBuyPlaceOrderRequest
{
    StrategyName = "Monthly BTC",
    RecurringList = [new() { Currency = "BTC", Ratio = "1" }],
    Period = OkxRecurringBuyPeriod.Monthly,
    RecurringDay = 1, RecurringTime = 8, TimeZone = "0",
    Amount = 100m, InvestmentCurrency = "USDT", TradeMode = OkxTradeMode.Cash,
    SourceCodes = ["1"], RecurringTimeType = OkxRecurringBuyTimeType.Custom
});

var open = await api.RecurringBuy.GetOpenOrdersAsync();
var history = await api.RecurringBuy.GetOrderHistoryAsync();
var order = await api.RecurringBuy.GetOrderAsync(123456789);
```

Use an integer UTC offset from `"-12"` to `"14"`, not a time zone name. Placement requires an hour (0–23); monthly and weekly schedules require day 1–28 and 1–7 respectively. Hourly schedules require an interval of 1, 4, 8 or 12 hours. For a time amendment, an immediate trigger may omit the day and time; an hourly interval is still required. Strategy names have a 40-character limit. Placement accepts USDT or USDC and Cash or Cross mode.

## Command acknowledgements

Check `Success` before treating a command as acknowledged. A single command requires zero `code`, exactly one row, zero `sCode` and a positive `algoId` string representable as a `long`. Placement checks any submitted client ID (case-sensitive); changes check the submitted strategy ID. A rejected row can have `OrderId == 0` when OKX supplies no ID. `Tag` is returned on placement and deprecated on Stop.

The time amendment example lacks the ID listed in its response table; the Stop example uses different IDs in the request and response. The wrapper treats a missing or mismatched success ID as **unconfirmed**. Check [strategy details](https://www.okx.com/docs-v5/en/#order-book-trading-recurring-buy-get-recurring-buy-order-details) and [sub-orders](https://www.okx.com/docs-v5/en/#order-book-trading-recurring-buy-get-recurring-buy-sub-orders) before retrying, especially for additional investments. No automatic retry.

Both stop methods send a root array, even for one ID. `StopOrdersAsync(ids)` accepts 1–10 distinct positive IDs, without splitting. It requires every stop to be acknowledged. On partial, inconsistent or malformed replies, inspect `Data` for readable rows in **response order**. Match by ID, not position; do not treat duplicate or unrelated rows as confirmation. Check the final strategy state separately.

## Method Catalog

- [PlaceOrderAsync](https://www.okx.com/docs-v5/en/#order-book-trading-recurring-buy-post-place-recurring-buy-order)
- [AmendOrderAsync](https://www.okx.com/docs-v5/en/#order-book-trading-recurring-buy-post-amend-recurring-buy-order) changes the name.
- [StopOrderAsync and StopOrdersAsync](https://www.okx.com/docs-v5/en/#order-book-trading-recurring-buy-post-stop-recurring-buy-order)
- [AmendRecurringTimeAsync](https://www.okx.com/docs-v5/en/#order-book-trading-recurring-buy-post-amend-recurring-buy-time)
- [AmendRecurringAmountAsync](https://www.okx.com/docs-v5/en/#order-book-trading-recurring-buy-post-amend-recurring-buy-amount) changes the amount per cycle.
- [AddInvestmentAsync](https://www.okx.com/docs-v5/en/#order-book-trading-recurring-buy-post-add-investment) adds funds in the original investment currency.
- [PauseAsync](https://www.okx.com/docs-v5/en/#order-book-trading-recurring-buy-post-pause-recurring-buy)
- [RestartAsync](https://www.okx.com/docs-v5/en/#order-book-trading-recurring-buy-post-restart-recurring-buy)
- [AmendPriceRangeAsync](https://www.okx.com/docs-v5/en/#order-book-trading-recurring-buy-post-amend-price-range)
- `GetOpenOrdersAsync`
- `GetOrderHistoryAsync`
- `GetOrderAsync`
- `GetSubOrdersAsync`

## Price limits

For [placement](https://www.okx.com/docs-v5/en/#order-book-trading-recurring-buy-post-place-recurring-buy-order), set `OkxRecurringBuyItem.MinimumPrice` and `MaximumPrice` per currency. A null value omits that limit; an empty string explicitly means no limit. For [amendments](https://www.okx.com/docs-v5/en/#order-book-trading-recurring-buy-post-amend-price-range), both price fields are sent.

## Tips

- Recurring buy methods operate on strategy IDs (`algoOrderId`) rather than ordinary order IDs.
- The matching WebSocket private order-updates flow is documented in the examples project and uses authenticated business sockets.


