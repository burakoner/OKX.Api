namespace OKX.Api.Algo;

/// <summary>
/// OKX Rest Api Algo Trading Client
/// </summary>
public class OkxAlgoRestClient(OkxRestApiClient root) : OkxBaseRestClient(root)
{
    /// <summary>
    /// Place a conditional, OCO, standalone chase, trigger, trailing stop, TWAP, iceberg, or smart iceberg algo order.
    /// </summary>
    /// 
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="tradeMode">Trade Mode</param>
    /// <param name="orderSide">Order Side</param>
    /// <param name="algoOrderType">Algo Order Type</param>
    /// <param name="currency">Currency</param>
    /// <param name="positionSide">Position Side</param>
    /// <param name="size">Size</param>
    /// <param name="quantityType">Quantity Type</param>
    /// <param name="clientOrderId">Client-supplied Algo ID. A combination of case-sensitive alphanumerics, all numbers, or all letters of up to 32 characters.</param>
    /// <param name="closeFraction">Fraction of position to be closed when the algo order is triggered. The current contract accepts 1 only and requires either size or close fraction.</param>
    /// 
    /// <param name="tpTriggerPrice">Take Profit Trigger Price</param>
    /// <param name="tpTriggerPriceType">Take-profit trigger price type</param>
    /// <param name="tpOrderPrice">Take Profit Order Price</param>
    /// <param name="tpOrderKind">Take Profit Order Kind</param>
    /// <param name="slTriggerPrice">Stop Loss Trigger Price</param>
    /// <param name="slTriggerPriceType">Stop-loss trigger price. If you fill in this parameter, you should fill in the stop-loss order price.</param>
    /// <param name="slOrderPrice">Stop Loss Order Price</param>
    /// <param name="cancelOnClosePosition">Whether the TP/SL order placed by the user is associated with the corresponding position of the instrument. If it is associated, the TP/SL order will be cancelled when the position is fully closed; if it is not, the TP/SL order will not be affected when the position is fully closed.
    /// Valid values:
    /// true: Place a TP/SL order associated with the position
    /// false: Place a TP/SL order that is not associated with the position
    /// The default value is false. If true is passed in, users must pass reduceOnly = true as well, indicating that when placing a TP/SL order associated with a position, it must be a reduceOnly order.
    /// Only applicable to Single-currency margin and Multi-currency margin.</param>
    /// <param name="reduceOnly">Whether the order can only reduce the position size. The default is false.</param>
    /// 
    /// <param name="triggerPrice">Trigger Price</param>
    /// <param name="orderPrice">Order Price</param>
    /// <param name="triggerPriceType">Trigger Price Type</param>
    /// <param name="triggerOrderType">Trigger order type</param>
    /// <param name="attachedAlgoOrders">Attached TP/SL or trailing stop order info. Applicable to Spot and Futures mode/Multi-currency margin/Portfolio margin</param>
    /// <param name="advancedChaseParameters">Chase parameters required when a FUTURES or SWAP trigger order uses <see cref="OkxAlgoTriggerOrderType.Chase"/>.</param>
    /// 
    /// <param name="callbackRatio">Callback price ratio , e.g. 0.01</param>
    /// <param name="callbackSpread">Callback price variance</param>
    /// <param name="activePrice">Active price</param>
    /// 
    /// <param name="priceVariance">Legacy TWAP selector. For a percentage use PlaceTwapOrderAsync. Spread requires priceSpread.</param>
    /// <param name="priceSpread">Price Spread</param>
    /// <param name="sizeLimit">Average TWAP amount or minimum size per smart iceberg execution.</param>
    /// <param name="priceLimit">TWAP or smart iceberg price limit.</param>
    /// 
    /// <param name="timeInterval">TWAP execution interval in seconds.</param>
    /// <param name="limitOrderNumber">Number of limit-order splits. Required for smart iceberg orders.</param>
    /// <param name="aggressiveness">Execution aggressiveness. Required for smart iceberg orders.</param>
    /// <param name="smartIcebergTriggerParameters">Optional smart iceberg start triggers. An empty list starts the order immediately.</param>
    /// 
    /// <param name="chaseType">Chase type</param>
    /// <param name="chaseValue">Chase value.
    /// It represents distance from best bid/ask price when chaseType is distance.
    /// For USDT-margined contract, the unit is USDT.
    /// For USDC-margined contract, the unit is USDC.
    /// For Crypto-margined contract, the unit is USD.
    /// It represents ratio when chaseType is ratio. 0.1 represents 10%.
    /// The default value is 0.</param>
    /// <param name="maxChaseType">Maximum chase type. maxChaseTyep and maxChaseVal need to be used together or none of them.</param>
    /// <param name="maxChaseValue">Maximum chase value.
    /// It represents maximum distance when maxChaseType is distance.
    /// It represents ratio when maxChaseType is ratio. 0.1 represents 10%.</param>
    /// 
    /// <param name="tradeQuoteCurrency">The quote currency used for trading. Only applicable to SPOT. The default value is the quote currency of the instId, for example: for BTC-USD, the default is USD.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAlgoOrderResponse>> PlaceOrderAsync(

        // Common
        string instrumentId,
        OkxTradeMode tradeMode,
        OkxTradeOrderSide orderSide,
        OkxAlgoOrderType algoOrderType,
        string? currency = null,
        OkxTradePositionSide? positionSide = null,
        decimal? size = null,
        OkxTradeQuantityType? quantityType = null,
        string? clientOrderId = null,
        decimal? closeFraction = null,
        string? tradeQuoteCurrency = null,

