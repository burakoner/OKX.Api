namespace OKX.Api.SignalBot;

/// <summary>
/// OKX Rest Api Signal Trading Client
/// </summary>
public class OkxSignalBotRestClient(OkxRestApiClient root) : OkxBaseRestClient(root)
{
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
        var parameters = new ParameterCollection {
            { "signalChanName", name },
            { "signalChanDesc", description },
        };
        return ProcessOneRequestAsync<OkxSignalBotChannel>(GetUri("api/v5/tradingBot/signal/create-signal"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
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
    /// <param name="instrumentIds">Instrument IDs. Single currency or multiple currencies separated with comma. When includeAll is true, it is ignored</param>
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
        var parameters = new ParameterCollection {
            { "signalChanId", signalChannelId.ToString() },
            { "lever", leverage.ToOkxString() },
            { "investAmt", amount.ToOkxString() },
        };
        parameters.AddEnum("subOrdType", orderType);
        parameters.AddOptional("includeAll", includeAll);
        if (instrumentIds != null) parameters.Add("instIds", BodyArray(instrumentIds));
        parameters.AddOptional("ratio", ratio?.ToOkxString());
        parameters.AddOptional("entrySettingParam", entryParamaters);
        parameters.AddOptional("exitSettingParam", exitParamaters);

        return ProcessOneRequestAsync<OkxSignalBotOrderId>(GetUri("api/v5/tradingBot/signal/order-algo"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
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
                else if (status != 0) error ??= CreateServerError(status, (item["sMsg"] as JValue)?.Value as string, null);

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
        if (!complete || pending.Count != 0)
            error ??= new ServerError("Incomplete signal bot cancellation. Reconcile bots before retrying.");
        return new(result.Request, result.Response, confirmed, result.Raw ?? "", error);
    }

    /// <summary>
    /// Adjust margin balance
    /// </summary>
    /// <param name="algoId">Algo ID</param>
    /// <param name="type">Adjust margin balance type</param>
    /// <param name="amount">Adjust margin balance amount Either amt or percent is required.</param>
    /// <param name="allowReinvest">Whether to reinvest with newly added margin. The default value is false.
    /// false:it will be used as passive margin to prevent liquidation and will not be used as active investment
    /// true:the margin added here will furthermore be accounted for in calculations of your total investment amount, and furthermore your order size。
    /// Only applicable to your signal comes in with an “investmentType” of “percentage_investment”</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<List<long>>> AdjustMarginBalanceAsync(
        long algoId,
        OkxAccountMarginAddReduce type,
        decimal amount,
        bool? allowReinvest = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "algoId", algoId.ToOkxString() },
            { "amt", amount.ToOkxString() },
        };
        parameters.AddEnum("type", type);
        parameters.AddOptional("allowReinvest", allowReinvest);

        var result = await ProcessListRequestAsync<OkxSignalBotAlgoIdResponse>(GetUri("api/v5/tradingBot/signal/margin-balance"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
        if (!result || result.Data is null) return new RestCallResult<List<long>>(result.Request, result.Response, result.Raw ?? "", result.Error);
        return new RestCallResult<List<long>>(result.Request, result.Response, result.Data.Select(x => x.Data).ToList(), result.Raw ?? "", result.Error);
    }

    /// <summary>
    /// Amend TPSL
    /// </summary>
    /// <param name="algoId">Algo ID</param>
    /// <param name="exitSettingParam">Exit setting</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<List<long>>> AmendTPSLAsync(
        long algoId,
        OkxSignalBotExitParamaters exitSettingParam,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "algoId", algoId.ToOkxString() },
            { "exitSettingParam", exitSettingParam },
        };

