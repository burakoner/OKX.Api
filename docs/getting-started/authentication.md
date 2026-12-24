# Authentication and Public vs Private Requests

[Docs Home](../index.md) | [Installation](./installation.md) | [Creating REST Clients](./creating-rest-clients.md) | [REST Reference](../reference/index.md)

## Credentials

Private OKX endpoints require:

- API key
- API secret
- API passphrase

The library models them with `OkxApiCredentials`:

```csharp
var credentials = new OkxApiCredentials(
    "YOUR-API-KEY",
    "YOUR-API-SECRET",
    "YOUR-API-PASSPHRASE");
```

## Set Credentials on a REST Client

```csharp
var api = new OkxRestApiClient();
api.SetApiCredentials(credentials);
```

Or:

```csharp
var api = new OkxRestApiClient();
api.SetApiCredentials("YOUR-API-KEY", "YOUR-API-SECRET", "YOUR-API-PASSPHRASE");
```

## Public Requests

Public requests do not need credentials:

```csharp
var api = new OkxRestApiClient();

var instruments = await api.Public.GetInstrumentsAsync(OkxInstrumentType.Spot);
var serverTime = await api.Public.GetServerTimeAsync();
var statistics = await api.Rubik.GetSupportCoinAsync();
```

Typical public sections:

- `api.Public`
- many `api.Rubik` methods
- the public read-only surface inside `api.Spread` and `api.Block`

## Private Requests

For [signed REST calls](https://www.okx.com/docs-v5/en/#overview-rest-authentication), the client uses UTC timestamps with millisecond precision and signs the HTTP method, path with query and exact body after the timestamp. Keep the host clock synchronized.

Private requests require credentials:

```csharp
var api = new OkxRestApiClient();
api.SetApiCredentials("YOUR-API-KEY", "YOUR-API-SECRET", "YOUR-API-PASSPHRASE");

var balances = await api.Account.GetBalancesAsync();
var placeOrder = await api.Trade.PlaceOrderAsync(
    "BTC-USDT",
    OkxTradeMode.Cash,
    OkxTradeOrderSide.Buy,
    OkxTradePositionSide.Net,
    OkxTradeOrderType.MarketOrder,
    0.01m);
```

Typical private sections:

- `api.Account`
- `api.Trade`
- `api.Algo`
- `api.Grid`
- `api.DCA`
- `api.SignalBot`
- `api.RecurringBuy`
- `api.CopyTrading`
- `api.Funding`
- `api.SubAccount`
- most of `api.Financial`

## Mixed Sections

Some section clients contain both public and private methods.

Examples:

- `api.Public` contains public market data plus a few calls that can also be signed
- `api.Block` contains private RFQ/quote management and public block trade data
- `api.Spread` contains both private trading methods and public market data

When in doubt, check the section reference page and the matching official OKX docs link on that page.

## Demo Trading

Demo trading is controlled through the options object:

```csharp
var options = new OkxRestApiOptions
{
    DemoTradingService = true
};

var api = new OkxRestApiClient(options);
api.SetApiCredentials("YOUR-API-KEY", "YOUR-API-SECRET", "YOUR-API-PASSPHRASE");
```

## REST logging

The REST client no longer forwards raw ApiSharp logs. For public and private calls, including `SignPublicRequests`, the configured logger receives only the client type, HTTP method, status, elapsed time and numeric error code when available. The summary is Debug for a normal SDK result and Warning for an SDK error. It describes transport and parsing, **not order acceptance**. Check the returned result and any per-item outcomes. [Travel Rule deposit calls](../reference/funding.md#travel-rule-deposits) emit no summary.

Never log complete call results or error objects. Request headers can include the API key, passphrase and signature. URLs, request bodies, parsed data, server messages and exceptions may contain private data. The client cannot control application logs or external network tracing. See [WebSocket logging](./websocket-client.md#websocket-logging) and [OWASP's guidance on data to exclude](https://cheatsheetseries.owasp.org/cheatsheets/Logging_Cheat_Sheet.html#data-to-exclude).

If earlier builds ran with verbose logging, check retained logs and downstream collectors under restricted access. If credentials were exposed, [revoke and replace the affected key](https://cheatsheetseries.owasp.org/cheatsheets/Secrets_Management_Cheat_Sheet.html) and follow your incident response process. Updating the client does not clean up old logs.

### REST error bodies

`OkxRestApiOptions.RawResponse` defaults to `false`. For REST results with a `Raw` property, this suppresses the response body there on HTTP failures as well as successes. Set it to `true` only when you need the original response for controlled diagnostics. This option does not remove request metadata or parsed results.

With either setting, the client no longer uses the full response as a substitute for a missing error message. Invalid JSON and model mismatches return a generic `DeserializeError` without parser input in `Error.Data`; non-JSON HTTP failures use the HTTP status instead of the body. This changes diagnostics for callers that parsed exception text. Use HTTP status, [OKX error codes](https://www.okx.com/docs-v5/en/#error-code-rest-api) and documented item results instead.

Actual OKX messages (`msg`, `sMsg`) and string `subCode` values can still be returned, including a sub-code in `Error.Data`. Treat them as untrusted and potentially sensitive. A failed call can still have [partial order results](../reference/trade.md#order-acknowledgements-and-partial-failure); reconcile before resubmission. Earlier versions could return response content in `Raw`, `Error.Message` or `Error.Data` even with raw responses disabled. Check whether your application stored those fields.

## Security Notes

- never commit real API keys, secrets, or passphrases
- keep live and demo credentials separate
- treat any order-placement sample as a real trading action unless you are explicitly using demo endpoints

## Related Pages

- [Creating REST Clients](./creating-rest-clients.md)
- [WebSocket Quick Start](./websocket-client.md)
- [REST Client Reference](../reference/index.md)