        // Take Profit / Stop Loss
        decimal? tpTriggerPrice = null,
        OkxAlgoPriceType? tpTriggerPriceType = null,
        decimal? tpOrderPrice = null,
        OkxAlgoOrderKind? tpOrderKind = null,
        decimal? slTriggerPrice = null,
        OkxAlgoPriceType? slTriggerPriceType = null,
        decimal? slOrderPrice = null,
        bool? cancelOnClosePosition = null,
        bool? reduceOnly = null,

        // Chase Order
        OkxAlgoChaseType? chaseType = null,
        decimal? chaseValue = null,
        OkxAlgoChaseType? maxChaseType = null,
        decimal? maxChaseValue = null,

        // Trigger Order
        decimal? triggerPrice = null,
        decimal? orderPrice = null,
        OkxAlgoPriceType? triggerPriceType = null,
        OkxAlgoTriggerOrderType? triggerOrderType = null,
        IEnumerable<OkxAlgoAttachedAlgoPlaceRequest>? attachedAlgoOrders = null,

        // Trailing Stop Order
        decimal? callbackRatio = null,
        decimal? callbackSpread = null,
        decimal? activePrice = null,

        // TWAP Order
        OkxPriceVariance? priceVariance = null,
        decimal? priceSpread = null,
        decimal? sizeLimit = null,
        decimal? priceLimit = null,
        long? timeInterval = null,

        // Cancellation Token
        CancellationToken ct = default,

        // Advanced Chase Trigger Order
        IEnumerable<OkxAlgoAdvancedChaseParameters>? advancedChaseParameters = null,

