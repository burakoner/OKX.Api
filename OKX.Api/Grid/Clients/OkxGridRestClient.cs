namespace OKX.Api.Grid;

/// <summary>
/// OKX Rest Api Grid Trading Client
/// </summary>
public class OkxGridRestClient(OkxRestApiClient root) : OkxBaseRestClient(root)
{
    // Unlike placement/amendment/stops, these mutations do not document a per-item status.
    private async Task<RestCallResult<T>> SendGridCommandAsync<T>(string action, ParameterCollection parameters,
        long algoOrderId, CancellationToken ct, Func<JObject, bool>? validate = null) where T : class
    {
        var result = await SendAcknowledgementRequestAsync(GetUri("api/v5/tradingBot/grid/" + action), parameters, ct)
            .ConfigureAwait(false);
        var raw = result.Raw ?? "";
        if (!result.Success) return new(result.Request, result.Response, raw, result.Error);

        var envelope = result.Data as JObject;
        var hasCode = OkxResponseCode.TryRead(envelope?["code"], out var code);
        var error = hasCode && code != 0 ? CreateServerError(code, (envelope?["msg"] as JValue)?.Value as string, null) : null;
        // OKX returns usable funding limits inside these two HTTP 200 errors.
        var fundingError = action == "amend-algo-basic-param" && code is 55124 or 55186;
        if (hasCode && code is not (0 or 1 or 2) && !fundingError)
            return new(result.Request, result.Response, raw, error!);

        RestCallResult<T> Unconfirmed()
        {
            const string warning = "Unconfirmed OKX Grid outcome. Reconcile the strategy before retrying.";
            return new(result.Request, result.Response, raw,
                error is null ? new ServerError(warning) : new ServerError(code, $"{error.Message} {warning}"));
        }

        if (!hasCode || envelope?["data"] is not JArray { Count: 1 } rows || rows[0] is not JObject row)
            return Unconfirmed();
        var status = 0;
        if (row["sCode"] is { } statusToken && !OkxResponseCode.TryRead(statusToken, out status))
            return Unconfirmed();
        var matches = row["algoId"] is JValue { Value: string id } && id == algoOrderId.ToOkxString();
        if (status != 0 && code is 0 or 1 && (matches || row["algoId"] is null or JValue { Value: null or "" }))
            return new(result.Request, result.Response, raw, CreateServerError(status,
                (row["sMsg"] as JValue)?.Value as string, (row["subCode"] as JValue)?.Value as string));
        if (!matches || code is 1 or 2 || validate?.Invoke(row) == false) return Unconfirmed();

        try
        {
            var item = row.ToObject<T>(JsonSerializer.Create(SerializerOptions.WithConverters));
            return item is null ? Unconfirmed() : new(result.Request, result.Response, item, raw, error);
        }
        catch (Exception ex) when (ex is JsonException or OverflowException or InvalidCastException or FormatException)
        {
            return Unconfirmed();
        }
    }

