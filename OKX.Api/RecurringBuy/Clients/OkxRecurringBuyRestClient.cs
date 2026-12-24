namespace OKX.Api.RecurringBuy;

/// <summary>
/// OKX Rest Api Recurring Buy Client
/// </summary>
public class OkxRecurringBuyRestClient(OkxRestApiClient root) : OkxBaseRestClient(root)
{
    /// <summary>
    /// Place recurring buy order
    /// </summary>
    /// <param name="strategyName">Custom name for trading bot, no more than 40 characters</param>
    /// <param name="recurringList">Recurring buy info</param>
    /// <param name="period">Period</param>
    /// <param name="recurringDay">Recurring buy date
    /// When the period is monthly, the value range is an integer of [1,28]
    /// When the period is weekly, the value range is an integer of [1,7]
    /// When the period is daily/hourly, the parameter is not required.</param>
    /// <param name="recurringHour">Recurring buy by hourly
    /// 1/4/8/12, e.g. 4 represents "recurring buy every 4 hour"
    /// When the period is hourly, the parameter is required.</param>
    /// <param name="recurringTime">Recurring buy time, the value range is an integer of [0,23]
    /// When the period is hourly, the parameter is the time of the first investment occurs.</param>
    /// <param name="timeZone">UTC time zone, the value range is an integer of [-12,14]
    /// e.g. "8" representing UTC+8 (East 8 District), Beijing Time</param>
    /// <param name="amount">Quantity invested per cycle</param>
    /// <param name="investmentCurrency">The invested quantity unit, can only be USDT/USDC</param>
    /// <param name="tradeMode">Trading mode
    /// Margin mode: cross
    /// Non-Margin mode: cash</param>
    /// <param name="clientOrderId">Client-supplied Algo ID
    /// There will be a value when algo order attaching algoClOrdId is triggered, or it will be "".
    /// A combination of case-sensitive alphanumerics, all numbers, or all letters of up to 32 characters.</param>
    /// <param name="tradeQuoteCurrency">The quote currency for trading. Only applicable to SPOT. The default value is the quote currency of instId, e.g.USD for BTC-USD.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxRecurringBuyOrderResponse>> PlaceOrderAsync(
        string strategyName,
        IEnumerable<OkxRecurringBuyItem> recurringList,
        OkxRecurringBuyPeriod period,
        int? recurringDay,
        int? recurringHour,
        int recurringTime,
        string timeZone,
        decimal amount,
        string investmentCurrency,
        OkxTradeMode tradeMode,
        string? clientOrderId = null,
        string? tradeQuoteCurrency = null,
        CancellationToken ct = default)
        => PlaceOrderAsync(new OkxRecurringBuyPlaceOrderRequest
        {
            StrategyName = strategyName, RecurringList = recurringList, Period = period,
            RecurringDay = recurringDay, RecurringHour = recurringHour, RecurringTime = recurringTime,
            TimeZone = timeZone, Amount = amount, InvestmentCurrency = investmentCurrency, TradeMode = tradeMode,
            ClientOrderId = clientOrderId, TradeQuoteCurrency = tradeQuoteCurrency
        }, ct);

    /// <summary>Place a recurring buy, optionally specifying funding sources and an immediate trigger.</summary>
    public Task<RestCallResult<OkxRecurringBuyOrderResponse>> PlaceOrderAsync(
        OkxRecurringBuyPlaceOrderRequest request, CancellationToken ct = default)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));
        request = request with { };
        ValidateName(request.StrategyName);
        ValidateSchedule(request.Period, request.TimeZone, request.RecurringHour, request.RecurringDay, request.RecurringTime,
            request.RecurringTimeType ?? OkxRecurringBuyTimeType.Custom, placement: true);
        OkxOrderInput.RequirePositive(request.Amount, nameof(request.Amount));
        if (request.InvestmentCurrency is not ("USDT" or "USDC"))
            throw new ArgumentException("Investment currency must be USDT or USDC.", nameof(request.InvestmentCurrency));
        if (request.TradeMode is not (OkxTradeMode.Cash or OkxTradeMode.Cross))
            throw new ArgumentOutOfRangeException(nameof(request.TradeMode));
        if (request.ClientOrderId != null && !Regex.IsMatch(request.ClientOrderId, @"\A[A-Za-z0-9]{1,32}\z"))
            throw new ArgumentException("Client order ID must contain 1–32 letters or digits.", nameof(request.ClientOrderId));

        var parameters = new ParameterCollection {
            { "stgyName", request.StrategyName },
            { "recurringList", BodyArray(request.RecurringList, CaptureAllocation, nameof(request.RecurringList)) },
            { "timeZone", request.TimeZone },
            { "amt", request.Amount.ToOkxString() },
            { "investmentCcy", request.InvestmentCurrency },
            { "recurringTime", request.RecurringTime.ToOkxString() },
        };
        parameters.AddEnum("period", request.Period);
        parameters.AddEnum("tdMode", request.TradeMode);
        parameters.AddOptional("recurringDay", request.RecurringDay?.ToOkxString());
        parameters.AddOptional("recurringHour", request.RecurringHour?.ToOkxString());
        parameters.AddOptional("algoClOrdId", request.ClientOrderId);
        parameters.AddOptional("tradeQuoteCcy", request.TradeQuoteCurrency);
        parameters.AddOptional("tag", OkxConstants.BrokerId);
        parameters.AddOptionalEnum("recurringTimeType", request.RecurringTimeType);
        if (request.SourceCodes != null)
            parameters.Add("source", BodyArray(request.SourceCodes, code => code is "1" or "2" or "3" ? code
                : throw new ArgumentException("Unknown funding source.", nameof(request.SourceCodes)), nameof(request.SourceCodes)));

        return SendOrderCommandAsync<OkxRecurringBuyOrderResponse>("api/v5/tradingBot/recurring/order-algo", parameters,
            new(null, request.ClientOrderId), ct);
    }

    /// <summary>
    /// Amend recurring buy order
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="strategyName">New custom name for trading bot after adjustment, no more than 40 characters</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxRecurringBuyOrderResponse>> AmendOrderAsync(long algoOrderId, string strategyName, CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoOrderId, null);
        ValidateName(strategyName);
        var parameters = new ParameterCollection {
            {"algoId", algoOrderId.ToOkxString() },
            {"stgyName", strategyName },
        };

        return SendOrderCommandAsync<OkxRecurringBuyOrderResponse>("api/v5/tradingBot/recurring/amend-order-algo", parameters,
            new(algoOrderId, null), ct);
    }

    /// <summary>
    /// Stop recurring buy order
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxRecurringBuyOrderResponse>> StopOrderAsync(long algoOrderId, CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoOrderId, null);
        var parameters = StopParameters([algoOrderId]);
        return SendOrderCommandAsync<OkxRecurringBuyOrderResponse>("api/v5/tradingBot/recurring/stop-order-algo", parameters,
            new(algoOrderId, null), ct);
    }

    private static ParameterCollection StopParameters(IEnumerable<long> ids)
    {
        var parameters = new ParameterCollection();
        parameters.SetBody(ids.Select(id => new { algoId = id.ToOkxString() }).ToArray());
        return parameters;
    }

    /// <summary>
    /// Stop 1–10 distinct strategies in one request. Success requires every stop to be acknowledged.
    /// Inspect Data on failure and reconcile partial outcomes before retrying.
    /// </summary>
    public async Task<RestCallResult<List<OkxRecurringBuyOrderResponse>>> StopOrdersAsync(
        IEnumerable<long> algoOrderIds, CancellationToken ct = default)
    {
        if (algoOrderIds is null) throw new ArgumentNullException(nameof(algoOrderIds));
        if (ct.IsCancellationRequested) return new(new CancellationRequestedError());
        var ids = algoOrderIds.Take(11).ToArray();
        var pending = new HashSet<long>(ids);
        if (ids.Length is < 1 or > 10 || ids.Length != pending.Count || ids.Any(id => id <= 0))
            throw new ArgumentException("Supply 1–10 distinct positive recurring buy IDs.", nameof(algoOrderIds));

        var result = await SendAcknowledgementRequestAsync(GetUri("api/v5/tradingBot/recurring/stop-order-algo"),
            StopParameters(ids), ct).ConfigureAwait(false);
        var raw = result.Raw ?? "";
        if (!result.Success) return new(result.Request, result.Response, raw, result.Error);
        var envelope = result.Data as JObject;
        var hasCode = OkxResponseCode.TryRead(envelope?["code"], out var code);
        var error = hasCode && code != 0 ? CreateServerError(code, (envelope?["msg"] as JValue)?.Value as string, null) : null;
        if (hasCode && code is not (0 or 1 or 2)) return new(result.Request, result.Response, raw, error!);

        var items = new List<OkxRecurringBuyOrderResponse>();
        var rows = envelope?["data"] as JArray;
        var complete = hasCode && rows?.Count == ids.Length;
        var unidentifiedRejections = 0;
        var accepted = 0;
        ServerError? rejection = null;
        if (rows != null)
        {
            foreach (var row in rows)
            {
                if (row is not JObject obj ||
                    OkxOrderAcknowledgement.ReadItem<OkxRecurringBuyOrderResponse>(obj, "algoId", false, out var status) is not { } item)
                {
                    complete = false;
                    continue;
                }
                items.Add(item);
                if (item.OrderId == 0) unidentifiedRejections++;
                else if (!pending.Remove(item.OrderId)) complete = false;
                if (status == 0) accepted++;
                else rejection ??= CreateServerError(status, item.ErrorMessage, item.SubCode);
            }
        }
        // Aggregate 1 means complete failure; 2 requires both successes and failures.
        var conflict = code == 1 && accepted != 0 || code == 2 && (accepted == 0 || rejection is null);
        if (!complete || conflict || pending.Count != unidentifiedRejections)
        {
            const string warning = "Unconfirmed recurring buy stops. Reconcile strategies before retrying.";
            error = error is null ? new ServerError(warning) : new ServerError(code, $"{error.Message} {warning}");
        }
        else if (code == 0 || code == 1 && ids.Length == 1)
            error = rejection ?? error;
        return new(result.Request, result.Response, items, raw, error);
    }

    /// <summary>
    /// Amend recurring buy time.
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="recurringTimeType">Recurring buy time type</param>
    /// <param name="period">Period</param>
    /// <param name="timeZone">UTC time zone, the value range is an integer of [-12,14]</param>
    /// <param name="recurringHour">Required when period is hourly</param>
    /// <param name="recurringDay">Only required when recurringTimeType is custom time</param>
    /// <param name="recurringTime">Only required when recurringTimeType is custom time</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxRecurringBuyOrderResponse>> AmendRecurringTimeAsync(
        long algoOrderId,
        OkxRecurringBuyTimeType recurringTimeType,
        OkxRecurringBuyPeriod period,
        string timeZone,
        int? recurringHour = null,
        int? recurringDay = null,
        int? recurringTime = null,
        CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoOrderId, null);
        ValidateSchedule(period, timeZone, recurringHour, recurringDay, recurringTime, recurringTimeType, placement: false);
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
            { "timeZone", timeZone },
        };
        parameters.AddEnum("recurringTimeType", recurringTimeType);
        parameters.AddEnum("period", period);
        parameters.AddOptional("recurringHour", recurringHour?.ToOkxString());
        parameters.AddOptional("recurringDay", recurringDay?.ToOkxString());
        parameters.AddOptional("recurringTime", recurringTime?.ToOkxString());

        return SendOrderCommandAsync<OkxRecurringBuyOrderResponse>("api/v5/tradingBot/recurring/amend-recurring-time", parameters,
            new(algoOrderId, null), ct);
    }

    /// <summary>
    /// Amend recurring buy amount.
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="amount">Amended recurring buy amount</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxRecurringBuyOrderResponse>> AmendRecurringAmountAsync(
        long algoOrderId,
        decimal amount,
        CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoOrderId, null);
        OkxOrderInput.RequirePositive(amount, nameof(amount));
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
            { "amount", amount.ToOkxString() },
        };

        return SendOrderCommandAsync<OkxRecurringBuyOrderResponse>("api/v5/tradingBot/recurring/amend-recurring-amount", parameters,
            new(algoOrderId, null), ct);
    }

    /// <summary>
    /// Add recurring buy investment.
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="amount">Additional investment amount</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxRecurringBuyOrderResponse>> AddInvestmentAsync(
        long algoOrderId,
        decimal amount,
        CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoOrderId, null);
        OkxOrderInput.RequirePositive(amount, nameof(amount));
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
            { "amount", amount.ToOkxString() },
        };

        return SendOrderCommandAsync<OkxRecurringBuyOrderResponse>("api/v5/tradingBot/recurring/add-investment", parameters,
            new(algoOrderId, null), ct);
    }

    /// <summary>
    /// Pause recurring buy.
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxRecurringBuyOrderResponse>> PauseAsync(long algoOrderId, CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoOrderId, null);
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
        };

        return SendOrderCommandAsync<OkxRecurringBuyOrderResponse>("api/v5/tradingBot/recurring/pause", parameters,
            new(algoOrderId, null), ct);
    }

    /// <summary>
    /// Restart recurring buy.
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxRecurringBuyOrderResponse>> RestartAsync(long algoOrderId, CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoOrderId, null);
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
        };

        return SendOrderCommandAsync<OkxRecurringBuyOrderResponse>("api/v5/tradingBot/recurring/restart", parameters,
            new(algoOrderId, null), ct);
    }

    /// <summary>
    /// Amend recurring buy price range settings.
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="recurringList">Price range settings</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxRecurringBuyOrderResponse>> AmendPriceRangeAsync(
        long algoOrderId,
        IEnumerable<OkxRecurringBuyPriceRange> recurringList,
        CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoOrderId, null);
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
            { "recurringList", BodyArray(recurringList, CaptureRange, nameof(recurringList)) },
        };

        return SendOrderCommandAsync<OkxRecurringBuyOrderResponse>("api/v5/tradingBot/recurring/amend-price-range", parameters,
            new(algoOrderId, null), ct);
    }

    private static void ValidateName(string strategyName)
    {
        if (string.IsNullOrWhiteSpace(strategyName) || strategyName.Length > 40)
            throw new ArgumentException("Supply a strategy name of up to 40 characters.", nameof(strategyName));
    }

    private static void ValidateSchedule(OkxRecurringBuyPeriod period, string timeZone, int? recurringHour,
        int? recurringDay, int? recurringTime, OkxRecurringBuyTimeType recurringTimeType, bool placement)
    {
        if (recurringTimeType is not (OkxRecurringBuyTimeType.Custom or OkxRecurringBuyTimeType.Immediate))
            throw new ArgumentOutOfRangeException(nameof(recurringTimeType));
        if (!int.TryParse(timeZone, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var offset)
            || offset is < -12 or > 14 || timeZone.IndexOf('\0') >= 0)
            throw new ArgumentException("Use an integer UTC offset from -12 to 14.", nameof(timeZone));
        var custom = placement || recurringTimeType == OkxRecurringBuyTimeType.Custom;
        if (recurringTime is < 0 or > 23 || custom && recurringTime is null)
            throw new ArgumentOutOfRangeException(nameof(recurringTime), "Use an hour from 0 to 23.");
        if (recurringHour is not (null or 1 or 4 or 8 or 12) || period == OkxRecurringBuyPeriod.Hourly && recurringHour is null)
            throw new ArgumentOutOfRangeException(nameof(recurringHour), "Use a 1, 4, 8 or 12 hour interval.");
        var lastDay = period switch
        {
            OkxRecurringBuyPeriod.Monthly => 28,
            OkxRecurringBuyPeriod.Weekly => 7,
            OkxRecurringBuyPeriod.Daily or OkxRecurringBuyPeriod.Hourly => 0,
            _ => throw new ArgumentOutOfRangeException(nameof(period))
        };
        if (lastDay != 0 && (custom && recurringDay is null || recurringDay < 1 || recurringDay > lastDay))
            throw new ArgumentOutOfRangeException(nameof(recurringDay), $"Use a day from 1 to {lastDay}.");
    }

    private static OkxRecurringBuyItem CaptureAllocation(OkxRecurringBuyItem item)
    {
        var copy = item with { };
        if (string.IsNullOrWhiteSpace(copy.Currency) || string.IsNullOrWhiteSpace(copy.Ratio))
            throw new ArgumentException("Each allocation requires a currency and ratio.", nameof(item));
        OkxOrderInput.ValidateQuantity(copy.Ratio, nameof(item.Ratio));
        ValidateBounds(copy.MinimumPrice, copy.MaximumPrice);
        return copy;
    }

    private static OkxRecurringBuyPriceRange CaptureRange(OkxRecurringBuyPriceRange item)
    {
        var copy = item with { };
        if (string.IsNullOrWhiteSpace(copy.Currency) || copy.MinimumPrice is null || copy.MaximumPrice is null)
            throw new ArgumentException("Supply a currency and both price bounds. Use an empty string for no limit.", nameof(item));
        ValidateBounds(copy.MinimumPrice, copy.MaximumPrice);
        return copy;
    }

    private static void ValidateBounds(string? minimumPrice, string? maximumPrice)
    {
        if (minimumPrice != "") OkxOrderInput.ValidateQuantity(minimumPrice, nameof(minimumPrice));
        if (maximumPrice != "") OkxOrderInput.ValidateQuantity(maximumPrice, nameof(maximumPrice));
    }

    /// <summary>
    /// Recurring buy order list
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="after">Pagination of data to return records earlier than the requested algoId.</param>
    /// <param name="before">Pagination of data to return records newer than the requested algoId.</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxRecurringBuyOrder>>> GetOpenOrdersAsync(
        long? algoOrderId = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        limit.ValidateIntBetween(nameof(limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddOptional("algoId", algoOrderId?.ToOkxString());
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxRecurringBuyOrder>(GetUri("api/v5/tradingBot/recurring/orders-algo-pending"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Recurring buy order history
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="after">Pagination of data to return records earlier than the requested algoId.</param>
    /// <param name="before">Pagination of data to return records newer than the requested algoId.</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxRecurringBuyOrder>>> GetOrderHistoryAsync(
        long? algoOrderId = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        limit.ValidateIntBetween(nameof(limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddOptional("algoId", algoOrderId?.ToOkxString());
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxRecurringBuyOrder>(GetUri("api/v5/tradingBot/recurring/orders-algo-history"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Recurring buy order details
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxRecurringBuyOrder>> GetOrderAsync(long algoOrderId, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptional("algoId", algoOrderId.ToOkxString());

        return ProcessOneRequestAsync<OkxRecurringBuyOrder>(GetUri("api/v5/tradingBot/recurring/orders-algo-details"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Recurring buy sub orders
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="subOrderId">Sub order ID</param>
    /// <param name="after">Pagination of data to return records earlier than the requested algoId.</param>
    /// <param name="before">Pagination of data to return records newer than the requested algoId.</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxRecurringBuySubOrder>>> GetSubOrdersAsync(
        long algoOrderId,
        long? subOrderId = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        limit.ValidateIntBetween(nameof(limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddOptional("algoId", algoOrderId.ToOkxString());
        parameters.AddOptional("ordId", subOrderId?.ToOkxString());
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxRecurringBuySubOrder>(GetUri("api/v5/tradingBot/recurring/sub-orders"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

}