        // Smart Iceberg Order
        int? limitOrderNumber = null,
        OkxAlgoSmartIcebergAggressiveness? aggressiveness = null,
        IEnumerable<OkxAlgoSmartIcebergTriggerParameters>? smartIcebergTriggerParameters = null)
    {
        if (size.HasValue == closeFraction.HasValue)
            throw new ArgumentException("Supply either size or closeFraction, not both.");
        if (size.HasValue) OkxOrderInput.RequirePositive(size.Value, nameof(size));
        if (closeFraction.HasValue)
        {
            if (closeFraction != 1 || algoOrderType is not (OkxAlgoOrderType.Conditional or OkxAlgoOrderType.OCO))
                throw new ArgumentException("Only a full close (1) on conditional or OCO orders is supported.", nameof(closeFraction));
            if (positionSide == OkxTradePositionSide.Net && reduceOnly != true)
                throw new ArgumentException("Full close in net mode requires reduceOnly.", nameof(reduceOnly));
            if (tpOrderPrice is not (null or -1) || slOrderPrice is not (null or -1))
                throw new ArgumentException("Full close requires market TP/SL execution.", nameof(closeFraction));
        }
        if (priceVariance is not (null or OkxPriceVariance.Spread))
            throw new ArgumentException("A selector cannot supply pxVar. Use PlaceTwapOrderAsync with priceVarianceRatio.", nameof(priceVariance));
        if (algoOrderType != OkxAlgoOrderType.TWAP && (priceVariance.HasValue || priceSpread.HasValue || timeInterval.HasValue))
            throw new ArgumentException("Price variance, spread and time interval require a TWAP order.", nameof(algoOrderType));

        var attachedAlgoOrderList = CaptureRows(attachedAlgoOrders, row => row with { }, nameof(attachedAlgoOrders));
        var advancedChaseParameterList = CaptureRows(advancedChaseParameters, row => row with { }, nameof(advancedChaseParameters));
        var smartIcebergTriggerParameterList = CaptureRows(smartIcebergTriggerParameters, row => row with { }, nameof(smartIcebergTriggerParameters));

        ValidateStandaloneChaseParameters(algoOrderType, chaseType, chaseValue, maxChaseType, maxChaseValue);
        ValidateAdvancedChaseParameters(
            algoOrderType,
            triggerOrderType,
            orderPrice,
            attachedAlgoOrderList,
            advancedChaseParameterList);
        ValidateSmartIcebergParameters(
            algoOrderType,
            sizeLimit,
            limitOrderNumber,
            aggressiveness,
            smartIcebergTriggerParameterList);

        var parameters = CreatePlaceParameters(instrumentId, tradeMode, orderSide, algoOrderType,
            size, currency, positionSide, clientOrderId, tradeQuoteCurrency);
        parameters.AddOptionalEnum("tgtCcy", quantityType);
        parameters.AddOptional("closeFraction", closeFraction?.ToOkxString());

        // Take Profit / Stop Loss
        parameters.AddOptional("tpTriggerPx", tpTriggerPrice?.ToOkxString());
        parameters.AddOptionalEnum("tpTriggerPxType", tpTriggerPriceType);
        parameters.AddOptional("tpOrdPx", tpOrderPrice?.ToOkxString());
        parameters.AddOptionalEnum("tpOrdKind", tpOrderKind);
        parameters.AddOptional("slTriggerPx", slTriggerPrice?.ToOkxString());
        parameters.AddOptionalEnum("slTriggerPxType", slTriggerPriceType);
        parameters.AddOptional("slOrdPx", slOrderPrice?.ToOkxString());
        parameters.AddOptional("cxlOnClosePos", cancelOnClosePosition);
        parameters.AddOptional("reduceOnly", reduceOnly);

        // Chase Order
        parameters.AddOptionalEnum("chaseType", chaseType);
        parameters.AddOptional("chaseVal", chaseValue?.ToOkxString());
        parameters.AddOptionalEnum("maxChaseType", maxChaseType);
        parameters.AddOptional("maxChaseVal", maxChaseValue?.ToOkxString());
        // parameters.AddOptional("reduceOnly", reduceOnly);

        // Trigger Order
        parameters.AddOptional("triggerPx", triggerPrice?.ToOkxString());
        parameters.AddOptional("orderPx", orderPrice?.ToOkxString());
        parameters.AddOptionalEnum("advanceOrdType", triggerOrderType);
        parameters.AddOptionalEnum("triggerPxType", triggerPriceType);
        parameters.AddOptional("attachAlgoOrds", attachedAlgoOrderList is { Count: > 0 } ? attachedAlgoOrderList : null);
        parameters.AddOptional("advChaseParams", advancedChaseParameterList is { Count: > 0 } ? advancedChaseParameterList : null);

        // Trailing Stop Order
        parameters.AddOptional("callbackRatio", callbackRatio?.ToOkxString());
        parameters.AddOptional("callbackSpread", callbackSpread?.ToOkxString());
        parameters.AddOptional("activePx", activePrice?.ToOkxString());
        // parameters.AddOptional("reduceOnly", reduceOnly);

        if (algoOrderType == OkxAlgoOrderType.TWAP)
            AddTwapParameters(parameters, sizeLimit, priceLimit, timeInterval, null, priceSpread);
        else
        {
            parameters.AddOptional("szLimit", sizeLimit?.ToOkxString());
            parameters.AddOptional("pxLimit", priceLimit?.ToOkxString());
        }

        // Smart Iceberg Order
        parameters.AddOptional("lmtOrderNumber", limitOrderNumber?.ToOkxString());
        parameters.AddOptionalEnum("aggressiveness", aggressiveness);
        parameters.AddOptional("triggerParams", smartIcebergTriggerParameterList is { Count: > 0 } ? smartIcebergTriggerParameterList : null);

        return SendOrderCommandAsync<OkxAlgoOrderResponse>("api/v5/trade/order-algo", parameters,
            new(null, clientOrderId), ct);
    }

    /// <summary>
    /// Place a TWAP order with either a price variance ratio (0.0001 to 0.01 inclusive,
    /// where 0.01 means 1%) or a nonnegative fixed price spread. The interval is in seconds.
    /// </summary>
    public Task<RestCallResult<OkxAlgoOrderResponse>> PlaceTwapOrderAsync(
        string instrumentId, OkxTradeMode tradeMode, OkxTradeOrderSide orderSide,
        decimal size, decimal sizeLimit, decimal priceLimit, long timeInterval,
        decimal? priceVarianceRatio = null, decimal? priceSpread = null,
        string? currency = null, OkxTradePositionSide? positionSide = null,
        string? clientOrderId = null, string? tradeQuoteCurrency = null, CancellationToken ct = default)
    {
        OkxOrderInput.RequirePositive(size, nameof(size));
        var parameters = CreatePlaceParameters(instrumentId, tradeMode, orderSide, OkxAlgoOrderType.TWAP,
            size, currency, positionSide, clientOrderId, tradeQuoteCurrency);
        AddTwapParameters(parameters, sizeLimit, priceLimit, timeInterval, priceVarianceRatio, priceSpread);
        return SendOrderCommandAsync<OkxAlgoOrderResponse>("api/v5/trade/order-algo", parameters,
            new(null, clientOrderId), ct);
    }

    private static ParameterCollection CreatePlaceParameters(string instrumentId, OkxTradeMode tradeMode,
        OkxTradeOrderSide orderSide, OkxAlgoOrderType type, decimal? size, string? currency,
        OkxTradePositionSide? positionSide, string? clientOrderId, string? tradeQuoteCurrency)
    {
        if (string.IsNullOrWhiteSpace(instrumentId))
            throw new ArgumentException("Instrument ID is required.", nameof(instrumentId));
        var parameters = new ParameterCollection { { "instId", instrumentId } };
        parameters.AddEnum("tdMode", tradeMode);
        parameters.AddEnum("side", orderSide);
        parameters.AddEnum("ordType", type);
        parameters.AddOptional("ccy", currency);
        parameters.AddOptionalEnum("posSide", positionSide);
        parameters.AddOptional("sz", size?.ToOkxString());
        parameters.AddOptional("algoClOrdId", clientOrderId);
        parameters.AddOptional("tradeQuoteCcy", tradeQuoteCurrency);
        parameters.AddOptional("tag", OkxConstants.BrokerId);
        return parameters;
    }

    /// <summary>
    /// Request cancellation of one unfilled algo order. Check the returned item and confirm the final state separately.
    /// </summary>
    /// <param name="algoOrderId">Algo ID</param>
    /// <param name="instrumentId">	Instrument ID, e.g. BTC-USDT</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAlgoCancelOrderResponse>>> CancelOrderAsync(long algoOrderId, string instrumentId, CancellationToken ct = default)
        => CancelOrdersAsync([new() { AlgoOrderId = algoOrderId.ToOkxString(), InstrumentId = instrumentId }], ct);
    
    /// <summary>
    /// Cancel 1–10 unfilled algo orders in one array. Each requires instId and either algoId or algoClOrdId.
    /// OKX uses algoId when both are supplied. Inspect individual results even on failure; do not replay uncertain cancellations.
    /// </summary>
    /// <param name="orders">Orders to Cancel</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<List<OkxAlgoCancelOrderResponse>>> CancelOrdersAsync(IEnumerable<OkxAlgoCancelOrderRequest> orders, CancellationToken ct = default)
    {
        if (orders is null) throw new ArgumentNullException(nameof(orders));
        ct.ThrowIfCancellationRequested();
        var payload = new List<OkxAlgoCancelOrderRequest>(10);
        foreach (var order in orders)
        {
            if (payload.Count == 10)
                throw new ArgumentException("At most 10 algo orders can be canceled at once.", nameof(orders));
            var item = order is null ? null : order with { };
            if (item is null || string.IsNullOrWhiteSpace(item.InstrumentId))
                throw new ArgumentException("Each cancellation requires an instrument ID.", nameof(orders));
            if (item.AlgoOrderId is null && item.AlgoClientOrderId is null)
                throw new ArgumentException("Supply an algo order ID or a client algo order ID.", nameof(orders));
            if (item.AlgoOrderId != null && string.IsNullOrWhiteSpace(item.AlgoOrderId) ||
                item.AlgoClientOrderId != null && string.IsNullOrWhiteSpace(item.AlgoClientOrderId))
                throw new ArgumentException("Omit unused identifiers instead of sending blank values.", nameof(orders));
            payload.Add(item);
        }
        if (payload.Count == 0) throw new ArgumentException("Supply at least one algo order.", nameof(orders));
        var limitEnabled = Options.RateLimiterEnabled;
        using var reservation = limitEnabled
            ? await Options.AlgoCancelLimit.ReserveAsync(payload, Options.RateLimitingBehavior, ct).ConfigureAwait(false)
            : null;
        if (limitEnabled && reservation is null)
            return new(new ClientRateLimitError("Local algo cancellation limit reached. No orders were sent."));
        var parameters = new ParameterCollection();
        parameters.SetBody(payload);

        var result = await SendAcknowledgementRequestAsync(GetUri("api/v5/trade/cancel-algos"), parameters, ct).ConfigureAwait(false);
        var raw = result.Raw ?? "";
        if (!result.Success) return new(result.Request, result.Response, raw, result.Error);
        var (items, error) = OkxTradeAcknowledgements.Read<OkxAlgoCancelOrderResponse>(
            result.Data, payload.Count, single: payload.Count == 1, socket: false);
        if (error is null && items != null)
        {
            // A client-only target need not be echoed. Reserve known exchange IDs first, regardless of reply order.
            var reported = items.Select(item => item.AlgoOrderId).ToList();
            var unidentified = items.Count(item => item.ErrorCode != "0" && string.IsNullOrWhiteSpace(item.AlgoOrderId));
            var missing = 0;
            foreach (var order in payload)
                if (order.AlgoOrderId is string id && !reported.Remove(id)) missing++;
            if (missing > unidentified)
                error = new ServerError("Unexpected algo cancellation ID. Reconcile orders before retrying.");
        }
        return new(result.Request, result.Response, items, raw, error);
    }

    /// <summary>
    /// Amend an unfilled stop order or the mutable chase values of a pending FUTURES/SWAP trigger-to-chase order.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="algoOrderId">Algo ID. Either algoId or algoClOrdId is required. If both are passed, algoId will be used.</param>
    /// <param name="algoClientOrderId">Client-supplied Algo ID. Either algoId or algoClOrdId is required. If both are passed, algoId will be used.</param>
    /// <param name="cancelOnFail">Whether the order needs to be automatically canceled when the order amendment fails. Valid options: false or true, the default is false.</param>
    /// <param name="clientRequestId">Client Request ID as assigned by the client for order amendment. A combination of case-sensitive alphanumerics, all numbers, or all letters of up to 32 characters.The response will include the corresponding reqId to help you identify the request if you provide it in the request.</param>
    /// <param name="newSize">New quantity after amendment.</param>
    /// <param name="newTakeProfitTriggerPriceType">Take-profit trigger price type</param>
    /// <param name="newTakeProfitTriggerPrice">Take-profit trigger price. Either the take-profit trigger price or order price is 0, it means that the take-profit is deleted</param>
    /// <param name="newTakeProfitOrderPrice">Take-profit order price. If the price is -1, take-profit will be executed at the market price.</param>
    /// <param name="newStopLossTriggerPriceType">Stop-loss trigger price type</param>
    /// <param name="newStopLossTriggerPrice">Stop-loss trigger price. Either the stop-loss trigger price or order price is 0, it means that the stop-loss is deleted</param>
    /// <param name="newStopLossOrderPrice">Stop-loss order price. If the price is -1, stop-loss will be executed at the market price.</param>
    /// <param name="newTriggerPrice">New trigger price after amendment</param>
    /// <param name="newOrderPrice">New order price after amendment. If the price is -1, the order will be executed at the market price.</param>
    /// <param name="newTriggerPriceType">New trigger price type after amendment</param>
    /// <param name="attachedAlgoOrders">Attached TP/SL or trailing stop order info. Applicable to Spot and Futures mode/Multi-currency margin/Portfolio margin</param>
    /// <param name="advancedChaseParameters">Chase values to amend before a trigger order with <c>advanceOrdType=chase</c> fires.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAlgoAmendOrderResponse>> AmendOrderAsync(

        // Common
        string instrumentId,
        long? algoOrderId = null,
        string? algoClientOrderId = null,
        bool? cancelOnFail = null,

        string? clientRequestId = null,
        decimal? newSize = null,

        // Take Profit
        OkxAlgoPriceType? newTakeProfitTriggerPriceType = null,
        decimal? newTakeProfitTriggerPrice = null,
        decimal? newTakeProfitOrderPrice = null,

        // Stop Loss
        OkxAlgoPriceType? newStopLossTriggerPriceType = null,
        decimal? newStopLossTriggerPrice = null,
        decimal? newStopLossOrderPrice = null,

        // Trigger Order
        OkxAlgoPriceType? newTriggerPriceType = null,
        decimal? newTriggerPrice = null,
        decimal? newOrderPrice = null,
        IEnumerable<OkxAlgoAttachedAlgoAmendRequest>? attachedAlgoOrders = null,

        // Cancellation Token
        CancellationToken ct = default,

        // Advanced Chase Trigger Order
        IEnumerable<OkxAlgoAdvancedChaseAmendParameters>? advancedChaseParameters = null)
    {
        if (string.IsNullOrWhiteSpace(instrumentId))
            throw new ArgumentException("Instrument ID is required.", nameof(instrumentId));
        OkxOrderInput.RequireTarget(algoOrderId, algoClientOrderId);
        if (newSize.HasValue) OkxOrderInput.RequirePositive(newSize.Value, nameof(newSize));

        var attachedAlgoOrderList = CaptureRows(attachedAlgoOrders, row => row with { }, nameof(attachedAlgoOrders));
        var advancedChaseParameterList = CaptureRows(advancedChaseParameters, row => row with { }, nameof(advancedChaseParameters));
        ValidateAdvancedChaseAmendParameters(attachedAlgoOrderList, advancedChaseParameterList);
        if (newSize is null && newTakeProfitTriggerPriceType is null && newTakeProfitTriggerPrice is null
            && newTakeProfitOrderPrice is null && newStopLossTriggerPriceType is null && newStopLossTriggerPrice is null
            && newStopLossOrderPrice is null && newTriggerPriceType is null && newTriggerPrice is null && newOrderPrice is null
            && attachedAlgoOrderList is not { Count: > 0 } && advancedChaseParameterList is not { Count: > 0 })
            throw new ArgumentException("Supply at least one change to the algo order.");

        // Common
        var parameters = new ParameterCollection {
            {"instId", instrumentId },
        };
        parameters.AddOptional("algoId", algoOrderId?.ToOkxString());
        parameters.AddOptional("algoClOrdId", algoClientOrderId);
        parameters.AddOptional("cxlOnFail", cancelOnFail);
        parameters.AddOptional("reqId", clientRequestId);
        parameters.AddOptional("newSz", newSize?.ToOkxString());

        // Take Profit
        parameters.AddOptionalEnum("newTpTriggerPxType", newTakeProfitTriggerPriceType);
        parameters.AddOptional("newTpTriggerPx", newTakeProfitTriggerPrice?.ToOkxString());
        parameters.AddOptional("newTpOrdPx", newTakeProfitOrderPrice?.ToOkxString());

        // Stop Loss
        parameters.AddOptionalEnum("newSlTriggerPxType", newStopLossTriggerPriceType);
        parameters.AddOptional("newSlTriggerPx", newStopLossTriggerPrice?.ToOkxString());
        parameters.AddOptional("newSlOrdPx", newStopLossOrderPrice?.ToOkxString());
        
        // Trigger Order
        parameters.AddOptionalEnum("newTriggerPxType", newTriggerPriceType);
        parameters.AddOptional("newTriggerPx", newTriggerPrice?.ToOkxString());
        parameters.AddOptional("newOrdPx", newOrderPrice?.ToOkxString());
        parameters.AddOptional("attachAlgoOrds", attachedAlgoOrderList is { Count: > 0 } ? attachedAlgoOrderList : null);
        parameters.AddOptional("advChaseParams", advancedChaseParameterList is { Count: > 0 } ? advancedChaseParameterList : null);

        return SendOrderCommandAsync<OkxAlgoAmendOrderResponse>("api/v5/trade/amend-algos", parameters,
            new(algoOrderId, algoClientOrderId, clientRequestId), ct);
    }

    /// <summary>
    /// Get Algo order details
    /// </summary>
    /// <param name="algoOrderId">Algo ID. Either algoId or algoClOrdId is required.If both are passed, algoId will be used.</param>
    /// <param name="algoClientOrderId">Client-supplied Algo ID. A combination of case-sensitive alphanumerics, all numbers, or all letters of up to 32 characters.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAlgoOrder>> GetOrderAsync(long? algoOrderId = null, string? algoClientOrderId = null, CancellationToken ct = default)
    {
        if (algoOrderId is null && string.IsNullOrWhiteSpace(algoClientOrderId))
            throw new ArgumentException("Either algo order ID or algo client order ID is required.", nameof(algoOrderId));

        var parameters = new ParameterCollection();
        parameters.AddOptional("algoId", algoOrderId?.ToOkxString());
        parameters.AddOptional("algoClOrdId", algoClientOrderId);

        return ProcessOneRequestAsync<OkxAlgoOrder>(GetUri("api/v5/trade/order-algo"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve a list of untriggered Algo orders under the current account.
    /// </summary>
    /// <param name="algoOrderType">Algo Order Type</param>
    /// <param name="algoId">Algo ID</param>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="after">Pagination of data to return records earlier than the requested algo ID</param>
    /// <param name="before">Pagination of data to return records newer than the requested algo ID</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAlgoOrder>>> GetOpenOrdersAsync(
        OkxAlgoOrderType algoOrderType,
        long? algoId = null,
        OkxInstrumentType? instrumentType = null,
        string? instrumentId = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetOpenOrdersAsync([algoOrderType], algoId, instrumentType, instrumentId, after, before, limit, ct);

    /// <summary>
    /// Retrieve untriggered algo orders. The current contract permits the conditional and OCO types to be queried together.
    /// </summary>
    /// <param name="algoOrderTypes">One order type, or conditional and OCO together</param>
    /// <param name="algoId">Algo ID</param>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="after">Pagination of data to return records earlier than the requested algo ID</param>
    /// <param name="before">Pagination of data to return records newer than the requested algo ID</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAlgoOrder>>> GetOpenOrdersAsync(
        IEnumerable<OkxAlgoOrderType> algoOrderTypes,
        long? algoId = null,
        OkxInstrumentType? instrumentType = null,
        string? instrumentId = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        limit.ValidateIntBetween(nameof(limit), 1, 100);
        ValidateAlgoOrderInstrumentType(instrumentType);
        var parameters = new ParameterCollection();
        parameters.AddOptional("ordType", FormatAlgoOrderTypes(algoOrderTypes));
        parameters.AddOptional("algoId", algoId?.ToOkxString());
        parameters.AddOptionalEnum("instType", instrumentType);
        parameters.AddOptional("instId", instrumentId);
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxAlgoOrder>(GetUri("api/v5/trade/orders-algo-pending"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve algo order history under the current account.
    /// </summary>
    /// <param name="algoOrderType">Algo Order Type</param>
    /// <param name="algoOrderState">Algo Order State</param>
    /// <param name="algoId">Algo ID</param>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="after">Pagination of data to return records earlier than the requested algo ID</param>
    /// <param name="before">Pagination of data to return records newer than the requested algo ID</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAlgoOrder>>> GetOrderHistoryAsync(
        OkxAlgoOrderType algoOrderType,
        OkxAlgoOrderState? algoOrderState = null,
        long? algoId = null,
        OkxInstrumentType? instrumentType = null,
        string? instrumentId = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetOrderHistoryAsync([algoOrderType], algoOrderState, algoId, instrumentType, instrumentId, after, before, limit, ct);

    /// <summary>
    /// Retrieve algo order history. The current contract permits the conditional and OCO types to be queried together.
    /// </summary>
    /// <param name="algoOrderTypes">One order type, or conditional and OCO together</param>
    /// <param name="algoOrderState">Effective, canceled, or failed state. Either state or algo ID is required.</param>
    /// <param name="algoId">Algo ID. Either state or algo ID is required.</param>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="after">Pagination of data to return records earlier than the requested algo ID</param>
    /// <param name="before">Pagination of data to return records newer than the requested algo ID</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAlgoOrder>>> GetOrderHistoryAsync(
        IEnumerable<OkxAlgoOrderType> algoOrderTypes,
        OkxAlgoOrderState? algoOrderState = null,
        long? algoId = null,
        OkxInstrumentType? instrumentType = null,
        string? instrumentId = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        if (algoOrderState is null && algoId is null)
            throw new ArgumentException("Either algo order state or algo ID is required.", nameof(algoOrderState));
        if (algoOrderState.HasValue && algoOrderState.Value.IsNotIn(
            OkxAlgoOrderState.Effective,
            OkxAlgoOrderState.Canceled,
            OkxAlgoOrderState.Failed))
            throw new ArgumentOutOfRangeException(nameof(algoOrderState), "History state must be effective, canceled, or order_failed.");
        limit.ValidateIntBetween(nameof(limit), 1, 100);
        ValidateAlgoOrderInstrumentType(instrumentType);
        var parameters = new ParameterCollection();
        parameters.AddOptional("ordType", FormatAlgoOrderTypes(algoOrderTypes));
        parameters.AddOptionalEnum("state", algoOrderState);
        parameters.AddOptional("algoId", algoId?.ToOkxString());
        parameters.AddOptionalEnum("instType", instrumentType);
        parameters.AddOptional("instId", instrumentId);
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxAlgoOrder>(GetUri("api/v5/trade/orders-algo-history"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    private static void AddTwapParameters(ParameterCollection parameters, decimal? sizeLimit, decimal? priceLimit,
        long? timeInterval, decimal? priceVarianceRatio, decimal? priceSpread)
    {
        if (priceVarianceRatio.HasValue == priceSpread.HasValue)
            throw new ArgumentException("Supply exactly one of priceVarianceRatio or priceSpread.");
        if (priceVarianceRatio is < 0.0001m or > 0.01m)
            throw new ArgumentOutOfRangeException(nameof(priceVarianceRatio), "TWAP price variance must be between 0.0001 and 0.01.");
        if (priceSpread is < 0) throw new ArgumentOutOfRangeException(nameof(priceSpread));
        if (sizeLimit is null or <= 0) throw new ArgumentOutOfRangeException(nameof(sizeLimit));
        if (priceLimit is null or < 0) throw new ArgumentOutOfRangeException(nameof(priceLimit));
        if (timeInterval is null or <= 0) throw new ArgumentOutOfRangeException(nameof(timeInterval));
        parameters.AddOptional("pxVar", priceVarianceRatio?.ToOkxString());
        parameters.AddOptional("pxSpread", priceSpread?.ToOkxString());
        parameters.Add("szLimit", sizeLimit.Value.ToOkxString());
        parameters.Add("pxLimit", priceLimit.Value.ToOkxString());
        parameters.Add("timeInterval", timeInterval.Value.ToOkxString());
    }

    // The iterator can reuse a row on MoveNext. Validate and sign the same per-yield copies.
    private static List<T>? CaptureRows<T>(IEnumerable<T>? rows, Func<T, T> copy, string parameterName) where T : class
        => rows?.Select(row => row is null
            ? throw new ArgumentException("Algo parameters cannot contain null items.", parameterName)
            : copy(row)).ToList();

    private static void ValidateStandaloneChaseParameters(
        OkxAlgoOrderType algoOrderType,
        OkxAlgoChaseType? chaseType,
        decimal? chaseValue,
        OkxAlgoChaseType? maximumChaseType,
        decimal? maximumChaseValue)
    {
        var hasStandaloneChaseParameters = chaseType.HasValue || chaseValue.HasValue || maximumChaseType.HasValue || maximumChaseValue.HasValue;
        if (algoOrderType != OkxAlgoOrderType.Chase && hasStandaloneChaseParameters)
            throw new ArgumentException("Root chase parameters are only applicable to standalone chase orders.", nameof(chaseType));
        if (maximumChaseType.HasValue != maximumChaseValue.HasValue)
            throw new ArgumentException("Maximum chase type and maximum chase value must be supplied together.", nameof(maximumChaseType));
    }

    private static void ValidateAdvancedChaseParameters(
        OkxAlgoOrderType algoOrderType,
        OkxAlgoTriggerOrderType? triggerOrderType,
        decimal? orderPrice,
        IReadOnlyCollection<OkxAlgoAttachedAlgoPlaceRequest>? attachedAlgoOrders,
        IReadOnlyCollection<OkxAlgoAdvancedChaseParameters>? advancedChaseParameters)
    {
        if (triggerOrderType.HasValue && triggerOrderType.Value.IsNotIn(
            OkxAlgoTriggerOrderType.FillOrKill,
            OkxAlgoTriggerOrderType.ImmediateOrCancelOrder,
            OkxAlgoTriggerOrderType.Chase))
            throw new ArgumentOutOfRangeException(nameof(triggerOrderType));
        var usesAdvancedChase = triggerOrderType == OkxAlgoTriggerOrderType.Chase;
        if (triggerOrderType.HasValue && algoOrderType != OkxAlgoOrderType.Trigger)
            throw new ArgumentException("Advanced order type is only applicable to trigger orders.", nameof(triggerOrderType));
        if (usesAdvancedChase && advancedChaseParameters is not { Count: > 0 })
            throw new ArgumentException("Advanced chase parameters are required for a trigger chase order.", nameof(advancedChaseParameters));
        if (!usesAdvancedChase && advancedChaseParameters is { Count: > 0 })
            throw new ArgumentException("Advanced chase parameters require advanceOrdType=chase.", nameof(advancedChaseParameters));
        if (usesAdvancedChase && orderPrice.HasValue)
            throw new ArgumentException("Order price is not applicable to a trigger chase order.", nameof(orderPrice));
        if (usesAdvancedChase && attachedAlgoOrders is { Count: > 0 })
            throw new ArgumentException("Attached TP/SL orders are not applicable to a trigger chase order.", nameof(attachedAlgoOrders));

        if (advancedChaseParameters is null)
            return;

        foreach (var parameters in advancedChaseParameters)
        {
            if (parameters.ChaseType.HasValue && parameters.ChaseType.Value.IsNotIn(OkxAlgoChaseType.Distance, OkxAlgoChaseType.Ratio))
                throw new ArgumentOutOfRangeException(nameof(advancedChaseParameters), "Unsupported chase type.");
            if (parameters.ChaseValue.HasValue && parameters.ChaseValue.Value < 0)
                throw new ArgumentOutOfRangeException(nameof(advancedChaseParameters), "Chase value cannot be negative.");
            if (parameters.MaximumChaseType.HasValue != parameters.MaximumChaseValue.HasValue)
                throw new ArgumentException("Maximum chase type and maximum chase value must be supplied together.", nameof(advancedChaseParameters));
            if (parameters.MaximumChaseType.HasValue && parameters.MaximumChaseType.Value.IsNotIn(OkxAlgoChaseType.Distance, OkxAlgoChaseType.Ratio))
                throw new ArgumentOutOfRangeException(nameof(advancedChaseParameters), "Unsupported maximum chase type.");
            if (parameters.MaximumChaseValue.HasValue && parameters.MaximumChaseValue.Value <= 0)
                throw new ArgumentOutOfRangeException(nameof(advancedChaseParameters), "Maximum chase value must be greater than zero.");
        }
    }

    private static void ValidateAdvancedChaseAmendParameters(
        IReadOnlyCollection<OkxAlgoAttachedAlgoAmendRequest>? attachedAlgoOrders,
        IReadOnlyCollection<OkxAlgoAdvancedChaseAmendParameters>? advancedChaseParameters)
    {
        if (advancedChaseParameters is not { Count: > 0 })
            return;
        if (attachedAlgoOrders is { Count: > 0 })
            throw new ArgumentException("Attached TP/SL amendments are not applicable to a trigger chase order.", nameof(attachedAlgoOrders));

        foreach (var parameters in advancedChaseParameters)
        {
            if (!parameters.NewChaseValue.HasValue && !parameters.NewMaximumChaseValue.HasValue)
                throw new ArgumentException("At least one chase value must be supplied for amendment.", nameof(advancedChaseParameters));
            if (parameters.NewChaseValue.HasValue && parameters.NewChaseValue.Value < 0)
                throw new ArgumentOutOfRangeException(nameof(advancedChaseParameters), "New chase value cannot be negative.");
            if (parameters.NewMaximumChaseValue.HasValue && parameters.NewMaximumChaseValue.Value <= 0)
                throw new ArgumentOutOfRangeException(nameof(advancedChaseParameters), "New maximum chase value must be greater than zero.");
        }
    }

    private static void ValidateSmartIcebergParameters(
        OkxAlgoOrderType algoOrderType,
        decimal? sizeLimit,
        int? limitOrderNumber,
        OkxAlgoSmartIcebergAggressiveness? aggressiveness,
        IReadOnlyCollection<OkxAlgoSmartIcebergTriggerParameters>? triggerParameters)
    {
        var hasSmartIcebergOnlyParameters = limitOrderNumber.HasValue || aggressiveness.HasValue || triggerParameters is { Count: > 0 };
        if (algoOrderType != OkxAlgoOrderType.SmartIceberg && hasSmartIcebergOnlyParameters)
            throw new ArgumentException("Smart iceberg parameters require ordType=smart_iceberg.", nameof(limitOrderNumber));
        if (algoOrderType != OkxAlgoOrderType.SmartIceberg)
            return;
        if (!sizeLimit.HasValue)
            throw new ArgumentException("Size limit is required for smart iceberg orders.", nameof(sizeLimit));
        OkxOrderInput.RequirePositive(sizeLimit.Value, nameof(sizeLimit));
        if (!limitOrderNumber.HasValue)
            throw new ArgumentException("Limit order number is required for smart iceberg orders.", nameof(limitOrderNumber));
        if (limitOrderNumber <= 0)
            throw new ArgumentOutOfRangeException(nameof(limitOrderNumber));
        if (!aggressiveness.HasValue || aggressiveness.Value.IsNotIn(
            OkxAlgoSmartIcebergAggressiveness.Radical,
            OkxAlgoSmartIcebergAggressiveness.Mid,
            OkxAlgoSmartIcebergAggressiveness.Conservative))
            throw new ArgumentOutOfRangeException(nameof(aggressiveness), "A documented smart iceberg aggressiveness is required.");

        if (triggerParameters is null)
            return;

        foreach (var parameters in triggerParameters)
        {
            if (parameters.TriggerAction != OkxAlgoSmartIcebergTriggerAction.Start)
                throw new ArgumentOutOfRangeException(nameof(triggerParameters), "The current smart iceberg contract supports the start action only.");
            if (parameters.TriggerStrategy.IsNotIn(
                OkxAlgoSmartIcebergTriggerStrategy.Instant,
                OkxAlgoSmartIcebergTriggerStrategy.Price,
                OkxAlgoSmartIcebergTriggerStrategy.RSI))
                throw new ArgumentOutOfRangeException(nameof(triggerParameters), "Unsupported smart iceberg trigger strategy.");
            if (parameters.TriggerStrategy != OkxAlgoSmartIcebergTriggerStrategy.Price && parameters.TriggerPrice.HasValue)
                throw new ArgumentException("Trigger price is only valid for the smart iceberg price strategy.", nameof(triggerParameters));
            var hasRsiParameters = parameters.TriggerCondition.HasValue || parameters.TimeFrame.HasValue || parameters.Threshold.HasValue || parameters.TimePeriod.HasValue;
            if (parameters.TriggerStrategy != OkxAlgoSmartIcebergTriggerStrategy.RSI && hasRsiParameters)
                throw new ArgumentException("RSI fields are only valid for the smart iceberg RSI strategy.", nameof(triggerParameters));
            if (parameters.TriggerCondition.HasValue && parameters.TriggerCondition.Value.IsNotIn(
                OkxAlgoSmartIcebergTriggerCondition.CrossUp,
                OkxAlgoSmartIcebergTriggerCondition.CrossDown,
                OkxAlgoSmartIcebergTriggerCondition.Above,
                OkxAlgoSmartIcebergTriggerCondition.Below,
                OkxAlgoSmartIcebergTriggerCondition.Cross))
                throw new ArgumentOutOfRangeException(nameof(triggerParameters), "Unsupported smart iceberg trigger condition.");
            if (parameters.TimeFrame.HasValue && parameters.TimeFrame.Value.IsNotIn(
                OkxAlgoSmartIcebergTimeFrame.ThreeMinutes,
                OkxAlgoSmartIcebergTimeFrame.FiveMinutes,
                OkxAlgoSmartIcebergTimeFrame.FifteenMinutes,
                OkxAlgoSmartIcebergTimeFrame.ThirtyMinutes,
                OkxAlgoSmartIcebergTimeFrame.OneHour,
                OkxAlgoSmartIcebergTimeFrame.FourHours,
                OkxAlgoSmartIcebergTimeFrame.OneDay))
                throw new ArgumentOutOfRangeException(nameof(triggerParameters), "Unsupported smart iceberg timeframe.");
            if (parameters.Threshold.HasValue)
                parameters.Threshold.Value.ValidateIntBetween(nameof(parameters.Threshold), 1, 100);
            if (parameters.TimePeriod.HasValue && parameters.TimePeriod.Value != 14)
                throw new ArgumentOutOfRangeException(nameof(triggerParameters), "Smart iceberg RSI time period is fixed at 14.");
        }
    }

    private static string FormatAlgoOrderTypes(IEnumerable<OkxAlgoOrderType> algoOrderTypes)
    {
        if (algoOrderTypes is null)
            throw new ArgumentNullException(nameof(algoOrderTypes));

        var types = algoOrderTypes.Distinct().ToList();
        if (types.Count == 0)
            throw new ArgumentException("At least one algo order type is required.", nameof(algoOrderTypes));
        if (types.Any(type => type.IsNotIn(
            OkxAlgoOrderType.Conditional,
            OkxAlgoOrderType.OCO,
            OkxAlgoOrderType.Trigger,
            OkxAlgoOrderType.TrailingOrder,
            OkxAlgoOrderType.Iceberg,
            OkxAlgoOrderType.TWAP,
            OkxAlgoOrderType.Chase,
            OkxAlgoOrderType.SmartIceberg)))
            throw new ArgumentOutOfRangeException(nameof(algoOrderTypes), "Unsupported algo order type.");
        if (types.Count > 1 && !(types.Count == 2 && types.Contains(OkxAlgoOrderType.Conditional) && types.Contains(OkxAlgoOrderType.OCO)))
            throw new ArgumentException("Only conditional and OCO can be queried together.", nameof(algoOrderTypes));

        return string.Join(",", types.Select(type => MapConverter.GetString(type)));
    }

    private static void ValidateAlgoOrderInstrumentType(OkxInstrumentType? instrumentType)
    {
        if (instrumentType.HasValue && instrumentType.Value.IsNotIn(
            OkxInstrumentType.Spot,
            OkxInstrumentType.Margin,
            OkxInstrumentType.Swap,
            OkxInstrumentType.Futures))
            throw new ArgumentOutOfRangeException(nameof(instrumentType), "Algo order queries support SPOT, MARGIN, SWAP, and FUTURES only.");
    }
}
