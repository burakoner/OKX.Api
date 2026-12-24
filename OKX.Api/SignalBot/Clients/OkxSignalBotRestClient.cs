namespace OKX.Api.SignalBot;

/// <summary>
/// OKX Rest Api Signal Trading Client
/// </summary>
public class OkxSignalBotRestClient(OkxRestApiClient root) : OkxBaseRestClient(root)
{
    // Signal actions have different reply contracts: a channel, an ID, or an empty placement receipt.
    private async Task<RestCallResult<T>> SendSignalCommandAsync<T>(string action, ParameterCollection parameters,
        CancellationToken ct, Func<JObject, T?> read, long? expiryTimestamp = null) where T : class
    {
        var result = await SendAcknowledgementRequestAsync(GetUri("api/v5/tradingBot/signal/" + action), parameters,
            ct, expiryTimestamp).ConfigureAwait(false);
        var raw = result.Raw ?? "";
        if (!result.Success) return new(result.Request, result.Response, raw, result.Error);
        var envelope = result.Data as JObject;
        var hasCode = OkxResponseCode.TryRead(envelope?["code"], out var code);
        var error = hasCode && code != 0 ? CreateServerError(code, (envelope?["msg"] as JValue)?.Value as string, null) : null;
        if (hasCode && code is not (0 or 1 or 2)) return new(result.Request, result.Response, raw, error!);

        RestCallResult<T> Unconfirmed()
        {
            const string warning = "Unconfirmed Signal Bot outcome. Reconcile before retrying.";
            return new(result.Request, result.Response, raw,
                error is null ? new ServerError(warning) : new ServerError(code, $"{error.Message} {warning}"));
        }

        if (!hasCode || envelope?["data"] is not JArray rows) return Unconfirmed();
        if (action == "sub-order" && code == 0 && rows.Count == 0)
            return new(result.Request, result.Response, default!, raw, null);
        if (rows.Count != 1 || rows[0] is not JObject row || code == 2) return Unconfirmed();

        var status = 0;
        if ((row["sCode"] != null || action is "cancel-sub-order" or "sub-order") &&
            !OkxResponseCode.TryRead(row["sCode"], out status))
            return Unconfirmed();
        // Never attribute another instrument's or bot's response to this command.
        foreach (var key in new[] { "algoId", "instId", "signalOrdId" })
        {
            if (!parameters.TryGetValue(key, out var sent) || row[key] is not { } echo) continue;
            if (status != 0 && echo is JValue { Value: null or "" }) continue;
            if (echo is not JValue { Value: string value } || !value.Equals(sent)) return Unconfirmed();
        }
        if (status != 0)
            return new(result.Request, result.Response, raw, CreateServerError(status,
                (row["sMsg"] as JValue)?.Value as string, (row["subCode"] as JValue)?.Value as string));
        if (code != 0 || read(row) is not { } item) return Unconfirmed();
        return new(result.Request, result.Response, item, raw, null);
    }

    private Task<RestCallResult<List<long>>> SendBotChangeAsync(string action, ParameterCollection parameters,
        long algoId, CancellationToken ct)
        => SendSignalCommandAsync<List<long>>(action, parameters, ct,
            row => row["algoId"] != null ? [algoId] : null);

    /// <summary>
    /// POST / Create signal
    /// </summary>
    /// <param name="name">Signal channel name</param>
    /// <param name="description">Signal channel description</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxSignalBotChannel>> CreateSignalAsync(string name, string description = "", CancellationToken ct = default)
        => CreateChannelAsync(name, description, ct);