    private static bool ValidAmount(JToken? token, bool optional = false)
    {
        if (token is null or JValue { Value: "" }) return optional;
        if (token is not JValue { Value: string text } ||
            !decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount))
            return false;
        // Decimal.TryParse can silently round an amount or turn a very small withdrawal into zero.
        static string Normalize(string value) =>
            (value.Contains(".") ? value.TrimEnd('0').TrimEnd('.') : value).TrimStart('0');
        return Normalize(text) == Normalize(amount.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Place grid algo order
    /// </summary>
    /// <param name="request">Request Object</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxGridPlaceOrderResponse>> PlaceOrderAsync(OkxGridPlaceOrderRequest request, CancellationToken ct = default)
        => PlaceOrderAsync(
        request.InstrumentId,
        request.AlgoOrderType,
        request.MaximumPrice,
        request.MinimumPrice,
        request.GridNumber,
        request.GridRunType,
        request.TakeProfitTriggerPrice,
        request.StopLossTriggerPrice,
        string.IsNullOrEmpty(request.AlgoClientOrderId) ? null : request.AlgoClientOrderId,
        request.ProfitSharingRatio,
        request.TriggerParameters,
        request.QuoteSize,
        request.BaseSize,
        request.Size,
        request.ContractGridDirection,
        request.Leverage,
        request.BasePosition,
        request.TakeProfitRatio,
        request.StopLossRatio,
        request.TradeQuoteCurrency,
        ct);

    /// <summary>
    /// Place grid algo order
    /// </summary>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT-SWAP</param>
    /// <param name="algoOrderType">Algo order type</param>
    /// <param name="maximumPrice">Upper price of price range</param>
    /// <param name="minimumPrice">Lower price of price range</param>
    /// <param name="gridNumber">Grid quantity</param>
    /// <param name="gridRunType">Grid type</param>
    /// <param name="takeProfitTriggerPrice">TP tigger price. Applicable to Spot grid/Contract grid</param>
    /// <param name="stopLossTriggerPrice">SL tigger price. Applicable to Spot grid/Contract grid</param>
    /// <param name="algoClientOrderId">Client-supplied Algo ID. A combination of case-sensitive alphanumerics, all numbers, or all letters of up to 32 characters.</param>
    /// <param name="profitSharingRatio">Profit sharing ratio, it only supports these values. 0.1 represents 10%</param>
    /// <param name="triggerParameters">Trigger Parameters. Applicable to Spot grid/Contract grid</param>
    /// <param name="quoteSize">Invest amount for quote currency. Either quoteSz or baseSz is required</param>
    /// <param name="baseSize">Invest amount for base currency. Either quoteSz or baseSz is required</param>
    /// <param name="size">Used margin based on USDT</param>
    /// <param name="contractGridDirection">Contract grid type</param>
    /// <param name="leverage">Leverage</param>
    /// <param name="basePosition">Whether or not open a position when the strategy activates. Default is false. Neutral contract grid should omit the parameter</param>
    /// <param name="takeProfitRatio">Take profit ratio, 0.1 represents 10%</param>
    /// <param name="stopLossRatio">Stop loss ratio, 0.1 represents 10%</param>
    /// <param name="tradeQuoteCurrency">The quote currency for trading. Only applicable to SPOT. The default value is the quote currency of instId, e.g.USD for BTC-USD.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxGridPlaceOrderResponse>> PlaceOrderAsync(
        string instrumentId,
        OkxGridAlgoOrderType algoOrderType,
        decimal maximumPrice,
        decimal minimumPrice,
        decimal gridNumber,
        OkxGridRunType? gridRunType = null,
        decimal? takeProfitTriggerPrice = null,
        decimal? stopLossTriggerPrice = null,
        string? algoClientOrderId = null,
        decimal? profitSharingRatio = null,
        IEnumerable<OkxGridTriggerParametersRequest>? triggerParameters = null,

        // Spot Grid Order
        decimal? quoteSize = null,
        decimal? baseSize = null,

        // Contract Grid Order
        decimal? size = null,
        OkxGridContractDirection? contractGridDirection = null,
        decimal? leverage = null,
        bool? basePosition = null,
        decimal? takeProfitRatio = null,
        decimal? stopLossRatio = null,

        // Trade Quote Currency
        string? tradeQuoteCurrency = null,

        // Cancellation Token
        CancellationToken ct = default)
    {
        ValidateProduct(instrumentId, algoOrderType);
        ValidateRange(minimumPrice, maximumPrice, gridNumber);
        if (gridRunType.HasValue && !Enum.IsDefined(typeof(OkxGridRunType), gridRunType.Value))
            throw new ArgumentOutOfRangeException(nameof(gridRunType));
        if (profitSharingRatio is not (null or 0 or 0.1m or 0.2m or 0.3m))
            throw new ArgumentOutOfRangeException(nameof(profitSharingRatio));
        if (algoClientOrderId != null && !Regex.IsMatch(algoClientOrderId, @"\A[A-Za-z0-9]{1,32}\z"))
            throw new ArgumentException("Use 1–32 alphanumeric characters.", nameof(algoClientOrderId));
        if (algoOrderType == OkxGridAlgoOrderType.SpotGrid)
        {
            if (quoteSize is not > 0 && baseSize is not > 0 || quoteSize is < 0 || baseSize is < 0)
                throw new ArgumentException("Supply a spot investment in quote and/or base currency.");
            if (size.HasValue || contractGridDirection.HasValue || leverage.HasValue || basePosition.HasValue ||
                takeProfitRatio.HasValue || stopLossRatio.HasValue)
                throw new ArgumentException("Contract grid parameters cannot be sent with a spot grid.");
        }
        else
        {
            if (size is not > 0 || leverage is not > 0 || !contractGridDirection.HasValue ||
                !Enum.IsDefined(typeof(OkxGridContractDirection), contractGridDirection.Value))
                throw new ArgumentException("Contract grids require a size, leverage and direction.");
            if (contractGridDirection == OkxGridContractDirection.Neutral && basePosition.HasValue)
                throw new ArgumentException("Omit basePos for neutral contract grids.", nameof(basePosition));
            if (quoteSize.HasValue || baseSize.HasValue || tradeQuoteCurrency != null)
                throw new ArgumentException("Spot grid parameters cannot be sent with a contract grid.");
        }

        var parameters = new ParameterCollection {
            { "instId", instrumentId },
            { "maxPx", maximumPrice.ToOkxString() },
            { "minPx", minimumPrice.ToOkxString() },
            { "gridNum", gridNumber.ToString("0", CultureInfo.InvariantCulture) },
        };
        parameters.AddEnum("algoOrdType", algoOrderType);
        parameters.AddOptionalEnum("runType", gridRunType);
        parameters.AddOptional("tpTriggerPx", takeProfitTriggerPrice?.ToOkxString());
        parameters.AddOptional("slTriggerPx", stopLossTriggerPrice?.ToOkxString());
        parameters.AddOptional("algoClOrdId", algoClientOrderId);
        parameters.AddOptional("profitSharingRatio", profitSharingRatio?.ToOkxString());
        if (triggerParameters != null)
            parameters.Add("triggerParams", BodyArray(triggerParameters, item => CopyTrigger(item, algoOrderType)));

        // Spot Grid Order
        parameters.AddOptional("quoteSz", quoteSize?.ToOkxString());
        parameters.AddOptional("baseSz", baseSize?.ToOkxString());

        // Contract Grid Order
        parameters.AddOptional("sz", size?.ToOkxString());
        parameters.AddOptionalEnum("direction", contractGridDirection);
        parameters.AddOptional("lever", leverage?.ToOkxString());
        parameters.AddOptional("basePos", basePosition);
        parameters.AddOptional("tpRatio", takeProfitRatio?.ToOkxString());
        parameters.AddOptional("slRatio", stopLossRatio?.ToOkxString());

        // Trade Quote Currency
        parameters.AddOptional("tradeQuoteCcy", tradeQuoteCurrency);

        // Broker ID
        parameters.AddOptional("tag", OkxConstants.BrokerId);

        return SendOrderCommandAsync<OkxGridPlaceOrderResponse>("api/v5/tradingBot/grid/order-algo", parameters,
            new(null, algoClientOrderId), ct);
    }