        var result = await ProcessListRequestAsync<OkxSignalBotAlgoIdResponse>(GetUri("api/v5/tradingBot/signal/amendTPSL"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
        if (!result || result.Data is null) return new RestCallResult<List<long>>(result.Request, result.Response, result.Raw ?? "", result.Error);
        return new RestCallResult<List<long>>(result.Request, result.Response, result.Data.Select(x => x.Data).ToList(), result.Raw ?? "", result.Error);
    }

    /// <summary>
    /// Set instruments
    /// </summary>
    /// <param name="algoId">Algo ID</param>
    /// <param name="InstrumentIds">Instrument IDs. When includeAll is true, it is ignored</param>
    /// <param name="includeAll">Whether to include all USDT-margined contract.The default value is false. true: include false : exclude</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<List<long>>> SetInstrumentsAsync(
        long algoId,
        IEnumerable<string> InstrumentIds,
        bool includeAll,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "algoId", algoId.ToOkxString() },
            { "instIds", BodyArray(InstrumentIds) },
            { "includeAll", includeAll },
        };

        var result = await ProcessListRequestAsync<OkxSignalBotAlgoIdResponse>(GetUri("api/v5/tradingBot/signal/set-instruments"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
        if (!result || result.Data is null) return new RestCallResult<List<long>>(result.Request, result.Response, result.Raw ?? "", result.Error);
        return new RestCallResult<List<long>>(result.Request, result.Response, result.Data.Select(x => x.Data).ToList(), result.Raw ?? "", result.Error);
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
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<List<long>>> ClosePositionAsync(
        long algoId,
        string? instrumentId = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "algoId", algoId.ToOkxString() },
        };
        parameters.AddOptional("instId", instrumentId);

        var result = await ProcessListRequestAsync<OkxSignalBotAlgoId>(GetUri("api/v5/tradingBot/signal/close-position"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
        if (!result || result.Data is null) return new RestCallResult<List<long>>(result.Request, result.Response, result.Raw ?? "", result.Error);
        return new RestCallResult<List<long>>(result.Request, result.Response, result.Data.Where(x => x.Data.HasValue).Select(x => x.Data!.Value).ToList(), result.Raw ?? "", result.Error);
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
    {
        if (type.IsNotIn(OkxTradeOrderType.MarketOrder, OkxTradeOrderType.LimitOrder))
            throw new ArgumentException("Only market and limit orders are supported for suborders", nameof(type));

        var parameters = new ParameterCollection {
            { "instId", instrumentId },
            { "algoId", algoId.ToOkxString() },
            { "sz", size.ToOkxString() },
        };
        parameters.AddOptionalEnum("side", side);
        parameters.AddOptionalEnum("ordType", type);
        parameters.AddOptional("px", price?.ToOkxString());
        parameters.AddOptional("reduceOnly", reduceOnly);
        parameters.AddOptional("tag", OkxConstants.BrokerId);

        return ProcessOneRequestAsync<object>(GetUri("api/v5/tradingBot/signal/sub-order"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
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
        var parameters = new ParameterCollection {
            { "algoId", algoId.ToOkxString() },
            { "signalOrdId", signalOrderId.ToOkxString() },
            { "instId", instrumentId },
        };

        var result = await ProcessOneRequestAsync<OkxSignalBotSignalOrderId>(GetUri("api/v5/tradingBot/signal/cancel-sub-order"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
        if (!result) return new RestCallResult<long?>(result.Request, result.Response, result.Raw ?? "", result.Error);
        return new RestCallResult<long?>(result.Request, result.Response, result.Data.Data, result.Raw ?? "", result.Error);
    }

    /// <summary>
    /// GET / Signal bot sub orders
    /// </summary>
    /// <param name="algoId">Algo ID</param>
    /// <param name="state">Sub order state</param>
    /// <param name="type">Sub order type</param>
    /// <param name="signalOrderId">Sub order ID</param>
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
        var parameters = new ParameterCollection {
            { "algoId", algoId.ToOkxString() },
            { "algoOrdType", "contract" },
        };
        parameters.AddOptionalEnum("state", state);
        parameters.AddOptionalEnum("type", type);
        parameters.AddOptional("signalOrdId", signalOrderId);
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("begin", begin?.ToOkxString());
        parameters.AddOptional("end", end?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxSignalBotSuborder>(GetUri("api/v5/tradingBot/signal/sub-orders"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// GET / Signal bot event history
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
    {
        var parameters = new ParameterCollection {
            { "algoId", algoId.ToOkxString() },
        };
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxSignalBotSuborder>(GetUri("api/v5/tradingBot/signal/event-history"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }
}
