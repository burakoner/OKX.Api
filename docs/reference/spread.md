# Spread Trading

[Docs Home](../index.md) | [REST Reference](./index.md) | [Block](./block.md) | [Trade](./trade.md)

Official OKX docs: [Spread Trading](https://www.okx.com/docs-v5/en/#spread-trading)

## Overview

`api.Spread` combines private spread order management with public spread market data.

It is a mixed section:

- order management requires credentials
- order book, ticker, trade, and candle reads are public

## Single-order acknowledgements

Place requires a positive size. Amend and Cancel require a positive order ID or nonblank client ID. Omit unused fields. Amend needs a new total quantity or price. WS quantities use plain positive decimal strings, e.g. `"0.05"`. A spread price can be negative; quantity checks do not apply to prices. These are local checks on both transports, not tick-size or minimum-notional checks.

REST [Place](https://www.okx.com/docs-v5/en/#spread-trading-rest-api-place-order), [Amend](https://www.okx.com/docs-v5/en/#spread-trading-rest-api-amend-order) and [Cancel](https://www.okx.com/docs-v5/en/#spread-trading-rest-api-cancel-order) and their WebSocket counterparts ([Place](https://www.okx.com/docs-v5/en/#spread-trading-websocket-trade-api-ws-place-order), [Amend](https://www.okx.com/docs-v5/en/#spread-trading-websocket-trade-api-ws-amend-order), [Cancel](https://www.okx.com/docs-v5/en/#spread-trading-websocket-trade-api-ws-cancel-order)) require zero `code`, one row, zero `sCode` and a positive `ordId` string representable as `long`. WS also matches the message ID and operation. WS placement now sends `px` and `sz` as strings; amendments send `ordId` as a string.

The reply must match the submitted `ordId`, otherwise the supplied `clOrdId`, and any amendment `reqId`. The WS Place example shows a blank client ID despite sending one; the field description promises an echo. A missing required echo is **unconfirmed**, not permission to repeat the order.

Check `Success` before using `Data`. Rejections can lack IDs and carry a numeric item error even under envelope code zero. A mismatched row can remain available for investigation. An accepted amendment or cancellation is not final: check the order channel or query order status before retrying. The client does not replay the command.

## Example Calls

```csharp
api.SetApiCredentials("YOUR-API-KEY", "YOUR-API-SECRET", "YOUR-API-PASSPHRASE");

var place = await api.Spread.PlaceOrderAsync(
    spreadId: "BTC-USDT_BTC-USD-SWAP",
    side: OkxTradeOrderSide.Buy,
    type: OkxSpreadOrderType.LimitOrder,
    size: 1m,
    price: 10m);

var open = await api.Spread.GetOpenOrdersAsync();
var history = await api.Spread.GetOrderHistoryAsync();
```

Public examples:

```csharp
var spreads = await api.Spread.GetSpreadsAsync();
var orderBook = await api.Spread.GetOrderBookAsync("BTC-USDT_BTC-USD-SWAP");
var ticker = await api.Spread.GetTickerAsync("BTC-USDT_BTC-USD-SWAP");
var trades = await api.Spread.GetTradesAsync("BTC-USDT_BTC-USD-SWAP");
```

## Method Catalog

### Private Trading

- `PlaceOrderAsync`
- `CancelOrderAsync`
- `CancelOrdersAsync`
- `AmendOrderAsync`
- `GetOrderAsync`
- `GetOpenOrdersAsync`
- `GetOrderHistoryAsync`
- `GetOrderArchiveAsync`
- `GetTradesAsync`
- `CancelAllAfterAsync`

### Public Spread Market Data

- `GetSpreadsAsync`
- `GetOrderBookAsync`
- `GetTickerAsync`
- `GetTradesAsync`
- `GetCandlesticksAsync`
- `GetCandlesticksHistoryAsync`

## Request-Model Overloads

The following `Spread` methods have typed request-model overloads in addition to the shorter positional signatures:

- `PlaceOrderAsync(OkxSpreadRestOrderPlaceRequest)`
- `AmendOrderAsync(OkxSpreadRestOrderAmendRequest)`
- `GetOpenOrdersAsync(OkxSpreadOrderQueryRequest)`
- `GetOrderHistoryAsync(OkxSpreadOrderQueryRequest)`
- `GetOrderArchiveAsync(OkxSpreadOrderQueryRequest)`
- `GetTradesAsync(OkxSpreadTradeQueryRequest)` for private spread trade history
- `GetSpreadsAsync(OkxSpreadInstrumentQueryRequest)`
- `GetCandlesticksAsync(OkxSpreadCandlestickRequest)`
- `GetCandlesticksHistoryAsync(OkxSpreadCandlestickRequest)`

## Request-Model Examples

```csharp
await api.Spread.PlaceOrderAsync(new OkxSpreadRestOrderPlaceRequest
{
    SpreadId = "BTC-USDT_BTC-USD-SWAP",
    Side = OkxTradeOrderSide.Buy,
    Type = OkxSpreadOrderType.LimitOrder,
    Size = 1m,
    Price = 10m,
    ClientOrderId = "spreadOrder1"
});

await api.Spread.AmendOrderAsync(new OkxSpreadRestOrderAmendRequest
{
    ClientOrderId = "spreadOrder1",
    NewPrice = 11m
});

var orderQuery = new OkxSpreadOrderQueryRequest
{
    SpreadId = "BTC-USDT_BTC-USD-SWAP",
    Limit = 50
};

var openOrders = await api.Spread.GetOpenOrdersAsync(orderQuery);
var orderHistory = await api.Spread.GetOrderHistoryAsync(orderQuery);
var orderArchive = await api.Spread.GetOrderArchiveAsync(orderQuery);

var spreadTrades = await api.Spread.GetTradesAsync(new OkxSpreadTradeQueryRequest
{
    SpreadId = "BTC-USDT_BTC-USD-SWAP",
    Limit = 50
});

var spreads = await api.Spread.GetSpreadsAsync(new OkxSpreadInstrumentQueryRequest
{
    BaseCurrency = "BTC"
});

var spreadCandles = await api.Spread.GetCandlesticksAsync(new OkxSpreadCandlestickRequest
{
    SpreadId = "BTC-USDT_BTC-USD-SWAP",
    Period = "1H",
    Limit = 100
});

var spreadCandleHistory = await api.Spread.GetCandlesticksHistoryAsync(new OkxSpreadCandlestickRequest
{
    SpreadId = "BTC-USDT_BTC-USD-SWAP",
    Period = "1H",
    Limit = 100
});
```

## Tips

- The private and public `GetTradesAsync` methods are different overload families; use the one that matches your input arguments.
- `CancelOrdersAsync` performs mass cancellation. [REST](https://www.okx.com/docs-v5/en/#spread-trading-rest-api-cancel-all-orders) and [WS](https://www.okx.com/docs-v5/en/#spread-trading-websocket-trade-api-ws-cancel-all-orders) require one true Boolean for acknowledgement. A negative result is preserved on failure. Confirm the final state separately. Omitting the spread ID targets all pending spreads.