    /// <summary>
    /// Amend grid algo order.
    /// Supported contract grid algo order amendment.
    /// </summary>
    /// <param name="request">Request Object</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxGridOrderAmendResponse>> AmendOrderAsync(OkxGridOrderAmendRequest request, CancellationToken ct = default)
        => AmendOrderAsync(request, request.TriggerParameters, ct);

    /// <summary>
    /// Amend grid algo order.
    /// Supported contract grid algo order amendment.
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT-SWAP</param>
    /// <param name="stopLossTriggerPrice">SL tigger price. Applicable to Spot grid/Contract grid</param>
    /// <param name="takeProfitTriggerPrice">TP tigger price. Applicable to Spot grid/Contract grid</param>
    /// <param name="takeProfitRatio">Take profit ratio, 0.1 represents 10%, only applicable to contract grid. if it is set "" means take-profit ratio is canceled.</param>
    /// <param name="stopLossRatio">Stop loss ratio, 0.1 represents 10%, only applicable to contract grid`. if it is set "" means stop-loss ratio is canceled.</param>
    /// <param name="triggerParameters">Trigger Parameters. Applicable to Spot grid/Contract grid</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxGridOrderAmendResponse>> AmendOrderAsync(
        long algoOrderId,
        string instrumentId,
        decimal? stopLossTriggerPrice = null,
        decimal? takeProfitTriggerPrice = null,
        decimal? takeProfitRatio = null,
        decimal? stopLossRatio = null,
        IEnumerable<OkxGridOrderAmendRequestTriggerParameters>? triggerParameters = null,
        CancellationToken ct = default)
        => AmendOrderAsync(new OkxGridOrderAmendRequest
        {
            AlgoOrderId = algoOrderId,
            InstrumentId = instrumentId,
            StopLossTriggerPrice = stopLossTriggerPrice,
            TakeProfitTriggerPrice = takeProfitTriggerPrice,
            TakeProfitRatio = takeProfitRatio,
            StopLossRatio = stopLossRatio
        }, triggerParameters, ct);

    private Task<RestCallResult<OkxGridOrderAmendResponse>> AmendOrderAsync(OkxGridOrderAmendRequest request,
        IEnumerable<OkxGridOrderAmendRequestTriggerParameters>? triggers, CancellationToken ct)
    {
        OkxOrderInput.RequireTarget(request.AlgoOrderId, null);
        if (string.IsNullOrWhiteSpace(request.InstrumentId)) throw new ArgumentException("Supply an instrument ID.", nameof(request));
        if (request.TopUpAmount is <= 0) throw new ArgumentOutOfRangeException(nameof(request.TopUpAmount));
        if (request.TopUpAmount.HasValue && (request.TakeProfitRatio.HasValue || request.StopLossRatio.HasValue ||
            request.ClearTakeProfitRatio || request.ClearStopLossRatio))
            throw new ArgumentException("Cannot mix a spot top-up with contract grid ratios.", nameof(request));
        var parameters = new ParameterCollection();

        void AddProtection(string name, decimal? value, bool clear)
        {
            if (clear && value.HasValue) throw new ArgumentException("Cannot set and cancel the same field.", name);
            if (clear) parameters.Add(name, "");
            else parameters.AddOptional(name, value?.ToOkxString());
        }

        AddProtection("slTriggerPx", request.StopLossTriggerPrice, request.ClearStopLossTriggerPrice);
        AddProtection("tpTriggerPx", request.TakeProfitTriggerPrice, request.ClearTakeProfitTriggerPrice);
        AddProtection("tpRatio", request.TakeProfitRatio, request.ClearTakeProfitRatio);
        AddProtection("slRatio", request.StopLossRatio, request.ClearStopLossRatio);
        parameters.AddOptional("topUpAmt", request.TopUpAmount?.ToOkxString());
        if (triggers != null)
            parameters.Add("triggerParams", BodyArray(triggers, item =>
            {
                ValidateTrigger(item.TriggerAction, item.TriggerStrategy, item.TriggerPrice, item.SpotAlgoStopType,
                    item.ContractAlgoStopType, null);
                return item with { };
            }, requiredField: parameters.Count == 0 ? "triggerParams" : null));
        else if (parameters.Count == 0)
            throw new ArgumentException("Supply a Grid amendment.", nameof(request));

        parameters.Add("algoId", request.AlgoOrderId.ToOkxString());
        parameters.Add("instId", request.InstrumentId);
        return SendOrderCommandAsync<OkxGridOrderAmendResponse>("api/v5/tradingBot/grid/amend-order-algo", parameters,
            new(request.AlgoOrderId, null), ct);
    }

    /// <summary>
    /// Amend grid algo order basic parameters.
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="minimumPrice">Minimum price range</param>
    /// <param name="maximumPrice">Maximum price range</param>
    /// <param name="gridNumber">Grid quantity</param>
    /// <param name="topupAmount">Contract grid only. Omission or zero lets OKX automatically top up the required amount.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxGridBasicParameterAmendResponse>> AmendBasicParametersAsync(
        long algoOrderId,
        decimal minimumPrice,
        decimal maximumPrice,
        int gridNumber,
        decimal? topupAmount = null,
        CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoOrderId, null);
        ValidateRange(minimumPrice, maximumPrice, gridNumber);
        if (topupAmount is < 0) throw new ArgumentOutOfRangeException(nameof(topupAmount));
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
            { "minPx", minimumPrice.ToOkxString() },
            { "maxPx", maximumPrice.ToOkxString() },
            { "gridNum", gridNumber.ToOkxString() },
        };
        parameters.AddOptional("topupAmount", topupAmount?.ToOkxString());

        return SendGridCommandAsync<OkxGridBasicParameterAmendResponse>("amend-algo-basic-param", parameters, algoOrderId, ct,
            row => ValidAmount(row["maxTopupAmount"], optional: true) && ValidAmount(row["requiredTopupAmount"], optional: true));
    }

    /// <summary>
    /// Stop one grid. Supply only the stop type matching its product. For 1–10 stops use StopOrdersAsync.
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT-SWAP</param>
    /// <param name="algoOrderType">Algo order type</param>
    /// <param name="spotAlgoStopType">Spot Grid Algo Stop Type</param>
    /// <param name="contractAlgoStopType">Contract Grid Algo Stop Type</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxGridOrderStopResponse>> StopOrderAsync(
        long algoOrderId,
        string instrumentId,
        OkxGridAlgoOrderType algoOrderType,
        OkxGridSpotAlgoStopType? spotAlgoStopType = null,
        OkxGridContractAlgoStopType? contractAlgoStopType = null,
        CancellationToken ct = default)
    {
        var order = new OkxGridOrderStopRequest
        {
            AlgoOrderId = algoOrderId, InstrumentId = instrumentId, AlgoOrderType = algoOrderType,
            SpotAlgoStopType = spotAlgoStopType, ContractAlgoStopType = contractAlgoStopType
        };
        var parameters = new ParameterCollection();
        parameters.SetBody(new[] { StopItem(order) });
        return SendOrderCommandAsync<OkxGridOrderStopResponse>("api/v5/tradingBot/grid/stop-order-algo", parameters,
            new(algoOrderId, null), ct);
    }

    /// <summary>Stop 1–10 distinct grids. Inspect Data and reconcile partial outcomes before retrying.</summary>
    public Task<RestCallResult<List<OkxGridOrderStopResponse>>> StopOrdersAsync(
        IEnumerable<OkxGridOrderStopRequest> orders, CancellationToken ct = default)
    {
        if (orders is null) throw new ArgumentNullException(nameof(orders));
        if (ct.IsCancellationRequested)
            return Task.FromResult(new RestCallResult<List<OkxGridOrderStopResponse>>(new CancellationRequestedError()));
        var pending = new HashSet<long>();
        var items = new List<object>();
        foreach (var order in orders)
        {
            if (items.Count == 10 || order is null || !pending.Add(order.AlgoOrderId))
                throw new ArgumentException("Supply 1–10 distinct Grid stops.", nameof(orders));
            items.Add(StopItem(order));
        }
        if (items.Count == 0) throw new ArgumentException("Supply at least one Grid stop.", nameof(orders));
        var parameters = new ParameterCollection();
        parameters.SetBody(items.ToArray());
        return SendBotStopsAsync<OkxGridOrderStopResponse>("api/v5/tradingBot/grid/stop-order-algo", parameters, pending, ct);
    }

    private static object StopItem(OkxGridOrderStopRequest order)
    {
        OkxOrderInput.RequireTarget(order.AlgoOrderId, null);
        ValidateProduct(order.InstrumentId, order.AlgoOrderType);
        ValidateStopType(order.SpotAlgoStopType, order.ContractAlgoStopType, order.AlgoOrderType);
        if (order.SpotAlgoStopType is null && order.ContractAlgoStopType is null)
            throw new ArgumentException("Select an explicit stop type.", nameof(order));

        return new
        {
            algoId = order.AlgoOrderId.ToOkxString(),
            instId = order.InstrumentId,
            algoOrdType = MapConverter.GetString(order.AlgoOrderType),
            stopType = order.SpotAlgoStopType.HasValue
                ? MapConverter.GetString(order.SpotAlgoStopType) : MapConverter.GetString(order.ContractAlgoStopType)
        };
    }

    private static void ValidateRange(decimal minimumPrice, decimal maximumPrice, decimal gridNumber)
    {
        if (minimumPrice <= 0 || maximumPrice <= minimumPrice)
            throw new ArgumentException("Supply an increasing positive price range.");
        if (gridNumber <= 0 || decimal.Truncate(gridNumber) != gridNumber)
            throw new ArgumentOutOfRangeException(nameof(gridNumber), "Use a positive integer grid count.");
    }

    private static OkxGridTriggerParametersRequest CopyTrigger(OkxGridTriggerParametersRequest item, OkxGridAlgoOrderType product)
    {
        ValidateTrigger(item.TriggerAction, item.TriggerStrategy, item.TriggerPrice, item.SpotAlgoStopType,
            item.ContractAlgoStopType, product);
        if (item.TriggerStrategy != OkxGridTriggerStrategy.RSI &&
            (item.TimeFrame.HasValue || item.Threshold != null || item.TriggerCondition.HasValue || item.TimePeriod != null))
            throw new ArgumentException("RSI parameters require an RSI trigger.");
        if (item.TimeFrame.HasValue && !Enum.IsDefined(typeof(OkxGridAlgoTimeFrame), item.TimeFrame.Value) ||
            item.TriggerCondition.HasValue && !Enum.IsDefined(typeof(OkxGridAlgoTriggerCondition), item.TriggerCondition.Value) ||
            item.TimePeriod is not (null or "14") ||
            item.Threshold != null && (!int.TryParse(item.Threshold, NumberStyles.None, CultureInfo.InvariantCulture,
                out var threshold) || threshold is < 1 or > 100))
            throw new ArgumentException("Invalid Grid RSI trigger parameters.");
        return item with { };
    }

    private static void ValidateTrigger(OkxGridAlgoTriggerAction action, OkxGridTriggerStrategy strategy, string? price,
        OkxGridSpotAlgoStopType? spot, OkxGridContractAlgoStopType? contract, OkxGridAlgoOrderType? product)
    {
        if (!Enum.IsDefined(typeof(OkxGridAlgoTriggerAction), action) || !Enum.IsDefined(typeof(OkxGridTriggerStrategy), strategy))
            throw new ArgumentException("Supply the trigger action and strategy.");
        if (!string.IsNullOrEmpty(price) && strategy != OkxGridTriggerStrategy.Price)
            throw new ArgumentException("A trigger price is only valid for a price trigger.");
        if (action != OkxGridAlgoTriggerAction.Stop && (spot.HasValue || contract.HasValue))
            throw new ArgumentException("A stop type is only valid for a stop trigger.");
        ValidateStopType(spot, contract, product);
    }

    private static void ValidateProduct(string instrumentId, OkxGridAlgoOrderType product)
    {
        if (string.IsNullOrWhiteSpace(instrumentId)) throw new ArgumentException("Supply an instrument ID.", nameof(instrumentId));
        if (product is not (OkxGridAlgoOrderType.SpotGrid or OkxGridAlgoOrderType.ContractGrid))
            throw new ArgumentOutOfRangeException(nameof(product));
    }

    private static void ValidateStopType(OkxGridSpotAlgoStopType? spot, OkxGridContractAlgoStopType? contract,
        OkxGridAlgoOrderType? product)
    {
        if (spot.HasValue && (contract.HasValue || product == OkxGridAlgoOrderType.ContractGrid ||
                !Enum.IsDefined(typeof(OkxGridSpotAlgoStopType), spot.Value)) ||
            contract.HasValue && (product == OkxGridAlgoOrderType.SpotGrid ||
                !Enum.IsDefined(typeof(OkxGridContractAlgoStopType), contract.Value)))
            throw new ArgumentException("Supply only a stop type matching the Grid product.");
    }

    /// <summary>
    /// Close position for contract grid. Close position when the contract grid stop type is 'keep position'.
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="marketClose">Market close all the positions or not. true: Market close all position, false：Close part of position</param>
    /// <param name="size">Number of contracts. Required for partial closes, omit for market close.</param>
    /// <param name="price">Order price. Required for partial closes, omit for market close.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxGridOrderCloseResponse>> ClosePositionAsync(
        long algoOrderId,
        bool marketClose,
        decimal? size = null,
        decimal? price = null,
        CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoOrderId, null);
        if (marketClose ? size.HasValue || price.HasValue : size is not > 0 || price is not > 0)
            throw new ArgumentException("Supply positive size and price only for a partial close. Market close closes all positions.");
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
            { "mktClose", marketClose },
        };
        parameters.AddOptional("sz", size?.ToOkxString());
        parameters.AddOptional("px", price?.ToOkxString());

        return SendGridCommandAsync<OkxGridOrderCloseResponse>("close-position", parameters, algoOrderId, ct,
            row => row["ordId"] is JValue { Value: string id } && (marketClose ? id == "" :
                long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var orderId) &&
                orderId > 0 && id == orderId.ToOkxString()));
    }

    /// <summary>
    /// Cancel close position order for contract grid
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="orderId">Close position order ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxGridOrderCloseResponse>> CancelClosePositionAsync(
        long algoOrderId,
        long orderId,
        CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoOrderId, null);
        OkxOrderInput.RequireTarget(orderId, null);
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
            { "ordId", orderId.ToOkxString() },
        };

        return SendGridCommandAsync<OkxGridOrderCloseResponse>("cancel-close-order", parameters, algoOrderId, ct,
            row => row["ordId"] is JValue { Value: string id } && id == orderId.ToOkxString());
    }

    /// <summary>
    /// Copy grid algo order.
    /// </summary>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT</param>
    /// <param name="algoOrderType">Algo order type</param>
    /// <param name="sourceAlgoOrderId">Lead algo order ID to follow and copy from</param>
    /// <param name="quoteSize">Quote currency investment amount. Only applicable to spot grid.</param>
    /// <param name="leverage">Leverage. Only applicable to contract grid.</param>
    /// <param name="autoReserve">Whether to auto-reserve margin. Only applicable to contract grid.</param>
    /// <param name="size">Total investment amount in USDT. Required when autoReserve is true. Only applicable to contract grid.</param>
    /// <param name="actualMarginSize">Actual margin. Required when autoReserve is false. Only applicable to contract grid.</param>
    /// <param name="extraMarginSize">Extra margin reserved. Only applicable to contract grid.</param>
    /// <param name="algoClientOrderId">Client-supplied Algo ID.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxGridPlaceOrderResponse>> CopyOrderAsync(
        string instrumentId,
        OkxGridAlgoOrderType algoOrderType,
        long sourceAlgoOrderId,
        decimal? quoteSize = null,
        decimal? leverage = null,
        bool? autoReserve = null,
        decimal? size = null,
        decimal? actualMarginSize = null,
        decimal? extraMarginSize = null,
        string? algoClientOrderId = null,
        CancellationToken ct = default)
    {
        ValidateProduct(instrumentId, algoOrderType);
        OkxOrderInput.RequireTarget(sourceAlgoOrderId, algoClientOrderId);
        if (algoOrderType == OkxGridAlgoOrderType.SpotGrid)
        {
            if (quoteSize is <= 0 || leverage.HasValue || autoReserve.HasValue || size.HasValue ||
                actualMarginSize.HasValue || extraMarginSize.HasValue)
                throw new ArgumentException("Only quote investment is supported for a spot grid copy.");
        }
        else if (quoteSize.HasValue || leverage is <= 0 || extraMarginSize is < 0 || actualMarginSize is <= 0 || size is <= 0 ||
            autoReserve == true && (!size.HasValue || actualMarginSize.HasValue || extraMarginSize.HasValue) ||
            autoReserve == false && (!actualMarginSize.HasValue || size.HasValue))
            throw new ArgumentException("Use size for auto-reserve or actual margin and optional extra margin for manual reserve.");

        var parameters = new ParameterCollection {
            { "instId", instrumentId },
            { "sourceAlgoId", sourceAlgoOrderId.ToOkxString() },
        };
        parameters.AddEnum("algoOrdType", algoOrderType);
        parameters.AddOptional("quoteSz", quoteSize?.ToOkxString());
        parameters.AddOptional("lever", leverage?.ToOkxString());
        parameters.AddOptional("autoReserve", autoReserve);
        parameters.AddOptional("sz", size?.ToOkxString());
        parameters.AddOptional("actualMarginSz", actualMarginSize?.ToOkxString());
        parameters.AddOptional("extraMarginSz", extraMarginSize?.ToOkxString());
        parameters.AddOptional("algoClOrdId", algoClientOrderId);
        parameters.AddOptional("tag", OkxConstants.BrokerId);

        return SendOrderCommandAsync<OkxGridPlaceOrderResponse>("api/v5/tradingBot/grid/copy-order-algo", parameters,
            new(null, algoClientOrderId), ct);
    }

    /// <summary>
    /// Instant trigger grid algo order
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxGridOrderTriggerResponse>> TriggerOrderAsync(
        long algoOrderId,
        CancellationToken ct = default)
        => TriggerAsync(algoOrderId, null, ct);

    /// <summary>Instantly trigger a spot grid with an explicit top-up amount.</summary>
    public Task<RestCallResult<OkxGridOrderTriggerResponse>> TriggerOrderWithTopUpAsync(
        long algoOrderId, decimal topUpAmount, CancellationToken ct = default)
        => TriggerAsync(algoOrderId, topUpAmount, ct);

    private Task<RestCallResult<OkxGridOrderTriggerResponse>> TriggerAsync(
        long algoOrderId, decimal? topUpAmount, CancellationToken ct)
    {
        OkxOrderInput.RequireTarget(algoOrderId, null);
        if (topUpAmount is <= 0) throw new ArgumentOutOfRangeException(nameof(topUpAmount));
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
        };
        parameters.AddOptional("topUpAmt", topUpAmount?.ToOkxString());

        return SendGridCommandAsync<OkxGridOrderTriggerResponse>("order-instant-trigger", parameters, algoOrderId, ct);
    }

    /// <summary>
    /// Get grid algo order list
    /// </summary>
    /// <param name="algoOrderType">Algo order type</param>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT-SWAP</param>
    /// <param name="instrumentType"></param>
    /// <param name="after">Pagination of data to return records earlier than the requested algoId.</param>
    /// <param name="before">Pagination of data to return records newer than the requested algoId.</param>
    /// <param name="limit">Number of results per request. The maximum is 100; The default is 100</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxGridOrder>>> GetOpenOrdersAsync(
        OkxGridAlgoOrderType algoOrderType,
        long? algoOrderId = null,
        string? instrumentId = null,
        OkxInstrumentType? instrumentType = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddEnum("algoOrdType", algoOrderType);
        parameters.AddOptionalEnum("instType", instrumentType);
        parameters.AddOptional("algoId", algoOrderId?.ToOkxString());
        parameters.AddOptional("instId", instrumentId);
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxGridOrder>(GetUri("api/v5/tradingBot/grid/orders-algo-pending"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Get grid algo order history
    /// </summary>
    /// <param name="algoOrderType">Algo order type</param>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT-SWAP</param>
    /// <param name="instrumentType"></param>
    /// <param name="after">Pagination of data to return records earlier than the requested algoId.</param>
    /// <param name="before">Pagination of data to return records newer than the requested algoId.</param>
    /// <param name="limit">Number of results per request. The maximum is 100; The default is 100</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxGridOrder>>> GetOrdersHistoryAsync(
        OkxGridAlgoOrderType algoOrderType,
        long? algoOrderId = null,
        string? instrumentId = null,
        OkxInstrumentType? instrumentType = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddEnum("algoOrdType", algoOrderType);
        parameters.AddOptionalEnum("instType", instrumentType);
        parameters.AddOptional("algoId", algoOrderId?.ToOkxString());
        parameters.AddOptional("instId", instrumentId);
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxGridOrder>(GetUri("api/v5/tradingBot/grid/orders-algo-history"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Get grid algo order details
    /// </summary>
    /// <param name="algoOrderType">Algo order type</param>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxGridOrder>> GetOrderAsync(
        OkxGridAlgoOrderType algoOrderType,
        long algoOrderId,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId}
        };
        parameters.AddEnum("algoOrdType", algoOrderType);

        return ProcessOneRequestAsync<OkxGridOrder>(GetUri("api/v5/tradingBot/grid/orders-algo-details"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Get grid algo sub orders
    /// </summary>
    /// <param name="algoOrderType">Algo order type</param>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="type">Sub order state</param>
    /// <param name="groupId">Group ID</param>
    /// <param name="after">Pagination of data to return records earlier than the requested algoId.</param>
    /// <param name="before">Pagination of data to return records newer than the requested algoId.</param>
    /// <param name="limit">Number of results per request. The maximum is 100; The default is 100</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxGridAlgoSubOrder>>> GetSubOrdersAsync(
        OkxGridAlgoOrderType algoOrderType,
        long algoOrderId,
        OkxGridAlgoSubOrderType type,
        string? groupId = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
        };
        parameters.AddEnum("algoOrdType", algoOrderType);
        parameters.AddEnum("type", type);
        parameters.AddOptional("groupId", groupId);
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxGridAlgoSubOrder>(GetUri("api/v5/tradingBot/grid/sub-orders"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Get grid algo order positions
    /// </summary>
    /// <param name="algoOrderType">Algo order type</param>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxGridAlgoPosition>>> GetPositionsAsync(
        OkxGridAlgoOrderType algoOrderType,
        long algoOrderId,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() }
        };
        parameters.AddEnum("algoOrdType", algoOrderType);

        return ProcessListRequestAsync<OkxGridAlgoPosition>(GetUri("api/v5/tradingBot/grid/positions"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Spot/Moon grid withdraw income
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxGridWithdrawIncome>> WithdrawIncomeAsync(
        long algoOrderId,
        CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoOrderId, null);
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() }
        };

        return SendGridCommandAsync<OkxGridWithdrawIncome>("withdraw-income", parameters, algoOrderId, ct,
            row => ValidAmount(row["profit"]));
    }

    /// <summary>
    /// Compute margin balance
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="type">Adjust margin balance type</param>
    /// <param name="quantity">Adjust margin balance amount. Default is zero.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxGridComputedMarginBalance>> ComputeMarginBalanceAsync(
        long algoOrderId,
        OkxAccountMarginAddReduce type,
        decimal quantity,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
            { "amt", quantity.ToOkxString() },
        };
        parameters.AddEnum("type", type);

        return ProcessOneRequestAsync<OkxGridComputedMarginBalance>(GetUri("api/v5/tradingBot/grid/compute-margin-balance"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Adjust margin balance
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="type">Adjust margin balance type</param>
    /// <param name="quantity">	Adjust margin balance amount. Either quantity or percent is required.</param>
    /// <param name="percent">Adjust margin balance percentage</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxGridMarginOrderResponse>> AdjustMarginBalanceAsync(
        long algoOrderId,
        OkxAccountMarginAddReduce type,
        decimal? quantity = null,
        decimal? percent = null,
        CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoOrderId, null);
        if (type is not (OkxAccountMarginAddReduce.Add or OkxAccountMarginAddReduce.Reduce))
            throw new ArgumentOutOfRangeException(nameof(type));
        if (quantity.HasValue == percent.HasValue || quantity is <= 0 || percent is <= 0)
            throw new ArgumentException("Specify either a positive amount or a positive percentage.");
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
        };
        parameters.AddEnum("type", type);
        parameters.AddOptional("amt", quantity?.ToOkxString());
        parameters.AddOptional("percent", percent?.ToOkxString());

        return SendGridCommandAsync<OkxGridMarginOrderResponse>("margin-balance", parameters, algoOrderId, ct);
    }

    /// <summary>
    /// Add investment. OKX describes the operation as contract-only but labels the optional
    /// reinvestment flag spot-only. Check strategy eligibility before sending.
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="amount">The amount is going to be added</param>
    /// <param name="allowReinvestProfit">Whether reinvesting profits, only applicable to spot grid. true or false. The default is true.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<long?>> AddInvestmentAsync(long algoOrderId, decimal amount, bool? allowReinvestProfit = null, CancellationToken ct = default)
    {
        OkxOrderInput.RequireTarget(algoOrderId, null);
        OkxOrderInput.RequirePositive(amount, nameof(amount));
        var parameters = new ParameterCollection {
            { "algoId", algoOrderId.ToOkxString() },
            { "amt", amount.ToOkxString() },
        };
        parameters.AddOptional("allowReinvestProfit", allowReinvestProfit?.ToString().ToLowerInvariant());

        var result = await SendGridCommandAsync<OkxGridAlgoIdContainer>("adjust-investment", parameters, algoOrderId, ct)
            .ConfigureAwait(false);
        return new(result.Request, result.Response, result.Data?.Payload, result.Raw ?? "", result.Error);
    }

    /// <summary>
    /// Get grid AI parameter (public). Authentication is not required for this public endpoint.
    /// </summary>
    /// <param name="algoOrderType">Algo order type</param>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT-SWAP</param>
    /// <param name="direction">Contract grid type. Required in the case of contract_grid</param>
    /// <param name="duration">Back testing duration. The default is 7D for Spot grid,180D for Moon grid. Only 7D is available for Contract grid</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxGridAiParameter>> GetAIParameterAsync(
        OkxGridAlgoOrderType algoOrderType,
        string instrumentId,
        OkxGridContractDirection? direction = null,
        OkxGridBackTestingDuration? duration = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "instId", instrumentId },
        };
        parameters.AddEnum("algoOrdType", algoOrderType);
        parameters.AddOptionalEnum("direction", direction);
        parameters.AddOptionalEnum("duration", duration);

        return ProcessOneRequestAsync<OkxGridAiParameter>(GetUri("api/v5/tradingBot/grid/ai-param"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// Compute min investment (public). Authentication is not required for this public endpoint.
    /// </summary>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT-SWAP</param>
    /// <param name="algoOrderType">Algo order type</param>
    /// <param name="maximumPrice">Upper price of price range</param>
    /// <param name="minimumPrice">	Lower price of price range</param>
    /// <param name="gridNumber">Grid quantity</param>
    /// <param name="gridRunType">Grid type</param>
    /// <param name="direction">Contract grid type. Only applicable to contract grid</param>
    /// <param name="leverage">Leverage. Only applicable to contract grid</param>
    /// <param name="basePosition">	Whether or not open a position when the strategy activates. Default is false. Neutral contract grid should omit the parameter. Only applicable to contract grid</param>
    /// <param name="investmentType">Investment type</param>
    /// <param name="triggerStrategy">Trigger stragety</param>
    /// <param name="investmentData">Invest Data</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxGridInvestment>> ComputeMinimumInvestmentAsync(
        string instrumentId,
        OkxGridAlgoOrderType algoOrderType,
        decimal maximumPrice,
        decimal minimumPrice,
        decimal gridNumber,
        OkxGridRunType? gridRunType,
        OkxGridContractDirection? direction = null,
        decimal? leverage = null,
        bool? basePosition = null,
        OkxGridInvestmentType? investmentType = null,
        OkxGridTriggerStrategy? triggerStrategy = null,
        IEnumerable<OkxGridInvestmentData>? investmentData = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "instId", instrumentId },
            { "maxPx", maximumPrice.ToOkxString() },
            { "minPx", minimumPrice.ToOkxString() },
            { "gridNum", gridNumber.ToOkxString() },
        };
        parameters.AddEnum("algoOrdType", algoOrderType);
        parameters.AddEnum("runType", gridRunType);
        parameters.AddOptionalEnum("direction", direction);
        parameters.AddOptional("lever", leverage?.ToOkxString());
        parameters.AddOptional("basePos", basePosition);
        parameters.AddOptionalEnum("investmentType", investmentType);
        parameters.AddOptionalEnum("triggerStrategy", triggerStrategy);
        parameters.AddOptional("investmentData", JsonConvert.SerializeObject(investmentData));

        return ProcessOneRequestAsync<OkxGridInvestment>(GetUri("api/v5/tradingBot/grid/min-investment"), HttpMethod.Post, ct, signed: false, bodyParameters: parameters);
    }

    /// <summary>
    /// RSI back testing (public). Authentication is not required for this public endpoint.
    /// </summary>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT-SWAP</param>
    /// <param name="timeframe">K-line type</param>
    /// <param name="threshold">Threshold. The value should be an integer between 1 to 100</param>
    /// <param name="timePeriod">Time Period. Default: 14</param>
    /// <param name="triggerCondition">	Trigger condition</param>
    /// <param name="duration">	Back testing duration.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<long?>> RsiBacktestAsync(
        string instrumentId,
        OkxGridAlgoTimeFrame timeframe,
        decimal threshold,
        int timePeriod,
        OkxGridAlgoTriggerCondition? triggerCondition = null,
        string duration = "1M",
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "instId", instrumentId },
            { "thold", threshold.ToOkxString() },
            { "timePeriod", timePeriod.ToOkxString() },
        };
        parameters.AddEnum("timeframe", timeframe);
        parameters.AddOptionalEnum("triggerCond", triggerCondition);
        parameters.AddOptional("duration", duration);

        var result = await ProcessOneRequestAsync<OkxGridTriggerNumberContainer>(GetUri("api/v5/tradingBot/public/rsi-back-testing"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
        if (!result) return new RestCallResult<long?>(result.Request, result.Response, result.Raw ?? "", result.Error);
        return new RestCallResult<long?>(result.Request, result.Response, result.Data.Payload, result.Raw ?? "", result.Error);
    }

    /// <summary>
    /// Authentication is not required for this public endpoint.
    /// Maximum grid quantity can be retrieved from this endpoint.Minimum grid quantity always is 2.
    /// </summary>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT</param>
    /// <param name="runType">Grid type</param>
    /// <param name="algoOrderType">Algo order type</param>
    /// <param name="maxPrice">Upper price of price range</param>
    /// <param name="minPrice">Lower price of price range</param>
    /// <param name="leverage">Leverage, it is required for contract grid</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<decimal?>> GetMaximumGridQuantityAsync(
        string instrumentId,
        OkxGridRunType runType,
        OkxGridAlgoOrderType algoOrderType,
        decimal maxPrice,
        decimal minPrice,
        decimal? leverage,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "instId", instrumentId },
            { "maxPx", maxPrice.ToOkxString() },
            { "minPx", minPrice.ToOkxString() },
        };
        parameters.AddEnum("runType", runType);
        parameters.AddEnum("algoOrdType", algoOrderType);
        parameters.AddOptional("lever", leverage);

        var result = await ProcessOneRequestAsync<OkxGridMaxQuantityContainer>(GetUri("api/v5/tradingBot/grid/grid-quantity"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
        if (!result) return new RestCallResult<decimal?>(result.Request, result.Response, result.Raw ?? "", result.Error);
        return new RestCallResult<decimal?>(result.Request, result.Response, result.Data.Payload, result.Raw ?? "", result.Error);
    }
}