    /// <summary>
    /// POST / Create signal
    /// </summary>
    /// <param name="name">Signal channel name</param>
    /// <param name="description">Signal channel description</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxSignalBotChannel>> CreateChannelAsync(string name, string description = "", CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Supply a signal name.", nameof(name));
        var parameters = new ParameterCollection {
            { "signalChanName", name },
        };
        if (!string.IsNullOrEmpty(description)) parameters.Add("signalChanDesc", description);
        return SendSignalCommandAsync<OkxSignalBotChannel>("create-signal", parameters, ct, row =>
        {
            if (row["signalChanId"] is not JValue { Value: string text } ||
                !long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ||
                id <= 0 || text != id.ToOkxString() ||
                row["signalChanToken"] is not JValue { Value: string token } || string.IsNullOrWhiteSpace(token))
                return null;
            return new() { SignalChannelId = id, SignalChannelToken = token };
        });
    }

    /// <summary>
    /// GET / Signals
    /// </summary>
    /// <param name="signalSourceType">Signal source type</param>
    /// <param name="signalChannelId">Signal channel id</param>
    /// <param name="after">Pagination of data to return records signalChanId earlier than the requested timestamp, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records signalChanId newer than the requested timestamp, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxSignalBotChannelInformation>>> GetSignalsAsync(
        OkxSignalBotSourceType signalSourceType,
        long? signalChannelId = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetChannelsAsync(signalSourceType, signalChannelId, after, before, limit, ct);

    /// <summary>
    /// GET / Signals
    /// </summary>
    /// <param name="signalSourceType">Signal source type</param>
    /// <param name="signalChannelId">Signal channel id</param>
    /// <param name="after">Pagination of data to return records signalChanId earlier than the requested timestamp, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records signalChanId newer than the requested timestamp, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxSignalBotChannelInformation>>> GetChannelsAsync(
        OkxSignalBotSourceType signalSourceType,
        long? signalChannelId = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddEnum("signalSourceType", signalSourceType);
        parameters.AddOptional("signalChanId", signalChannelId?.ToOkxString());
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxSignalBotChannelInformation>(GetUri("api/v5/tradingBot/signal/signals"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Create signal bot
    /// </summary>
    /// <param name="signalChannelId">Signal channel Id</param>
    /// <param name="leverage">Leverage. Only applicable to contract signal</param>
    /// <param name="amount">Investment amount</param>
    /// <param name="orderType">Sub order type 1：limit order 2：market order 9：tradingView signal</param>
    /// <param name="includeAll">Whether to include all USDT-margined contract.The default value is false. true: include false : exclude</param>
    /// <param name="instrumentIds">Instrument IDs as a JSON array. When includeAll is true OKX ignores this list.</param>
    /// <param name="ratio">Price offset ratio, calculate the limit price as a percentage offset from the best bid/ask price. Only applicable to subOrdType is limit order</param>
    /// <param name="entryParamaters">Entry setting</param>
    /// <param name="exitParamaters">Exit setting</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxSignalBotOrderId>> CreateSignalBotAsync(
        long signalChannelId,
        decimal leverage,
        decimal amount,
        OkxSignalBotOrderType orderType,
        bool includeAll = false,
        IEnumerable<string>? instrumentIds = null,
        decimal? ratio = null,
        OkxSignalBotEntryParamaters? entryParamaters = null,
        OkxSignalBotExitParamaters? exitParamaters = null,
        CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(signalChannelId, null);
        OkxOrderInput.RequirePositive(leverage, nameof(leverage));
        OkxOrderInput.RequirePositive(amount, nameof(amount));
        if (orderType is not (OkxSignalBotOrderType.LimitOrder or OkxSignalBotOrderType.MarketOrder or OkxSignalBotOrderType.TradingView))
            throw new ArgumentOutOfRangeException(nameof(orderType));
        if (ratio.HasValue && orderType != OkxSignalBotOrderType.LimitOrder)
            throw new ArgumentException("Only limit orders support a price offset.", nameof(ratio));
        var parameters = new ParameterCollection {
            { "signalChanId", signalChannelId.ToOkxString() },
            { "lever", leverage.ToOkxString() },
            { "investAmt", amount.ToOkxString() },
        };
        parameters.AddEnum("subOrdType", orderType);
        parameters.AddOptional("includeAll", includeAll);
        if (instrumentIds != null) parameters.Add("instIds", BodyArray(instrumentIds));
        parameters.AddOptional("ratio", ratio?.ToOkxString());
        if (entryParamaters != null) parameters.Add("entrySettingParam", CaptureEntry(entryParamaters));
        if (exitParamaters != null) parameters.Add("exitSettingParam", CaptureExit(exitParamaters));

        return SendOrderCommandAsync<OkxSignalBotOrderId>("api/v5/tradingBot/signal/order-algo", parameters, default, ct);
    }

    private static OkxSignalBotEntryParamaters CaptureEntry(OkxSignalBotEntryParamaters settings)
    {
        var entry = settings with { };
        if (entry.EntryType != 0 && !Enum.IsDefined(typeof(OkxSignalBotEntryType), entry.EntryType))
            throw new ArgumentOutOfRangeException(nameof(settings.EntryType));
        if (!string.IsNullOrEmpty(entry.Amount))
        {
            if (entry.EntryType is not (OkxSignalBotEntryType.FixedMargin or OkxSignalBotEntryType.Contracts))
                throw new ArgumentException("Entry amount requires fixed margin or contracts.", nameof(settings));
            OkxOrderInput.ValidateQuantity(entry.Amount, nameof(entry.Amount));
        }
        if (!string.IsNullOrEmpty(entry.Ratio))
        {
            if (entry.EntryType is not (OkxSignalBotEntryType.PercentageOfFreeMargin or OkxSignalBotEntryType.PercentageOfTheInitialInvestedMargin))
                throw new ArgumentException("Entry ratio requires a percentage entry type.", nameof(settings));
            OkxOrderInput.ValidateQuantity(entry.Ratio, nameof(entry.Ratio));
        }
        return entry;
    }

    private static OkxSignalBotExitParamaters CaptureExit(OkxSignalBotExitParamaters settings)
    {
        if (settings is null) throw new ArgumentNullException(nameof(settings));
        var exit = settings with { };
        if (!Enum.IsDefined(typeof(OkxSignalBotTriggerPrice), exit.TakeProfitStopLossTriggerPrice))
            throw new ArgumentException("Specify a price or PnL trigger.", nameof(settings));
        return exit;
    }

    /// <summary>
    /// Stop 1–10 distinct signal bots. Data contains only confirmed IDs, including on
    /// partial failure. Reconcile any unresolved targets before retrying.
    /// </summary>
    /// <param name="algoIds">Algo ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<List<long>>> CancelSignalBotsAsync(
        IEnumerable<long> algoIds,
        CancellationToken ct = default)
    {
        if (algoIds is null) throw new ArgumentNullException(nameof(algoIds));
        if (ct.IsCancellationRequested) return new(new CancellationRequestedError());
        var ids = algoIds.Take(11).ToArray();
        var pending = new HashSet<long>(ids);
        if (ids.Length is < 1 or > 10 || pending.Count != ids.Length || ids.Any(id => id <= 0))
            throw new ArgumentException("Supply 1–10 distinct positive signal bot IDs.", nameof(algoIds));

        var parameters = new ParameterCollection();
        parameters.SetBody(ids.Select(id => new { algoId = id.ToOkxString() }).ToArray());
        var result = await SendAcknowledgementRequestAsync(GetUri("api/v5/tradingBot/signal/stop-order-algo"),
            parameters, ct).ConfigureAwait(false);
        if (!result.Success) return new(result.Request, result.Response, result.Raw ?? "", result.Error);

        if (result.Data is not JObject envelope || !OkxResponseCode.TryRead(envelope["code"], out var code))
            return new(result.Request, result.Response, result.Raw ?? "", new ServerError("Unconfirmed signal bot cancellation."));

        var confirmed = new List<long>();
        var rows = envelope["data"] as JArray;
        var complete = rows?.Count == ids.Length;
        ServerError? error = code == 0 ? null : CreateServerError(code, (envelope["msg"] as JValue)?.Value as string, null);
        if (code is not (0 or 1 or 2)) return new(result.Request, result.Response, result.Raw ?? "", error);
        if (rows != null)
        {
            foreach (var row in rows)
            {
                if (row is not JObject item)
                {
                    complete = false;
                    continue;
                }
                var hasStatus = OkxResponseCode.TryRead(item["sCode"], out var status);
                if (!hasStatus) complete = false;
                else if (status != 0) error ??= CreateServerError(status,
                    (item["sMsg"] as JValue)?.Value as string, (item["subCode"] as JValue)?.Value as string);

                if (item["algoId"] is not JValue { Value: string text } ||
                    !long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || text != id.ToOkxString())
                {
                    complete = false;
                    continue;
                }
                if (!pending.Remove(id))
                {
                    confirmed.Remove(id); // Multiple outcomes for the same target are ambiguous.
                    complete = false;
                    continue;
                }
                if (hasStatus && status == 0) confirmed.Add(id);
            }
        }
        // A total failure cannot confirm any stop; partial success needs both outcomes.
        var conflict = code == 1 && confirmed.Count > 0 || code == 2 && (confirmed.Count == ids.Length || confirmed.Count == 0);
        if (conflict) confirmed.Clear();
        if (!complete || pending.Count != 0 || conflict)
        {
            const string warning = "Unconfirmed signal bot cancellation. Reconcile bots before retrying.";
            error = error is null ? new ServerError(warning) : new ServerError(error.Code!.Value, $"{error.Message} {warning}", error.Data);
        }
        return new(result.Request, result.Response, confirmed, result.Raw ?? "", error);
    }

    /// <summary>
    /// Adjust margin balance
    /// </summary>
    /// <param name="algoId">Algo ID</param>
    /// <param name="type">Adjust margin balance type</param>
    /// <param name="amount">Positive margin amount (amt).</param>
    /// <param name="allowReinvest">Whether to reinvest with newly added margin. The default value is false.
    /// false:it will be used as passive margin to prevent liquidation and will not be used as active investment
    /// true:the margin added here will furthermore be accounted for in calculations of your total investment amount, and furthermore your order size。
    /// Only applicable to your signal comes in with an “investmentType” of “percentage_investment”</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<long>>> AdjustMarginBalanceAsync(
        long algoId,
        OkxAccountMarginAddReduce type,
        decimal amount,
        bool? allowReinvest = null,
        CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoId, null);
        if (type is not (OkxAccountMarginAddReduce.Add or OkxAccountMarginAddReduce.Reduce))
            throw new ArgumentOutOfRangeException(nameof(type));
        OkxOrderInput.RequirePositive(amount, nameof(amount));
        var parameters = new ParameterCollection {
            { "algoId", algoId.ToOkxString() },
            { "amt", amount.ToOkxString() },
        };
        parameters.AddEnum("type", type);
        parameters.AddOptional("allowReinvest", allowReinvest);

        return SendBotChangeAsync("margin-balance", parameters, algoId, ct);
    }

    /// <summary>
    /// Amend TPSL
    /// </summary>
    /// <param name="algoId">Algo ID</param>
    /// <param name="exitSettingParam">Exit setting</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<long>>> AmendTPSLAsync(
        long algoId,
        OkxSignalBotExitParamaters exitSettingParam,
        CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoId, null);
        var parameters = new ParameterCollection {
            { "algoId", algoId.ToOkxString() },
            { "exitSettingParam", CaptureExit(exitSettingParam) },
        };

        return SendBotChangeAsync("amendTPSL", parameters, algoId, ct);
    }

    /// <summary>
    /// Set instruments
    /// </summary>
    /// <param name="algoId">Algo ID</param>
    /// <param name="InstrumentIds">Instrument IDs. When includeAll is true, it is ignored</param>
    /// <param name="includeAll">Whether to include all USDT-margined contract.The default value is false. true: include false : exclude</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<long>>> SetInstrumentsAsync(
        long algoId,
        IEnumerable<string> InstrumentIds,
        bool includeAll,
        CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoId, null);
        var parameters = new ParameterCollection {
            { "algoId", algoId.ToOkxString() },
            { "instIds", BodyArray(InstrumentIds, requiredField: includeAll ? null : nameof(InstrumentIds)) },
            { "includeAll", includeAll },
        };

        return SendBotChangeAsync("set-instruments", parameters, algoId, ct);
    }

    /// <summary>
    /// Signal bot order details
    /// </summary>
    /// <param name="algoId">Algo ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxSignalBotOrder>> GetSignalBotOrderAsync(
        long algoId,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "algoId", algoId.ToOkxString() },
            { "algoOrdType", "contract" },
        };

        return ProcessOneRequestAsync<OkxSignalBotOrder>(GetUri("api/v5/tradingBot/signal/orders-algo-details"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// GET / Active signal bot
    /// </summary>
    /// <param name="algoId">Algo ID</param>
    /// <param name="after">Pagination of data to return records algoId earlier than the requested timestamp, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records algoId newer than the requested timestamp, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    public Task<RestCallResult<List<OkxSignalBotOrder>>> GetActiveSignalBotOrdersAsync(
        long algoId,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "algoOrdType", "contract" },
            { "algoId", algoId.ToOkxString() },
        };
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxSignalBotOrder>(GetUri("api/v5/tradingBot/signal/orders-algo-pending"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Signal bot history
    /// </summary>
    /// <param name="algoId">Algo ID</param>
    /// <param name="after">Pagination of data to return records algoId earlier than the requested timestamp, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records algoId newer than the requested timestamp, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxSignalBotOrder>>> GetSignalBotHistoryAsync(
        long algoId,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "algoOrdType", "contract" },
            { "algoId", algoId.ToOkxString() },
        };
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxSignalBotOrder>(GetUri("api/v5/tradingBot/signal/orders-algo-history"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// GET / Signal bot order positions
    /// </summary>
    /// <param name="algoId">Algo ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxSignalBotPosition>>> GetPositionsAsync(
        long algoId,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "algoOrdType", "contract" },
            { "algoId", algoId.ToOkxString() },
        };

        return ProcessListRequestAsync<OkxSignalBotPosition>(GetUri("api/v5/tradingBot/signal/positions"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve the updated position data for the last 3 months. Return in reverse chronological order using utime.
    /// </summary>
    /// <param name="algoId">Algo ID</param>
    /// <param name="instrumentId">Instrument ID, e.g.：BTC-USD-SWAP</param>
    /// <param name="after">Pagination of data to return records algoId earlier than the requested timestamp, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records algoId newer than the requested timestamp, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxSignalBotPositionHistory>>> GetPositionHistoryAsync(
        long algoId,
        string? instrumentId = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "algoId", algoId.ToOkxString() },
        };
        parameters.AddOptional("instId", instrumentId);
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxSignalBotPositionHistory>(GetUri("api/v5/tradingBot/signal/positions-history"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Close the position of an instrument via a market order.
    /// </summary>
    /// <param name="algoId">Algo ID</param>
    /// <param name="instrumentId">Required instrument ID. Null is retained in the signature for compatibility only.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<long>>> ClosePositionAsync(
        long algoId,
        string? instrumentId = null,
        CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoId, null);
        RequireInstrument(instrumentId);
        var parameters = new ParameterCollection {
            { "algoId", algoId.ToOkxString() },
        };
        parameters.Add("instId", instrumentId!);

        return SendBotChangeAsync("close-position", parameters, algoId, ct);
    }

    /// <summary>
    /// You can place an order only if you have sufficient funds.
    /// </summary>
    /// <param name="algoId">Algo ID</param>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT-SWAP</param>
    /// <param name="side">Order side, buy sell</param>
    /// <param name="type">Order type</param>
    /// <param name="size">Quantity to buy or sell</param>
    /// <param name="price">Order price. Only applicable to limit order.</param>
    /// <param name="reduceOnly">Whether orders can only reduce in position size.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    /// <exception cref="ArgumentException"></exception>
    public Task<RestCallResult<object>> PlaceSubOrderAsync(
        long algoId,
        string instrumentId,
        OkxTradeOrderSide side,
        OkxTradeOrderType type,
        decimal size,
        decimal? price,
        bool? reduceOnly = null,
        CancellationToken ct = default)
        => PlaceSubOrderCoreAsync(algoId, instrumentId, side, type, size, price, reduceOnly, null, ct);

    /// <summary>Place a sub-order with an absolute Unix-millisecond expTime request header.</summary>
    public Task<RestCallResult<object>> PlaceSubOrderWithExpiryAsync(long algoId, string instrumentId,
        OkxTradeOrderSide side, OkxTradeOrderType type, decimal size, decimal? price, long expiryTimestamp,
        bool? reduceOnly = null, CancellationToken ct = default)
        => PlaceSubOrderCoreAsync(algoId, instrumentId, side, type, size, price, reduceOnly, expiryTimestamp, ct);

    private Task<RestCallResult<object>> PlaceSubOrderCoreAsync(long algoId, string instrumentId,
        OkxTradeOrderSide side, OkxTradeOrderType type, decimal size, decimal? price, bool? reduceOnly,
        long? expiryTimestamp, CancellationToken ct)
    {
        OkxOrderInput.RequireTarget(algoId, null);
        RequireInstrument(instrumentId);
        OkxOrderInput.RequirePositive(size, nameof(size));
        if (side is not (OkxTradeOrderSide.Buy or OkxTradeOrderSide.Sell))
            throw new ArgumentOutOfRangeException(nameof(side));
        if (type is not (OkxTradeOrderType.MarketOrder or OkxTradeOrderType.LimitOrder))
            throw new ArgumentOutOfRangeException(nameof(type));
        if (type == OkxTradeOrderType.LimitOrder ? price is not > 0 : price.HasValue)
            throw new ArgumentException("Supply a positive price for limit orders only.", nameof(price));
        if (expiryTimestamp is <= 0) throw new ArgumentOutOfRangeException(nameof(expiryTimestamp));

        var parameters = new ParameterCollection {
            { "instId", instrumentId },
            { "algoId", algoId.ToOkxString() },
            { "sz", size.ToOkxString() },
        };
        parameters.AddEnum("side", side);
        parameters.AddEnum("ordType", type);
        parameters.AddOptional("px", price?.ToOkxString());
        parameters.AddOptional("reduceOnly", reduceOnly);
        parameters.AddOptional("tag", OkxConstants.BrokerId);

        return SendSignalCommandAsync<object>("sub-order", parameters, ct, row => row, expiryTimestamp);
    }

    private static void RequireInstrument(string? instrumentId)
    {
        if (string.IsNullOrWhiteSpace(instrumentId))
            throw new ArgumentException("Supply an instrument ID.", nameof(instrumentId));
    }

    /// <summary>
    /// Cancel an incomplete order.
    /// </summary>
    /// <param name="algoId">Algo ID</param>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT-SWAP</param>
    /// <param name="signalOrderId">Order ID</param>
    /// <param name="ct"></param>
    /// <returns></returns>
    public async Task<RestCallResult<long?>> CancelSubOrderAsync(
        long algoId,
        string instrumentId,
        long signalOrderId,
        CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(signalOrderId, null);
        var result = await CancelSubOrderBySignalIdAsync(algoId, instrumentId, signalOrderId.ToOkxString(), ct)
            .ConfigureAwait(false);
        return result.As(result.Success ? signalOrderId : (long?)null);
    }

    /// <summary>
    /// Request cancellation by the exact signal order ID (clOrdId), not the exchange ordId.
    /// Acceptance does not confirm cancellation. Check the sub-order state separately.
    /// </summary>
    public Task<RestCallResult<string>> CancelSubOrderBySignalIdAsync(
        long algoId, string instrumentId, string signalOrderId, CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoId, null);
        RequireInstrument(instrumentId);
        RequireSignalId(signalOrderId);
        var parameters = new ParameterCollection {
            { "algoId", algoId.ToOkxString() },
            { "signalOrdId", signalOrderId },
            { "instId", instrumentId },
        };

        return SendSignalCommandAsync<string>("cancel-sub-order", parameters, ct,
            row => (string?)row["signalOrdId"]);
    }

    private static void RequireSignalId(string signalOrderId)
    {
        if (string.IsNullOrWhiteSpace(signalOrderId) || signalOrderId == "0" || signalOrderId.Any(char.IsWhiteSpace))
            throw new ArgumentException("Supply a valid signal order ID.", nameof(signalOrderId));
    }

    /// <summary>
    /// GET / Signal bot sub orders
    /// </summary>
    /// <param name="algoId">Algo ID</param>
    /// <param name="state">Sub order state</param>
    /// <param name="type">Sub order type</param>
    /// <param name="signalOrderId">Numeric signal order ID. Use GetSubOrdersBySignalIdAsync for text IDs.</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ordId</param>
    /// <param name="before">Pagination of data to return records newer than the requested ordId.</param>
    /// <param name="begin">Return records of ctime after than the requested timestamp (include), Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="end">Return records of ctime before than the requested timestamp (include), Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxSignalBotSuborder>>> GetSubOrdersAsync(
        long algoId,
        OkxSignalBotSuborderState? state = null,
        OkxSignalBotSuborderType? type = null,
        long? signalOrderId = null,
        long? after = null,
        long? before = null,
        long? begin = null,
        long? end = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        if (signalOrderId is <= 0) throw new ArgumentOutOfRangeException(nameof(signalOrderId));
        return QuerySubOrdersAsync(algoId, state, type, signalOrderId?.ToOkxString(), after, before, begin, end, limit, ct);
    }

    /// <summary>Look up an exact signalOrdId (clOrdId), preserving prefixes and leading zeros.</summary>
    public Task<RestCallResult<List<OkxSignalBotSuborder>>> GetSubOrdersBySignalIdAsync(
        long algoId, string signalOrderId, CancellationToken ct = default)
    {
        RequireSignalId(signalOrderId);
        return QuerySubOrdersAsync(algoId, null, null, signalOrderId, null, null, null, null, 100, ct);
    }

    private Task<RestCallResult<List<OkxSignalBotSuborder>>> QuerySubOrdersAsync(long algoId,
        OkxSignalBotSuborderState? state, OkxSignalBotSuborderType? type, string? signalOrderId,
        long? after, long? before, long? begin, long? end, int limit, CancellationToken ct)
    {
        OkxOrderInput.RequireTarget(algoId, null);
        if (state is null && type is null && signalOrderId is null)
            throw new ArgumentException("Supply a state, signal order ID or legacy sub-order type.");
        if (state == OkxSignalBotSuborderState.Cancelling || state.HasValue && !Enum.IsDefined(typeof(OkxSignalBotSuborderState), state.Value))
            throw new ArgumentOutOfRangeException(nameof(state));
        if (type.HasValue && !Enum.IsDefined(typeof(OkxSignalBotSuborderType), type.Value))
            throw new ArgumentOutOfRangeException(nameof(type));
        limit.ValidateIntBetween(nameof(limit), 1, 100);
        var parameters = new ParameterCollection {
            { "algoId", algoId.ToOkxString() },
            { "algoOrdType", "contract" },
        };
        parameters.AddOptionalEnum("state", state);
        parameters.AddOptionalEnum("type", type);
        if (!state.HasValue) parameters.AddOptional("signalOrdId", signalOrderId);
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("begin", begin?.ToOkxString());
        parameters.AddOptional("end", end?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxSignalBotSuborder>(GetUri("api/v5/tradingBot/signal/sub-orders"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Legacy sub-order projection. Use GetSignalBotEventsAsync to read event details and triggered order IDs.
    /// </summary>
    /// <param name="algoId">Algo ID</param>
    /// <param name="after">Pagination of data to return records eventCtime earlier than the requested timestamp, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records eventCtime newer than the requested timestamp, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxSignalBotSuborder>>> GetEventHistoryAsync(
        long algoId,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetEventsAsync<OkxSignalBotSuborder>(algoId, after, before, limit, ct);

    /// <summary>Get signal bot events, including the client IDs of triggered orders. Cursors are Unix milliseconds.</summary>
    public Task<RestCallResult<List<OkxSignalBotEvent>>> GetSignalBotEventsAsync(
        long algoId, long? after = null, long? before = null, int limit = 100, CancellationToken ct = default)
        => GetEventsAsync<OkxSignalBotEvent>(algoId, after, before, limit, ct);

    private Task<RestCallResult<List<T>>> GetEventsAsync<T>(long algoId, long? after, long? before, int limit,
        CancellationToken ct) where T : class
    {
        OkxOrderInput.RequireTarget(algoId, null);
        limit.ValidateIntBetween(nameof(limit), 1, 100);
        var parameters = new ParameterCollection {
            { "algoId", algoId.ToOkxString() },
        };
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<T>(GetUri("api/v5/tradingBot/signal/event-history"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }
}
