# Signal Bot

[Docs Home](../index.md) | [REST Reference](./index.md) | [Recurring Buy](./recurring-buy.md) | [Copy Trading](./copy-trading.md)

Official OKX docs: [Order Book Trading](https://www.okx.com/docs-v5/en/#order-book-trading)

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
- `CancelSubOrderAsync`
- `GetSubOrdersAsync`
- `GetEventHistoryAsync`

## Instrument lists and cancellation

For [Create signal bot](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading-post-create-signal-bot), the OKX example uses a JSON array for `instIds` while the table says comma-separated string. The wrapper keeps the example's array format, also specified for [Set instruments](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading-post-set-instruments). This choice has not been verified against a live account.

[Cancel signal bots](https://www.okx.com/docs-v5/en/#order-book-trading-signal-bot-trading-post-cancel-signal-bots) takes 1–10 distinct positive IDs. `CancelSignalBotsAsync` sends a root JSON array of objects with string `algoId` values. Check both `Success` and `Data`: a failed batch can still contain confirmed IDs in **response order**. Missing, duplicate, foreign or rejected results do not confirm a target. Reconcile unresolved bots before retrying; the wrapper does not replay the request.

## Tips

- `CreateSignalAsync` and `CreateChannelAsync` are aliases around the same concept; use the name that best matches your codebase.
- Signal bot endpoints are strategy endpoints, not plain spot or derivatives order endpoints.


