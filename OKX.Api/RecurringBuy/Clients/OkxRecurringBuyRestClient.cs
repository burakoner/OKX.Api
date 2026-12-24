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
    {
        var parameters = new ParameterCollection {
            {"stgyName", strategyName },
            {"recurringList", BodyArray(recurringList, item => item with { }, nameof(recurringList)) },
            {"timeZone", timeZone },
            {"amt", amount.ToOkxString() },
            {"investmentCcy", investmentCurrency },
        };
        parameters.AddEnum("period", period);
        parameters.AddEnum("tdMode", tradeMode);
        parameters.AddOptional("recurringDay", recurringDay?.ToOkxString());
        parameters.AddOptional("recurringHour", recurringHour?.ToOkxString());
        parameters.AddOptional("recurringTime", recurringTime.ToOkxString());
        parameters.AddOptional("algoClOrdId", clientOrderId);
        parameters.AddOptional("tradeQuoteCcy", tradeQuoteCurrency);
        parameters.AddOptional("tag", OkxConstants.BrokerId);

        return ProcessOneRequestAsync<OkxRecurringBuyOrderResponse>(GetUri("api/v5/tradingBot/recurring/order-algo"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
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
        var parameters = new ParameterCollection {
            {"algoId", algoOrderId.ToOkxString() },
            {"stgyName", strategyName },
        };

        return ProcessOneRequestAsync<OkxRecurringBuyOrderResponse>(GetUri("api/v5/tradingBot/recurring/amend-order-algo"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Stop recurring buy order
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxRecurringBuyOrderResponse>> StopOrderAsync(long algoOrderId, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            {"algoId", algoOrderId.ToOkxString() },
        };

        return ProcessOneRequestAsync<OkxRecurringBuyOrderResponse>(GetUri("api/v5/tradingBot/recurring/stop-order-algo"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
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
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
            { "timeZone", timeZone },
        };
        parameters.AddEnum("recurringTimeType", recurringTimeType);
        parameters.AddEnum("period", period);
        parameters.AddOptional("recurringHour", recurringHour?.ToOkxString());
        parameters.AddOptional("recurringDay", recurringDay?.ToOkxString());
        parameters.AddOptional("recurringTime", recurringTime?.ToOkxString());

        return ProcessOneRequestAsync<OkxRecurringBuyOrderResponse>(GetUri("api/v5/tradingBot/recurring/amend-recurring-time"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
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
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
            { "amount", amount.ToOkxString() },
        };

        return ProcessOneRequestAsync<OkxRecurringBuyOrderResponse>(GetUri("api/v5/tradingBot/recurring/amend-recurring-amount"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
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
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
            { "amount", amount.ToOkxString() },
        };

        return ProcessOneRequestAsync<OkxRecurringBuyOrderResponse>(GetUri("api/v5/tradingBot/recurring/add-investment"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Pause recurring buy.
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxRecurringBuyOrderResponse>> PauseAsync(long algoOrderId, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
        };

        return ProcessOneRequestAsync<OkxRecurringBuyOrderResponse>(GetUri("api/v5/tradingBot/recurring/pause"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Restart recurring buy.
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxRecurringBuyOrderResponse>> RestartAsync(long algoOrderId, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
        };

        return ProcessOneRequestAsync<OkxRecurringBuyOrderResponse>(GetUri("api/v5/tradingBot/recurring/restart"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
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
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
            { "recurringList", BodyArray(recurringList, item => item with { }, nameof(recurringList)) },
        };

        return ProcessOneRequestAsync<OkxRecurringBuyOrderResponse>(GetUri("api/v5/tradingBot/recurring/amend-price-range"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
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
