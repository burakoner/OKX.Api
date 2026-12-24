# Signal Bot

[Docs Home](../index.md) | [REST Reference](./index.md) | [Recurring Buy](./recurring-buy.md) | [Copy Trading](./copy-trading.md)

Official OKX docs: [Signal bot trading](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading)

## Overview

`api.SignalBot` covers signal channels, signal bot orders, positions, and sub-orders.

All `SignalBot` methods are private and require credentials.

## Example Calls

```csharp
var channel = await api.SignalBot.CreateSignalAsync("trend-following", "channel for automated signals");
var channels = await api.SignalBot.GetSignalsAsync(OkxSignalBotSourceType.FreeSignal);
var order = await api.SignalBot.GetSignalBotOrderAsync(123456789);
var active = await api.SignalBot.GetActiveSignalBotOrdersAsync(123456789);
var positions = await api.SignalBot.GetPositionsAsync(123456789);
```

## Method Catalog

### Channels and Signal Definitions

- `CreateSignalAsync`
- `CreateChannelAsync`
- `GetSignalsAsync`
- `GetChannelsAsync`

### Signal Bot Orders

- `CreateSignalBotAsync`
- `CancelSignalBotsAsync`
- `AdjustMarginBalanceAsync`
- `AmendTPSLAsync`
- `SetInstrumentsAsync`
- `GetSignalBotOrderAsync`
- `GetActiveSignalBotOrdersAsync`
- `GetSignalBotHistoryAsync`

### Positions and Sub Orders

- `GetPositionsAsync`
- `GetPositionHistoryAsync`
- `ClosePositionAsync`
- `PlaceSubOrderAsync`
- `PlaceSubOrderWithExpiryAsync`
- `CancelSubOrderAsync`
- `CancelSubOrderBySignalIdAsync`
- `GetSubOrdersAsync`
- `GetSubOrdersBySignalIdAsync`
- `GetSignalBotEventsAsync`
- `GetEventHistoryAsync` (legacy return type)

## Command acknowledgements

Check `Success` first. An accepted command does not prove a fill or final cancellation. For ambiguous outcomes, reconcile the bot and its sub-orders before retrying. The wrapper does not replay commands.

- [Create signal](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading-post-create-signal) (both aliases): one positive channel ID and a nonblank token. The description uses the table's `signalChanDesc`, not the sample's `signalDesc`. Keep tokens, alert messages and opt-in raw responses private. The channel and event records exclude sensitive payloads from `ToString()`, not from JSON serialization.
- [Create bot](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading-post-create-signal-bot): one new `algoId` and successful `sCode`. A channel ID is not a bot ID. See batch stops below.
- [Margin](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading-post-adjust-margin-balance), [TP/SL](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading-post-amend-tpsl), [instrument changes](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading-post-set-instruments) and [market close](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading-post-close-position) must return one matching `algoId`. No item status is required; if present it must be valid and successful. For compatibility the return type remains a list.
- [Place sub-order](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading-post-place-sub-order): a successful envelope with `data: []` is valid. No ID is inferred. A nonempty result requires one successful item. Missing data, conflicting IDs and rejected items are not confirmations.
- [Cancel sub-order](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading-post-cancel-sub-order): match the exact `signalOrdId` and require successful `sCode`. Confirm the resulting state using [sub-orders](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading-get-signal-bot-sub-orders). Do not use the exchange order ID as the signal order ID.

## Sub-order lifecycle

`PlaceSubOrderAsync` requires positive contract size. Supply a positive price for limit orders and `null` for market orders. `PlaceSubOrderWithExpiryAsync` adds an absolute Unix-millisecond [expTime header](https://www.okx.com/docs-v5/en/#overview-transaction-timeouts-rest-api); there is no default deadline. The existing broker tag is retained even though it is absent from the sub-order request table.

`GetSignalBotEventsAsync` reads [events](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading-get-signal-bot-event-history) as `OkxSignalBotEvent`, including alert, status, timestamps and triggered client IDs. Use it instead of the legacy `GetEventHistoryAsync` sub-order projection. Each triggered `ClientOrderId` corresponds to `OkxSignalBotSuborder.SignalOrderId` (`clOrdId`), **not** `SuborderId` (`ordId`). Preserve case, prefixes and leading zeros.

```csharp
var events = await api.SignalBot.GetSignalBotEventsAsync(algoId);
if (events.Success)
{
    foreach (var trigger in events.Data.SelectMany(e => e.TriggeredOrders))
    {
        var orders = await api.SignalBot.GetSubOrdersBySignalIdAsync(algoId, trigger.ClientOrderId);
        // Check Success and the matching row's state before deciding what to do.
    }
}
```

Use `CancelSubOrderBySignalIdAsync` for text IDs. Existing numeric calls still work. `GetSubOrdersAsync` requires a state, signal order ID or legacy type. State takes precedence over an ID. The filter uses `cancelled`; the response also accepts `canceled`. The request table still lists the soon-to-be-deprecated `clOrdId` alongside `signalOrdId`; use the documented `signalOrdId` lookup. Empty lists are valid.

## Inputs and migration

Invalid combinations can now throw locally. Supply a nonblank instrument for market close, placement and cancellation. `SetInstrumentsAsync` requires a nonempty list unless you explicitly select all instruments. With `includeAll: true`, OKX ignores the list and includes all USDT-margined contracts.

The English margin table requires `amt` but mentions a percentage without defining a parameter. The [Chinese table](https://www.okx.com/docs-v5/zh/#order-book-trading-signal-bot-trading-post-adjust-margin-balance) and both examples use an amount. The client only sends a positive amount. Leave `allowReinvest` unset unless eligible: enabling it can change subsequent order sizes.

Bot creation uses nested settings objects, a boolean `allowMultipleEntry`, and a string entry ratio as in the example and [bot details](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading-get-signal-bot-order-details), despite inconsistent table types. A supplied entry model retains its explicit boolean (default C# value: false); omit the model to leave OKX defaults alone. Entry amount applies to types 2/3, ratio to 4/5; the separate price offset is limit-only. Use `pnl` or `price` via the trigger enum, not the creation sample's numeric code. Empty optional percentages are omitted, not treated as a request to cancel protection.

## Instrument lists and cancellation

For [Create signal bot](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading-post-create-signal-bot), the OKX example uses a JSON array for `instIds` while the table says comma-separated string. The wrapper keeps the example's array format, also specified for [Set instruments](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading-post-set-instruments). This choice has not been verified against a live account.

[Cancel signal bots](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading-post-cancel-signal-bots) takes 1–10 distinct positive IDs. `CancelSignalBotsAsync` sends a root JSON array of objects with string `algoId` values. Check both `Success` and `Data`: a failed batch can still contain confirmed IDs in **response order**. Missing, duplicate, foreign or rejected results do not confirm a target. Reconcile unresolved bots before retrying; the wrapper does not replay the request.

## Tips

- `CreateSignalAsync` and `CreateChannelAsync` are aliases around the same concept; use the name that best matches your codebase.
- Signal bot endpoints are strategy endpoints, not plain spot or derivatives order endpoints.


