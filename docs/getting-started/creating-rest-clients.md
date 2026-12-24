# Creating REST Clients

[Docs Home](../index.md) | [Installation](./installation.md) | [Authentication](./authentication.md) | [REST Reference](../reference/index.md)

## Default Client

The simplest constructor is parameterless:

```csharp
var api = new OkxRestApiClient();
```

This is usually enough for public endpoints.

The default global REST base address is OKX's dedicated `https://openapi.okx.com` domain. The older `https://www.okx.com` REST address remains supported by OKX and can still be selected explicitly through `BaseAddress`. This change does not affect WebSocket or regional domains.

## Create with Options

Use `OkxRestApiOptions` when you want to control client behavior up front:

```csharp
var options = new OkxRestApiOptions
{
    AutoTimestamp = true,
    AutoTimestampInterval = TimeSpan.FromHours(1),
    SignPublicRequests = false,
    DemoTradingService = false,
};

var api = new OkxRestApiClient(options);
```

## Create with Credentials

You can pass credentials at construction time:

```csharp
var credentials = new OkxApiCredentials(
    "YOUR-API-KEY",
    "YOUR-API-SECRET",
    "YOUR-API-PASSPHRASE");

var options = new OkxRestApiOptions(credentials);
var api = new OkxRestApiClient(options);
```

Or you can set them later:

```csharp
var api = new OkxRestApiClient();
api.SetApiCredentials("YOUR-API-KEY", "YOUR-API-SECRET", "YOUR-API-PASSPHRASE");
```

## Demo Trading

To point the REST client at OKX demo endpoints:

```csharp
var options = new OkxRestApiOptions
{
    DemoTradingService = true
};

var api = new OkxRestApiClient(options);
```

Setting `DemoTradingService = true` keeps the dedicated global REST domain and adds OKX's simulated-trading request header. Demo WebSocket clients continue to use their existing `wspap.okx.com` domains.

## Custom REST Domain

Override `BaseAddress` when OKX requires a regional domain for your account or when retaining the supported `www.okx.com` REST address:

```csharp
var options = new OkxRestApiOptions
{
    BaseAddress = "https://www.okx.com"
};

var api = new OkxRestApiClient(options);
```

Set `DemoTradingService` before a custom `BaseAddress`, because changing the demo flag intentionally resets the REST domain.

## Public Request Signing

Some OKX endpoints are technically in public sections but may support or require signed requests in specific scenarios. The client exposes:

```csharp
var options = new OkxRestApiOptions
{
    SignPublicRequests = true
};
```

In practice, most users should leave this at the default `false` and only opt in when they explicitly need signed public calls.

## Request-Model Overloads

Many filter-heavy methods now support two styles:

1. positional parameters for short calls
2. typed request models for long or evolving requests

For example:

```csharp
var orders1 = await api.Trade.GetOpenOrdersAsync(
    instrumentType: OkxInstrumentType.Swap,
    instrumentFamily: "BTC-USDT");

var orders2 = await api.Trade.GetOpenOrdersAsync(new OkxTradeOpenOrdersRequest
{
    InstrumentType = OkxInstrumentType.Swap,
    InstrumentFamily = "BTC-USDT"
});
```

Both styles are supported. The typed request form is usually easier to maintain when a method takes many optional filters.

## REST collection inputs

Pass a finite sequence for each request. A single-use iterator is supported for Grid and DCA triggers, recurring buys and price ranges, Signal Bot instruments and cancellations, Easy Convert and both one-click repayments, simulated positions and assets, collateral currencies, On-chain Earn investments, and RFQ/quote legs, allocations and batch cancellations.

These methods capture the values once before the SDK serializes and signs the request. Array order is preserved. Omit an optional array with `null`; an explicitly supplied empty array is not the same as omission. Required arrays cannot be empty. Invalid inputs can throw before sending; oversized lists are never split or truncated automatically.

Do not mutate inputs while a call is pending. Collection capture can happen after local throttling, while cancellation IDs and [Trade batch inputs](../reference/trade.md#batch-order-inputs) are captured earlier. Use a fresh source for another call and reconcile uncertain outcomes before retrying.

## Result Pattern

Calls return `RestCallResult<T>`:

```csharp
var result = await api.Public.GetServerTimeAsync();

if (!result.Success)
{
    Console.WriteLine($"Request failed (code: {result.Error?.Code})");
    return;
}

Console.WriteLine(result.Data);
```

### Confirmation and Boolean results

REST responses and correlated trading commands require an explicit success code (`"0"` or integer `0`). Missing, null, padded, fractional and Boolean codes do not imply success. Direct deserialization of `OkxRestApiResponse<T>` now also requires a valid code. This does not impose a code on WebSocket pushes or subscription acknowledgements.

- The shape of `data` depends on the endpoint. An empty array can be valid for [activation](https://www.okx.com/docs-v5/en/#trading-account-rest-api-activate-feature), [staking](https://www.okx.com/docs-v5/en/#financial-product-eth-staking-post-purchase) or list queries.
- [Trade mass cancel](../reference/trade.md#operational-controls), [Spread mass cancel](https://www.okx.com/docs-v5/en/#spread-trading-rest-api-cancel-all-orders), [MMP reset](https://www.okx.com/docs-v5/en/#trading-account-rest-api-reset-mmp-status), [quote product settings](https://www.okx.com/docs-v5/en/#block-trading-rest-api-set-quote-products) and [copy settings](../reference/copy-trading.md) require one Boolean `result: true` for confirmation. Explicit `false` is preserved with `Success=false`; missing or malformed data is not an implicit `false`. [Travel Rule](../reference/funding.md#travel-rule-deposits) also requires a true Boolean and returns no confirmation object on failure.
- [Invitee relation](../reference/affiliate.md) can legitimately return `false`. [Automatic borrowing and repayment](../reference/account.md#margin-borrow-and-collateral) return the actual state. Do not infer success from a non-null payload alone.

An unconfirmed action may have reached OKX. Inspect any [partial order results](../reference/trade.md#order-acknowledgements-and-partial-failure) and reconcile state before retrying. Keep `RawResponse` off by default. Avoid logging complete results or errors; see [REST error bodies](./authentication.md#rest-error-bodies).

## Related Pages

- [Authentication and Public vs Private Requests](./authentication.md)
- [WebSocket Quick Start](./websocket-client.md)
- [REST Client Reference](../reference/index.md)


