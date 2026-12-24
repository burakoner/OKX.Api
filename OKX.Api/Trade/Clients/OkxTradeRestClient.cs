namespace OKX.Api.Trade;

/// <summary>
/// OKX Rest Api Trade Client
/// </summary>
public class OkxTradeRestClient(OkxRestApiClient root) : OkxBaseRestClient(root)
{
    /// <inheritdoc />
    protected override Task<ServerError?> TryParseErrorAsync(JToken message)
    {
        if (message is not JObject envelope)
            return Task.FromResult<ServerError?>(new ServerError("Expected an OKX response object. Reconcile orders before retrying."));

        // Keep even an invalid envelope's readable order outcomes for reconciliation.
        // Typed non-order responses still require a valid code during deserialization.
        if (envelope["data"] is JArray rows
            && (!OkxResponseCode.TryRead(envelope["code"], out var code) || code is 0 or 1 or 2)
            && rows.Any(row => row is JObject obj && obj["sCode"] is not null))
            return Task.FromResult<ServerError?>(null);
        return base.TryParseErrorAsync(message);
    }

    private async Task<RestCallResult<List<T>>> ReadOrdersAsync<T>(string endpoint, ParameterCollection parameters,
        CancellationToken ct, OkxTradeOrderTarget[] targets, bool single = false) where T : OkxRestApiErrorBase
    {
        var result = await SendRawRequestAsync<JToken>(GetUri(endpoint), HttpMethod.Post, ct, signed: true,
            bodyParameters: parameters).ConfigureAwait(false);
        if (!result.Success) return new(result.Request, result.Response, result.Raw ?? "", result.Error);
        var (items, error) = OkxTradeAcknowledgements.Read<T>(result.Data, targets.Length, single, socket: false, targets);
        return new(result.Request, result.Response, items!, result.Raw ?? "", error);
    }

    private async Task<RestCallResult<T>> ReadOrderAsync<T>(string endpoint, ParameterCollection parameters,
        CancellationToken ct, OkxTradeOrderTarget target) where T : OkxRestApiErrorBase
    {
        var result = await ReadOrdersAsync<T>(endpoint, parameters, ct, [target], single: true).ConfigureAwait(false);
        return result.As(result.Data?.SingleOrDefault()!);
    }

    /// <summary>
    /// You can place an order only if you have sufficient funds.
    /// For leading contracts, this endpoint supports placement, but can't close positions.
    /// While the contract cool-off period is active, OKX rejects non-reduce-only SWAP and FUTURES orders with error 54094.
    /// Reduce-only orders remain allowed.
    /// OKX rejects below-minimum RPI maker notionals with 54051; no local notional calculation or automatic resizing is performed.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="tradeMode">Trade mode
    /// Margin mode cross isolated
    /// Non-Margin mode cash
    /// spot_isolated(only applicable to SPOT lead trading, tdMode should be spot_isolated for SPOT lead trading.)
    /// Note: isolated is not available in multi-currency margin mode and portfolio margin mode.</param>
    /// <param name="orderSide">Order Side</param>
    /// <param name="positionSide">Position side. Pass Net for SPOT and MARGIN; the default net value is not serialized.</param>
    /// <param name="orderType">Order Type</param>
    /// <param name="size">Size</param>
    /// <param name="price">Price</param>
    /// <param name="currency">Currency</param>
    /// <param name="clientOrderId">Client Order ID</param>
    /// <param name="reduceOnly">Whether to reduce position only or not, true false, the default is false.</param>
    /// <param name="quantityType">Quantity Type</param>
    /// 
    /// <param name="banAmend">Whether to disallow the system from amending the size of the SPOT Market Order.</param>

    /// <param name="selfTradePreventionMode">Self trade prevention mode. Default to cancel maker. cancel_maker,cancel_taker, cancel_both. Cancel both does not support FOK.</param>
    /// 
    /// <param name="priceUsd">Place options orders in USD
    /// Only applicable to options
    /// When placing an option order, one of px/pxUsd/pxVol must be filled in, and only one can be filled in</param>
    /// <param name="priceVolatility">Place options orders based on implied volatility, where 1 represents 100%
    /// Only applicable to options
    /// When placing an option order, one of px/pxUsd/pxVol must be filled in, and only one can be filled in</param>
    /// 
    /// <param name="tradeQuoteCurrency">SPOT trading quote currency, selected from the account's tradeQuoteCcyList. Omission uses the server's instId quote currency; BTC-USDC defaults to USDC. Explicitly pass USD to retain USD trading after migration, if supported by the account.</param>
    /// <param name="priceAmendType">Price Amend Type</param>
    /// <param name="isElpTakerAccess">Retired by OKX. Leave null and use rpiTakerAccess.</param>
    /// <param name="outcome">Event contract outcome side. Only applicable and required for EVENTS.</param>
    /// <param name="attachedAlgoOrders">Attached TP/SL or trailing stop order information</param>
    /// <param name="ct">Cancellation Token</param>
    /// <param name="rpiTakerAccess">Whether the order can access RPI liquidity. Default false.</param>
    /// <param name="rpiPriceRound">Whether a noncompliant RPI maker price may be rounded outward to a placeable, non-crossing level.</param>
    /// <param name="slippagePercentage">Maximum acceptable SPOT/SPOT margin market-order slippage. Range 0 to 0.05 with at most four decimal places.</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxTradeOrderPlaceResponse>> PlaceOrderAsync(
        string instrumentId,
        OkxTradeMode tradeMode,
        OkxTradeOrderSide orderSide,
        OkxTradePositionSide positionSide,
        OkxTradeOrderType orderType,
        decimal size,
        decimal? price = null,
        string? currency = null,
        string? clientOrderId = null,
        bool? reduceOnly = null,
        OkxTradeQuantityType? quantityType = null,
        OkxSelfTradePreventionMode? selfTradePreventionMode = null,
        bool? banAmend = null,
        decimal? priceUsd = null,
        decimal? priceVolatility = null,
        string? tradeQuoteCurrency = null,
        OkxTradePriceAmendType? priceAmendType = null,

        bool? isElpTakerAccess = null,
        OkxTradeEventOutcome? outcome = null,
        IEnumerable<OkxTradeOrderPlaceRequestAttachedAlgo>? attachedAlgoOrders = null,
        CancellationToken ct = default,
        bool? rpiTakerAccess = null,
        bool? rpiPriceRound = null,
        decimal? slippagePercentage = null)
    {
        OkxTradeOrderPlaceRequest.ValidateRpiFields(orderType, isElpTakerAccess);
        OkxTradeOrderPlaceRequest.ValidateSlippagePercentage(slippagePercentage, nameof(slippagePercentage));
        OkxTradeOrderPlaceRequest.ValidateMutuallyExclusivePrices(price, priceUsd, priceVolatility);
        if (string.IsNullOrWhiteSpace(instrumentId))
            throw new ArgumentException("Instrument ID is required.", nameof(instrumentId));
        OkxOrderInput.RequirePositive(size, nameof(size));

        var parameters = new ParameterCollection();
        parameters.AddParameter("instId", instrumentId);
        parameters.AddEnum("tdMode", tradeMode);
        parameters.AddOptional("ccy", currency);
        parameters.AddOptional("clOrdId", clientOrderId);
        parameters.AddOptional("tag", OkxConstants.BrokerId);
        parameters.AddEnum("side", orderSide);
        if (positionSide != OkxTradePositionSide.Net)
            parameters.AddEnum("posSide", positionSide);
        parameters.AddEnum("ordType", orderType);
        parameters.Add("sz", size.ToOkxString());
        parameters.AddOptional("px", price?.ToOkxString());
        parameters.AddOptional("pxUsd", priceUsd?.ToOkxString());
        parameters.AddOptional("pxVol", priceVolatility?.ToOkxString());
        parameters.AddOptional("reduceOnly", reduceOnly);
        parameters.AddOptionalEnum("tgtCcy", quantityType);
        parameters.AddOptional("banAmend", banAmend);
        parameters.AddOptionalEnum("pxAmendType", priceAmendType);
        parameters.AddOptional("tradeQuoteCcy", tradeQuoteCurrency);
        parameters.AddOptional("slippagePct", slippagePercentage?.ToOkxString());
        parameters.AddOptionalEnum("stpMode", selfTradePreventionMode);
        parameters.AddOptional("rpiTakerAccess", rpiTakerAccess);
        parameters.AddOptional("rpiPxRound", rpiPriceRound);
        parameters.AddOptionalEnum("outcome", outcome);
        parameters.AddOptional("attachAlgoOrds", PrepareAttachments(attachedAlgoOrders));

        return SendTradeOneAsync<OkxTradeOrderPlaceResponse>("api/v5/trade/order", parameters,
            [PlaceRateLimitOrder(instrumentId, orderType)], OkxTradeRateLimitOperation.Place, ct, new(null, clientOrderId));
    }

    /// <summary>
    /// Places a new trade order asynchronously on the OKX exchange.
    /// </summary>
    /// <remarks>The order will be associated with the broker identifier specified by the API. Ensure that all
    /// required fields in the orderRequest are set according to OKX API requirements. While the contract cool-off
    /// period is active, OKX rejects non-reduce-only SWAP and FUTURES orders with error 54094; reduce-only orders remain allowed.
    /// Below-minimum RPI maker notionals are rejected server-side with 54051; the wrapper does not resize or retry the order.</remarks>
    /// <param name="orderRequest">The order details to be submitted. Cannot be null.</param>
    /// <param name="ct">A cancellation token that can be used to cancel the operation.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a RestCallResult with the response
    /// from the order placement request.</returns>
    /// <exception cref="ArgumentNullException">Thrown if orderRequest is null.</exception>
    public Task<RestCallResult<OkxTradeOrderPlaceResponse>> PlaceOrderAsync(OkxTradeOrderPlaceRequest orderRequest, CancellationToken ct = default)
    {
        if (orderRequest == null) throw new ArgumentNullException(nameof(orderRequest));
        orderRequest.ValidateRestPlace(allowSpeedBump: false);

        var payload = orderRequest with
        {
            InstrumentIdCode = null,
            Tag = OkxConstants.BrokerId,
        };

        var parameters = new ParameterCollection();
        parameters.SetBody((Func<object>)(() =>
        {
            payload.AttachedAlgoOrders = payload.AttachedAlgoOrders?.Select(OkxTradeOrderPlaceRequestAttachedAlgo.Capture).ToArray();
            return payload;
        }));

        return SendTradeOneAsync<OkxTradeOrderPlaceResponse>("api/v5/trade/order", parameters,
            [PlaceRateLimitOrder(payload.InstrumentId, payload.OrderType)], OkxTradeRateLimitOperation.Place, ct, OkxTradeOrderTarget.From(payload));
    }

    /// <summary>
    /// Place orders in batches. Maximum 20 orders can be placed at a time. Request parameters should be passed in the form of an array.
    /// During an active contract cool-off period, inspect each response item for error 54094 on non-reduce-only SWAP and FUTURES orders.
    /// Inspect every item's ErrorCode, including RPI minimum-notional rejection 54051.
    /// Aggregate errors 1/2 retain per-order Data even when Success is false; never blindly resend the whole batch.
    /// </summary>
    /// <param name="orders">Orders</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeOrderPlaceResponse>>> PlaceOrdersAsync(IEnumerable<OkxTradeOrderPlaceRequest> orders, CancellationToken ct = default)
    {
        if (orders is null) throw new ArgumentNullException(nameof(orders));

        if (ct.IsCancellationRequested) return CancelledBatch<OkxTradeOrderPlaceResponse>(ct);

        var attachments = new OkxNestedBodyArrays<OkxTradeOrderPlaceRequestAttachedAlgo>(OkxTradeOrderPlaceRequestAttachedAlgo.Capture);
        var payload = OkxTradeBatch.Capture(orders, order =>
        {
            if (order is null)
                throw new ArgumentException("Place orders cannot contain null entries.", nameof(orders));
            order.ValidateRestPlace(allowSpeedBump: true);
            return order with
            {
                InstrumentIdCode = null,
                Tag = OkxConstants.BrokerId,
                AttachedAlgoOrders = attachments.Capture(order.AttachedAlgoOrders)
            };
        }, nameof(orders));

        var parameters = new ParameterCollection();
        parameters.SetBody(payload);

        return SendTradeListAsync<OkxTradeOrderPlaceResponse>("api/v5/trade/batch-orders", parameters, payload.Select(OkxTradeOrderTarget.From).ToArray(),
            payload.Select(order => PlaceRateLimitOrder(order.InstrumentId, order.OrderType)), OkxTradeRateLimitOperation.Place, ct);
    }

    /// <summary>
    /// Cancel an incomplete order.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="orderId">Order ID</param>
    /// <param name="clientOrderId">Client Order ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxTradeOrderCancel>> CancelOrderAsync(string instrumentId, long? orderId = null, string? clientOrderId = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(instrumentId)) throw new ArgumentException("Instrument ID is required.", nameof(instrumentId));
        OkxOrderInput.RequireTarget(orderId, clientOrderId);
        var parameters = new ParameterCollection {
            {"instId", instrumentId },
        };
        parameters.AddOptional("ordId", orderId?.ToOkxString());
        parameters.AddOptional("clOrdId", clientOrderId);

        return ReadOrderAsync<OkxTradeOrderCancel>("api/v5/trade/cancel-order", parameters, ct, new(orderId, clientOrderId));
    }

    /// <summary>
    /// Cancel incomplete orders in batches. Maximum 20 orders can be canceled at a time. Request parameters should be passed in the form of an array.
    /// </summary>
    /// <param name="orders">Orders</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeOrderCancel>>> CancelOrdersAsync(IEnumerable<OkxTradeOrderCancelRequest> orders, CancellationToken ct = default)
    {
        if (orders is null) throw new ArgumentNullException(nameof(orders));
        var payload = orders.Select(order =>
        {
#pragma warning disable CS0618 // REST cancellation requires instId.
            if (order is null || string.IsNullOrWhiteSpace(order.InstrumentId))
                throw new ArgumentException("Each cancellation requires an instrument ID.", nameof(orders));
#pragma warning restore CS0618
            OkxOrderInput.RequireTarget(order.OrderId, order.ClientOrderId);
            return order with { InstrumentIdCode = null };
        }).ToList();
        if (payload.Count is < 1 or > 20)
            throw new ArgumentException("Cancel multiple orders requires between 1 and 20 orders.", nameof(orders));
        var parameters = new ParameterCollection();
        parameters.SetBody(payload);

        return ReadOrdersAsync<OkxTradeOrderCancel>("api/v5/trade/cancel-batch-orders", parameters, ct, payload.Select(OkxTradeOrderTarget.From).ToArray());
    }

    /// <summary>
    /// Amend an incomplete order.
    /// For RPI makers, newQuantity triggers the server's minimum-notional recheck (54051); price-only amendments do not.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="orderId">Order ID</param>
    /// <param name="clientOrderId">Client Order ID</param>
    /// <param name="requestId">Request ID</param>
    /// <param name="cancelOnFail">Default false preserves the original order on failure; true requests automatic cancellation on any amendment failure.</param>
    /// <param name="newQuantity">New total target quantity including any fills, not the remaining unfilled quantity.</param>
    /// <param name="newPrice">New Price</param>
    /// <param name="newPriceUsd">Modify options orders using USD prices
    /// Only applicable to options.
    /// When modifying options orders, users can only fill in one of the following: newPx, newPxUsd, or newPxVol.</param>
    /// <param name="newPriceVolatility">Modify options orders based on implied volatility, where 1 represents 100%
    /// Only applicable to options.
    /// When modifying options orders, users can only fill in one of the following: newPx, newPxUsd, or newPxVol.</param>
    /// <param name="attachedAlgoOrders">Attached TP/SL or trailing stop order information</param>
    /// <param name="priceAmendType">Price Amend Type</param>
    /// <param name="speedBump">Event contract speed bump flag. Required for non-post-only EVENTS amend requests.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <param name="rpiTakerAccess">Whether the amended order can access RPI liquidity. Not inherited from the original order.</param>
    /// <param name="rpiPriceRound">Whether a noncompliant RPI maker price may be rounded outward to a placeable, non-crossing level.</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxTradeOrderAmend>> AmendOrderAsync(
        string instrumentId,
        long? orderId = null,
        string? clientOrderId = null,
        string? requestId = null,
        bool? cancelOnFail = null,
        decimal? newQuantity = null,
        decimal? newPrice = null,
        decimal? newPriceUsd = null,
        decimal? newPriceVolatility = null,
        OkxTradePriceAmendType? priceAmendType = null,
        OkxTradeEventSpeedBump? speedBump = null,
        IEnumerable<OkxTradeOrderAmendRequestAttachedAlgo>? attachedAlgoOrders = null,
        CancellationToken ct = default,
        bool? rpiTakerAccess = null,
        bool? rpiPriceRound = null)
    {
        if (string.IsNullOrWhiteSpace(instrumentId))
            throw new ArgumentException("Instrument ID is required.", nameof(instrumentId));
        OkxOrderInput.RequireTarget(orderId, clientOrderId);
        if (newQuantity.HasValue) OkxOrderInput.RequirePositive(newQuantity.Value, nameof(newQuantity));
        OkxTradeOrderAmendRequest.ValidateChange(newQuantity.HasValue, newPrice, newPriceUsd, newPriceVolatility);

        var parameters = new ParameterCollection
        {
            { "instId", instrumentId },
        };
        parameters.AddOptional("cxlOnFail", cancelOnFail);
        parameters.AddOptional("ordId", orderId?.ToOkxString());
        parameters.AddOptional("clOrdId", clientOrderId);
        parameters.AddOptional("reqId", requestId);
        parameters.AddOptional("newSz", newQuantity?.ToOkxString());
        parameters.AddOptional("newPx", newPrice?.ToOkxString());
        parameters.AddOptional("newPxUsd", newPriceUsd?.ToOkxString());
        parameters.AddOptional("newPxVol", newPriceVolatility?.ToOkxString());
        parameters.AddOptionalEnum("pxAmendType", priceAmendType);
        parameters.AddOptional("rpiTakerAccess", rpiTakerAccess);
        parameters.AddOptional("rpiPxRound", rpiPriceRound);
        parameters.AddOptionalEnum("speedBump", speedBump);
        parameters.AddOptional("attachAlgoOrds", PrepareAttachments(attachedAlgoOrders));

        return SendTradeOneAsync<OkxTradeOrderAmend>("api/v5/trade/amend-order", parameters,
            [new OkxTradeRateLimitOrder(instrumentId)], OkxTradeRateLimitOperation.Amend, ct, new(orderId, clientOrderId, requestId));
    }

    /// <summary>
    /// Amend incomplete orders in batches. Maximum 20 orders can be amended at a time. Request parameters should be passed in the form of an array.
    /// RPI maker amendments containing newSz are rechecked against the server-side minimum notional (54051).
    /// Inspect every item's ErrorCode. Aggregate errors 1/2 retain per-order Data even when Success is false.
    /// </summary>
    /// <param name="orders">Orders</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeOrderAmend>>> AmendOrdersAsync(IEnumerable<OkxTradeOrderAmendRequest> orders, CancellationToken ct = default)
    {
        if (orders is null) throw new ArgumentNullException(nameof(orders));

        if (ct.IsCancellationRequested) return CancelledBatch<OkxTradeOrderAmend>(ct);

        var attachments = new OkxNestedBodyArrays<OkxTradeOrderAmendRequestAttachedAlgo>(OkxTradeOrderAmendRequestAttachedAlgo.Capture);
        var payload = OkxTradeBatch.Capture(orders, order =>
        {
            if (order is null)
                throw new ArgumentException("Amend orders cannot contain null entries.", nameof(orders));
#pragma warning disable CS0618 // instId is required on REST, deprecated on WS.
            if (string.IsNullOrWhiteSpace(order.InstrumentId))
                throw new ArgumentException("Each amendment requires an instrument ID.", nameof(orders));
#pragma warning restore CS0618
            order.Validate();
            return order with
            {
                InstrumentIdCode = null,
                AttachedAlgoOrders = attachments.Capture(order.AttachedAlgoOrders)
            };
        }, nameof(orders));

        var parameters = new ParameterCollection();
        parameters.SetBody(payload);

#pragma warning disable CS0618 // instId is still required for REST batch amendment.
        return SendTradeListAsync<OkxTradeOrderAmend>("api/v5/trade/amend-batch-orders", parameters, payload.Select(OkxTradeOrderTarget.From).ToArray(),
            payload.Select(order => new OkxTradeRateLimitOrder(order.InstrumentId)), OkxTradeRateLimitOperation.Amend, ct);
#pragma warning restore CS0618
    }

    private static OkxTradeRateLimitOrder PlaceRateLimitOrder(string? instrumentId, OkxTradeOrderType orderType)
        => new(instrumentId, isMmp: orderType is OkxTradeOrderType.MarketMakerProtection or OkxTradeOrderType.MarektMakerProtectionAndPostOnly);

    // ApiSharp resolves Func<object> after rate limiting and before its repeated serialization passes.
    private static Func<object>? PrepareAttachments(IEnumerable<OkxTradeOrderPlaceRequestAttachedAlgo>? source)
        => source == null ? null : () => source.Select(OkxTradeOrderPlaceRequestAttachedAlgo.Capture).ToArray();

    private static Func<object>? PrepareAttachments(IEnumerable<OkxTradeOrderAmendRequestAttachedAlgo>? source)
        => source == null ? null : () => source.Select(OkxTradeOrderAmendRequestAttachedAlgo.Capture).ToArray();

    // Batch legs are read before throttling. Preserve the existing cancellation result
    // (or cancelled task with the opt-in Trade guard) without draining a one-shot input.
    private Task<RestCallResult<List<T>>> CancelledBatch<T>(CancellationToken ct)
        => Options.TradeRateLimiter is null
            ? Task.FromResult(new RestCallResult<List<T>>(new CancellationRequestedError()))
            : Task.FromCanceled<RestCallResult<List<T>>>(ct);

    private async Task<RestCallResult<T>> SendTradeOneAsync<T>(string endpoint, ParameterCollection parameters,
        IEnumerable<OkxTradeRateLimitOrder> orders, OkxTradeRateLimitOperation operation, CancellationToken ct, OkxTradeOrderTarget target) where T : OkxRestApiErrorBase
    {
        if (Options.TradeRateLimiter is not null) ct.ThrowIfCancellationRequested();
        IDisposable? reservation = null;
        var error = Options.TradeRateLimiter?.TryAcquire(operation, orders, false, out reservation);
        using (reservation)
        {
            if (error is not null) return new RestCallResult<T>(error);
            return await ReadOrderAsync<T>(endpoint, parameters, ct, target).ConfigureAwait(false);
        }
    }

    private async Task<RestCallResult<List<T>>> SendTradeListAsync<T>(string endpoint, ParameterCollection parameters, OkxTradeOrderTarget[] targets,
        IEnumerable<OkxTradeRateLimitOrder> orders, OkxTradeRateLimitOperation operation, CancellationToken ct) where T : OkxRestApiErrorBase
    {
        if (Options.TradeRateLimiter is not null) ct.ThrowIfCancellationRequested();
        IDisposable? reservation = null;
        var error = Options.TradeRateLimiter?.TryAcquire(operation, orders, true, out reservation);
        using (reservation)
        {
            if (error is not null) return new RestCallResult<List<T>>(error);
            return await ReadOrdersAsync<T>(endpoint, parameters, ct, targets).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Close all positions of an instrument via a market order.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="marginMode">Margin Mode</param>
    /// <param name="positionSide">Position Side</param>
    /// <param name="currency">Currency</param>
    /// <param name="autoCxl">Whether any pending orders for closing out needs to be automatically canceled when close position via a market order.</param>
    /// <param name="clientOrderId">Client-supplied ID. A combination of case-sensitive alphanumerics, all numbers, or all letters of up to 32 characters.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxTradeClosePositionResponse>> ClosePositionAsync(
        string instrumentId,
        OkxAccountMarginMode marginMode,
        OkxTradePositionSide? positionSide = null,
        string? currency = null,
        bool? autoCxl = null,
        string? clientOrderId = null,
        CancellationToken ct = default)
        => ClosePositionAsync(new OkxTradeClosePositionRequest
        {
            InstrumentId = instrumentId,
            MarginMode = marginMode,
            PositionSide = positionSide,
            Currency = currency,
            AutoCancel = autoCxl,
            ClientOrderId = clientOrderId
        }, ct);

    /// <summary>
    /// Close all positions of an instrument via a request model.
    /// </summary>
    /// <param name="request">Close position request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxTradeClosePositionResponse>> ClosePositionAsync(OkxTradeClosePositionRequest request, CancellationToken ct = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        if (string.IsNullOrWhiteSpace(request.InstrumentId)) throw new ArgumentException("InstrumentId is required.", nameof(request));
        if (!request.MarginMode.HasValue) throw new ArgumentException("MarginMode is required.", nameof(request));
        var instrumentId = request.InstrumentId!;

        var parameters = new ParameterCollection {
            {"instId", instrumentId },
        };
        parameters.AddOptionalEnum("posSide", request.PositionSide);
        parameters.AddEnum("mgnMode", request.MarginMode.Value);
        parameters.AddOptional("ccy", request.Currency);
        parameters.AddOptional("autoCxl", request.AutoCancel);
        parameters.AddOptional("clOrdId", request.ClientOrderId);
        parameters.AddOptional("tag", OkxConstants.BrokerId);

        return ProcessOneRequestAsync<OkxTradeClosePositionResponse>(GetUri("api/v5/trade/close-position"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Retrieve order details.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="orderId">Order ID</param>
    /// <param name="clientOrderId">Client Order ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxTradeOrder>> GetOrderAsync(
        string instrumentId,
        long? orderId = null,
        string? clientOrderId = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(instrumentId)) throw new ArgumentException("Instrument ID is required.", nameof(instrumentId));
        if (!orderId.HasValue && string.IsNullOrWhiteSpace(clientOrderId))
            throw new ArgumentException("Supply an order ID or client order ID.");
        var parameters = new ParameterCollection {
            {"instId", instrumentId },
        };
        parameters.AddOptional("ordId", orderId?.ToOkxString());
        parameters.AddOptional("clOrdId", clientOrderId);

        return ProcessOneRequestAsync<OkxTradeOrder>(GetUri("api/v5/trade/order"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve all incomplete orders under the current account.
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="instrumentFamily">Instrument family</param>
    /// <param name="orderType">Order Type</param>
    /// <param name="state">State</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ordId</param>
    /// <param name="before">Pagination of data to return records newer than the requested ordId</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeOrder>>> GetOpenOrdersAsync(
        OkxInstrumentType? instrumentType = null,
        string? instrumentId = null,
        string? instrumentFamily = null,
        OkxTradeOrderType? orderType = null,
        OkxTradeOrderState? state = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetOpenOrdersAsync(new OkxTradeOpenOrdersRequest
        {
            InstrumentType = instrumentType,
            InstrumentId = instrumentId,
            InstrumentFamily = instrumentFamily,
            OrderType = orderType,
            State = state,
            After = after,
            Before = before,
            Limit = limit
        }, ct);

    /// <summary>
    /// Retrieve open orders using a request model.
    /// </summary>
    /// <param name="request">Open orders request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeOrder>>> GetOpenOrdersAsync(OkxTradeOpenOrdersRequest request, CancellationToken ct = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("instType", request.InstrumentType);
        parameters.AddOptional("instFamily", request.InstrumentFamily);
        parameters.AddOptional("instId", request.InstrumentId);
        parameters.AddOptional("ordType", OrderTypeFilter(request.OrderType, request.OrderTypes));
        if (request.State is not (null or OkxTradeOrderState.Live or OkxTradeOrderState.PartiallyFilled))
            throw new ArgumentException("Only live or partially filled orders can be pending.", nameof(request));
        parameters.AddOptionalEnum("state", request.State);
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        return ProcessListRequestAsync<OkxTradeOrder>(GetUri("api/v5/trade/orders-pending"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve the completed order data for the last 7 days, and the incomplete orders that have been cancelled are only reserved for 2 hours.
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="instrumentFamily">Instrument family</param>
    /// <param name="orderType">Order Type</param>
    /// <param name="state">State</param>
    /// <param name="category">Category</param>
    /// <param name="after">Pagination of data to return records earlier than the requested order id</param>
    /// <param name="before">Pagination of data to return records newer than the requested order id</param>
    /// <param name="begin">Filter with a begin timestamp. Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="end">Filter with an end timestamp. Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeOrder>>> GetOrderHistoryAsync(
        OkxInstrumentType instrumentType,
        string? instrumentId = null,
        string? instrumentFamily = null,
        OkxTradeOrderType? orderType = null,
        OkxTradeOrderState? state = null,
        OkxOrderCategory? category = null,
        long? after = null,
        long? before = null,
        long? begin = null,
        long? end = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetOrderHistoryAsync(new OkxTradeOrderQueryRequest
        {
            InstrumentType = instrumentType,
            InstrumentId = instrumentId,
            InstrumentFamily = instrumentFamily,
            OrderType = orderType,
            State = state,
            Category = category,
            After = after,
            Before = before,
            Begin = begin,
            End = end,
            Limit = limit
        }, ct);

    /// <summary>
    /// Retrieve historical orders using a request model.
    /// </summary>
    /// <param name="request">Order history request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeOrder>>> GetOrderHistoryAsync(OkxTradeOrderQueryRequest request, CancellationToken ct = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        if (!request.InstrumentType.HasValue) throw new ArgumentException("InstrumentType is required.", nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddEnum("instType", request.InstrumentType.Value);
        parameters.AddOptional("instFamily", request.InstrumentFamily);
        parameters.AddOptional("instId", request.InstrumentId);
        parameters.AddOptional("ordType", OrderTypeFilter(request.OrderType, request.OrderTypes));
        ValidateHistoryFilters(request);
        parameters.AddOptionalEnum("state", request.State);
        parameters.AddOptionalEnum("category", request.Category);
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("begin", request.Begin?.ToOkxString());
        parameters.AddOptional("end", request.End?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        return ProcessListRequestAsync<OkxTradeOrder>(GetUri("api/v5/trade/orders-history"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Completed orders for the last three months. Canceled orders without fills are excluded.
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="instrumentFamily">Instrument family</param>
    /// <param name="orderType">Order Type</param>
    /// <param name="state">State</param>
    /// <param name="category">Category</param>
    /// <param name="after">Pagination of data to return records earlier than the requested order id</param>
    /// <param name="before">Pagination of data to return records newer than the requested order id</param>
    /// <param name="begin">Filter with a begin timestamp. Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="end">Filter with an end timestamp. Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeOrder>>> GetOrderArchiveAsync(
        OkxInstrumentType instrumentType,
        string? instrumentId = null,
        string? instrumentFamily = null,
        OkxTradeOrderType? orderType = null,
        OkxTradeOrderState? state = null,
        OkxOrderCategory? category = null,
        long? after = null,
        long? before = null,
        long? begin = null,
        long? end = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetOrderArchiveAsync(new OkxTradeOrderQueryRequest
        {
            InstrumentType = instrumentType,
            InstrumentId = instrumentId,
            InstrumentFamily = instrumentFamily,
            OrderType = orderType,
            State = state,
            Category = category,
            After = after,
            Before = before,
            Begin = begin,
            End = end,
            Limit = limit
        }, ct);

    /// <summary>
    /// Retrieve archived historical orders using a request model.
    /// </summary>
    /// <param name="request">Order archive request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeOrder>>> GetOrderArchiveAsync(OkxTradeOrderQueryRequest request, CancellationToken ct = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        if (!request.InstrumentType.HasValue) throw new ArgumentException("InstrumentType is required.", nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddEnum("instType", request.InstrumentType.Value);
        parameters.AddOptional("instFamily", request.InstrumentFamily);
        parameters.AddOptional("instId", request.InstrumentId);
        parameters.AddOptional("ordType", OrderTypeFilter(request.OrderType, request.OrderTypes));
        ValidateHistoryFilters(request);
        parameters.AddOptionalEnum("state", request.State);
        parameters.AddOptionalEnum("category", request.Category);
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("begin", request.Begin?.ToOkxString());
        parameters.AddOptional("end", request.End?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        return ProcessListRequestAsync<OkxTradeOrder>(GetUri("api/v5/trade/orders-history-archive"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    private static string? OrderTypeFilter(OkxTradeOrderType? single, IEnumerable<OkxTradeOrderType>? multiple)
    {
        if (single is null && multiple is null) return null;
        if (single.HasValue && multiple != null) throw new ArgumentException("Use either OrderType or OrderTypes.");
        var types = multiple?.ToArray() ?? [single!.Value];
        if (types.Length == 0) throw new ArgumentException("Supply at least one order type.", nameof(multiple));
        foreach (var type in types)
        {
            if (!Enum.IsDefined(typeof(OkxTradeOrderType), type)) throw new ArgumentOutOfRangeException(nameof(type));
            OkxTradeOrderPlaceRequest.ValidateRpiFields(type, null);
        }
        return string.Join(",", types.Select(type => MapConverter.GetString(type)));
    }

    private static void ValidateHistoryFilters(OkxTradeOrderQueryRequest request)
    {
        if (request.State is not (null or OkxTradeOrderState.Canceled or OkxTradeOrderState.Filled or OkxTradeOrderState.MmpCanceled))
            throw new ArgumentException("Unsupported order history state.", nameof(request));
        if (request.Category is not (null or OkxOrderCategory.TWAP or OkxOrderCategory.ADL or OkxOrderCategory.FullLiquidation
            or OkxOrderCategory.PartialLiquidation or OkxOrderCategory.Delivery or OkxOrderCategory.DDH))
            throw new ArgumentException("Unsupported order history category filter.", nameof(request));
    }

    /// <summary>
    /// Retrieve recently-filled transaction details in the last 3 days.
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="instrumentFamily">Instrument family</param>
    /// <param name="orderId">Order ID</param>
    /// <param name="transactionType">Transaction type</param>
    /// <param name="after">Pagination of data to return records earlier than the requested <see cref="OkxTradeTransaction.BillId"/></param>
    /// <param name="before">Pagination of data to return records newer than the requested <see cref="OkxTradeTransaction.BillId"/></param>
    /// <param name="begin">Filter with a begin timestamp. Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="end">Filter with an end timestamp. Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeTransaction>>> GetTradesAsync(
        OkxInstrumentType? instrumentType = null,
        string? instrumentId = null,
        string? instrumentFamily = null,
        long? orderId = null,
        OkxAccountBillSubType? transactionType = null,
        long? after = null,
        long? before = null,
        long? begin = null,
        long? end = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetTradesAsync(new OkxTradeTransactionQueryRequest
        {
            InstrumentType = instrumentType,
            InstrumentId = instrumentId,
            InstrumentFamily = instrumentFamily,
            OrderId = orderId,
            TransactionType = transactionType,
            After = after,
            Before = before,
            Begin = begin,
            End = end,
            Limit = limit
        }, ct);

    /// <summary>
    /// Retrieve recent trades using a request model.
    /// </summary>
    /// <param name="request">Trades query request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeTransaction>>> GetTradesAsync(OkxTradeTransactionQueryRequest request, CancellationToken ct = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("instType", request.InstrumentType);
        parameters.AddOptional("instFamily", request.InstrumentFamily);
        parameters.AddOptional("instId", request.InstrumentId);
        parameters.AddOptional("ordId", request.OrderId?.ToOkxString());
        parameters.AddOptionalEnum("subType", request.TransactionType);
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("begin", request.Begin?.ToOkxString());
        parameters.AddOptional("end", request.End?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        return ProcessListRequestAsync<OkxTradeTransaction>(GetUri("api/v5/trade/fills"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve recently-filled transaction details in the last 3 months.
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="instrumentFamily">Instrument family</param>
    /// <param name="orderId">Order ID</param>
    /// <param name="transactionType">Transaction type</param>
    /// <param name="after">Pagination of data to return records earlier than the requested <see cref="OkxTradeTransaction.BillId"/></param>
    /// <param name="before">Pagination of data to return records newer than the requested <see cref="OkxTradeTransaction.BillId"/></param>
    /// <param name="begin">Filter with a begin timestamp. Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="end">Filter with an end timestamp. Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns>RestCallResult containing enumerable OkxTransaction list</returns>
    public Task<RestCallResult<List<OkxTradeTransaction>>> GetTradesHistoryAsync(
        OkxInstrumentType instrumentType,
        string? instrumentId = null,
        string? instrumentFamily = null,
        long? orderId = null,
        OkxAccountBillSubType? transactionType = null,
        long? after = null,
        long? before = null,
        long? begin = null,
        long? end = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetTradesHistoryAsync(new OkxTradeTransactionQueryRequest
        {
            InstrumentType = instrumentType,
            InstrumentId = instrumentId,
            InstrumentFamily = instrumentFamily,
            OrderId = orderId,
            TransactionType = transactionType,
            After = after,
            Before = before,
            Begin = begin,
            End = end,
            Limit = limit
        }, ct);

    /// <summary>
    /// Retrieve trade history using a request model.
    /// </summary>
    /// <param name="request">Trade history request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeTransaction>>> GetTradesHistoryAsync(OkxTradeTransactionQueryRequest request, CancellationToken ct = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        if (!request.InstrumentType.HasValue) throw new ArgumentException("InstrumentType is required.", nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddEnum("instType", request.InstrumentType.Value);
        parameters.AddOptional("instFamily", request.InstrumentFamily);
        parameters.AddOptional("instId", request.InstrumentId);
        parameters.AddOptional("ordId", request.OrderId?.ToOkxString());
        parameters.AddOptionalEnum("subType", request.TransactionType);
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("begin", request.Begin?.ToOkxString());
        parameters.AddOptional("end", request.End?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        return ProcessListRequestAsync<OkxTradeTransaction>(GetUri("api/v5/trade/fills-history"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Get list of small convertibles and mainstream currencies. Only applicable to the crypto balance less than $10.
    /// </summary>
    /// <param name="source">Funding source</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxTradeEasyConvertCurrencyList>> GetEasyConvertCurrenciesAsync(
        OkxTradeEasyConvertSource? source = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("source", source);

        return ProcessOneRequestAsync<OkxTradeEasyConvertCurrencyList>(GetUri("api/v5/trade/easy-convert-currency-list"), HttpMethod.Get, ct, signed: true);
    }

    /// <summary>
    /// Convert small currencies to mainstream currencies.
    /// </summary>
    /// <param name="fromCcy">Type of small payment currency convert from. Maximum 5 currencies can be selected in one order</param>
    /// <param name="toCcy">Type of mainstream currency convert to. Only one receiving currency type can be selected in one order and cannot be the same as the small payment currencies.</param>
    /// <param name="source">Funding source</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeEasyConvertOrder>>> PlaceEasyConvertOrderAsync(
        IEnumerable<string> fromCcy,
        string toCcy,
        OkxTradeEasyConvertSource? source = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            {"fromCcy", ConversionCurrencies(fromCcy, toCcy, nameof(fromCcy)) },
            {"toCcy", toCcy },
        };
        parameters.AddOptionalEnum("source", source);

        return ProcessListRequestAsync<OkxTradeEasyConvertOrder>(GetUri("api/v5/trade/easy-convert"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Get the history and status of easy convert trades.
    /// </summary>
    /// <param name="after">Pagination of data to return records earlier than the requested time, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested time, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeEasyConvertOrderHistory>>> GetEasyConvertHistoryAsync(long? after = null, long? before = null, int limit = 100, CancellationToken ct = default)
    {
        limit.ValidateIntBetween(nameof(limit), 1, 100);

        var parameters = new ParameterCollection();
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxTradeEasyConvertOrderHistory>(GetUri("api/v5/trade/easy-convert-history"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Get list of debt currency data and repay currencies. Debt currencies include both cross and isolated debts.
    /// </summary>
    /// <param name="debtType">Debt type</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeOneClickRepayCurrencyList>>> GetOneClickRepayCurrenciesAsync(OkxTradeDebtType debtType, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("debtType", debtType);

        return ProcessListRequestAsync<OkxTradeOneClickRepayCurrencyList>(GetUri("api/v5/trade/one-click-repay-currency-list"), HttpMethod.Get, ct, signed: true, parameters);
    }

    /// <summary>
    /// Trade one-click repay to repay cross debts. Isolated debts are not applicable. The maximum repayment amount is based on the remaining available balance of funding and trading accounts.
    /// </summary>
    /// <param name="debtCcy">Debt currency type. Maximum 5 currencies can be selected in one order.</param>
    /// <param name="repayCcy">Repay currency type. Only one receiving currency type can be selected in one order and cannot be the same as the small payment currencies.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeOneClickRepayOrder>>> PlaceOneClickRepayOrderAsync(IEnumerable<string> debtCcy, string repayCcy, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            {"debtCcy", ConversionCurrencies(debtCcy, repayCcy, nameof(debtCcy)) },
            {"repayCcy", repayCcy },
        };

        return ProcessListRequestAsync<OkxTradeOneClickRepayOrder>(GetUri("api/v5/trade/one-click-repay"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Get the history and status of one-click repay trades.
    /// </summary>
    /// <param name="after">Pagination of data to return records earlier than the requested time, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested time, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeOneClickRepayOrder>>> GetOneClickRepayHistoryAsync(long? after = null, long? before = null, int limit = 100, CancellationToken ct = default)
    {
        limit.ValidateIntBetween(nameof(limit), 1, 100);

        var parameters = new ParameterCollection();
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxTradeOneClickRepayOrder>(GetUri("api/v5/trade/one-click-repay-history"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Get list of debt currency data and repay currencies.
    /// Applicable to SPOT mode, Multi-currency margin mode, and Portfolio margin mode.
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeOneClickRepayCurrencyListV2>>> GetOneClickRepayCurrenciesV2Async(CancellationToken ct = default)
    {
        return ProcessListRequestAsync<OkxTradeOneClickRepayCurrencyListV2>(GetUri("api/v5/trade/one-click-repay-currency-list-v2"), HttpMethod.Get, ct, signed: true);
    }

    /// <summary>
    /// Trade one-click repay to repay debts.
    /// Applicable to SPOT mode, Multi-currency margin mode, and Portfolio margin mode.
    /// </summary>
    /// <param name="debtCcy">Debt currency</param>
    /// <param name="repayCcyList">Repay currency list, e.g. ["USDC","BTC"]. The priority of currency to repay is consistent with the order in the array. (The first item has the highest priority)</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeOneClickRepayOrderV2>>> PlaceOneClickRepayOrderV2Async(string debtCcy, IEnumerable<string> repayCcyList, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            {"debtCcy", debtCcy },
            {"repayCcyList", BodyArray(repayCcyList, requiredField: nameof(repayCcyList)) },
        };

        return ProcessListRequestAsync<OkxTradeOneClickRepayOrderV2>(GetUri("api/v5/trade/one-click-repay-v2"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    // Only Easy Convert and the original one-click repayment have these restrictions.
    private static Func<object> ConversionCurrencies(IEnumerable<string> currencies, string target, string name)
        => BodyArray(currencies, currency => string.Equals(currency, target, StringComparison.OrdinalIgnoreCase)
            ? throw new ArgumentException("The target currency cannot be in the input list.", name)
            : currency, name, maximum: 5);

    /// <summary>
    /// Get the history and status of one-click repay trades in the past 7 days. Only applicable to SPOT mode.
    /// </summary>
    /// <param name="after">Pagination of data to return records earlier than the requested time, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested time, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxTradeOneClickRepayOrderHistoryV2>>> GetOneClickRepayHistoryV2Async(long? after = null, long? before = null, int limit = 100, CancellationToken ct = default)
    {
        limit.ValidateIntBetween(nameof(limit), 1, 100);

        var parameters = new ParameterCollection();
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxTradeOneClickRepayOrderHistoryV2>(GetUri("api/v5/trade/one-click-repay-history-v2"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Cancel all the MMP pending orders of an instrument family.
    /// Only applicable to Option in Portfolio Margin mode, and MMP privilege is required.
    /// </summary>
    /// <param name="instrumentType">Instrument type</param>
    /// <param name="instrumentFamily">Instrument family</param>
    /// <param name="lockInterval">Lock interval(ms)
    /// The range should be [0, 10 000]
    /// The default is 0. You can set it as "0" if you want to unlock it immediately.
    /// Error 54008 applies during the lock interval, unlike 51034 when MMP is triggered.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<bool?>> MassCancelAsync(
        OkxInstrumentType instrumentType,
        string instrumentFamily,
        int? lockInterval = null,
        CancellationToken ct = default)
    {
        OkxTradeMassCancelRequest.Validate(instrumentType, instrumentFamily, lockInterval);

        var parameters = new ParameterCollection {
            { "instFamily", instrumentFamily },
        };
        parameters.AddEnum("instType", instrumentType);
        parameters.AddOptionalString("lockInterval", lockInterval);

        var result = await ProcessBooleanRequestAsync<OkxBooleanResponse>(GetUri("api/v5/trade/mass-cancel"), HttpMethod.Post, ct, bodyParameters: parameters).ConfigureAwait(false);
        return result.As(result.Data?.Result);
    }

    /// <summary>
    /// Cancel all pending orders after the countdown timeout. Applicable to all trading symbols through order book (except Spread trading)
    /// </summary>
    /// <param name="timeout">The countdown for order cancellation, with second as the unit. Range of value can be 0, [10, 120]. Setting timeOut to 0 disables Cancel All After.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxCancelAllAfter>> CancelAllAfterAsync(int timeout, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection {
            { "timeOut", timeout.ToOkxString() },
        };

        return ProcessOneRequestAsync<OkxCancelAllAfter>(GetUri("api/v5/trade/cancel-all-after"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Get account rate limit related information.
    /// Only new order requests and amendment order requests will be counted towards this limit. For batch order requests consisting of multiple orders, each order will be counted individually.
    /// For details, please refer to Fill ratio based sub-account rate limit
    /// This query does not change the configured TradeRateLimiter. Apply current accRateLimit explicitly when appropriate;
    /// nextAccRateLimit is not the active cap. SPOT/MARGIN and MMP orders are exempt under the current account-limit rules.
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxTradeAccountRateLimit>> GetAccountRateLimitAsync(CancellationToken ct = default)
    {
        return ProcessOneRequestAsync<OkxTradeAccountRateLimit>(GetUri("api/v5/trade/account-rate-limit"), HttpMethod.Get, ct, signed: true);
    }

    /// <summary>
    /// This endpoint is used to precheck the account information before and after placing the order.
    /// Only applicable to Multi-currency margin mode, and Portfolio margin mode.
    /// </summary>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT</param>
    /// <param name="tradeMode">Trade mode.
    /// Margin mode cross isolated
    /// Non-Margin mode cash
    /// spot_isolated (only applicable to SPOT lead trading, tdMode should be spot_isolated for SPOT lead trading.)</param>
    /// <param name="orderSide">Order side, buy sell</param>
    /// <param name="positionSide">Position side</param>
    /// <param name="orderType">Order type</param>
    /// <param name="size">Quantity to buy or sell</param>
    /// <param name="price">Order price. Only applicable to limit,post_only,fok,ioc,mmp,mmp_and_post_only order.</param>
    /// <param name="reduceOnly">Whether orders can only reduce in position size.
    /// Valid options: true or false. The default value is false.
    /// Only applicable to MARGIN orders, and FUTURES/SWAP orders in net mode
    /// Only applicable to Spot and futures mode and Multi-currency margin</param>
    /// <param name="quantityType">Whether the target currency uses the quote or base currency.
    /// base_ccy: Base currency ,quote_ccy: Quote currency
    /// Only applicable to SPOT Market Orders
    /// Default is quote_ccy for buy, base_ccy for sell</param>
    /// <param name="outcome">Event contract outcome side. Only applicable and required for EVENTS.</param>
    /// <param name="attachedAlgoOrders">TP/SL information attached when placing order</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxTradeOrderPrecheck>> OrderPrecheckAsync(
        string instrumentId,
        OkxTradeMode tradeMode,
        OkxTradeOrderSide orderSide,
        OkxTradeOrderType orderType,
        decimal size,
        decimal? price = null,
        bool? reduceOnly = null,
        OkxTradePositionSide? positionSide = null,
        OkxTradeQuantityType? quantityType = null,
        OkxTradeEventOutcome? outcome = null,
        IEnumerable<OkxTradeOrderPlaceRequestAttachedAlgo>? attachedAlgoOrders = null,

        CancellationToken ct = default)
        => OrderPrecheckAsync(new OkxTradeOrderPrecheckRequest
        {
            InstrumentId = instrumentId,
            TradeMode = tradeMode,
            OrderSide = orderSide,
            OrderType = orderType,
            Size = size,
            Price = price,
            ReduceOnly = reduceOnly,
            PositionSide = positionSide,
            QuantityType = quantityType,
            Outcome = outcome,
            AttachedAlgoOrders = attachedAlgoOrders
        }, ct);

    /// <summary>
    /// Precheck an order using a request model.
    /// </summary>
    /// <param name="request">Order precheck request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxTradeOrderPrecheck>> OrderPrecheckAsync(OkxTradeOrderPrecheckRequest request, CancellationToken ct = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        if (string.IsNullOrWhiteSpace(request.InstrumentId)) throw new ArgumentException("InstrumentId is required.", nameof(request));
        if (!request.TradeMode.HasValue) throw new ArgumentException("TradeMode is required.", nameof(request));
        if (!request.OrderSide.HasValue) throw new ArgumentException("OrderSide is required.", nameof(request));
        if (!request.OrderType.HasValue) throw new ArgumentException("OrderType is required.", nameof(request));
        OkxTradeOrderPlaceRequest.ValidateRpiFields(request.OrderType.Value, null);
        if (!request.Size.HasValue) throw new ArgumentException("Size is required.", nameof(request));
        OkxOrderInput.RequirePositive(request.Size.Value, nameof(request.Size));
        var instrumentId = request.InstrumentId!;

        var parameters = new ParameterCollection {
            {"instId", instrumentId },
            {"sz", request.Size.Value.ToOkxString() },
        };
        parameters.AddEnum("tdMode", request.TradeMode.Value);
        parameters.AddEnum("side", request.OrderSide.Value);
        parameters.AddOptionalEnum("posSide", request.PositionSide);
        parameters.AddEnum("ordType", request.OrderType.Value);
        parameters.AddOptional("px", request.Price?.ToOkxString());
        parameters.AddOptional("reduceOnly", request.ReduceOnly);
        parameters.AddOptionalEnum("tgtCcy", request.QuantityType);
        parameters.AddOptionalEnum("outcome", request.Outcome);
        parameters.AddOptional("attachAlgoOrds", PrepareAttachments(request.AttachedAlgoOrders));

        return ProcessOneRequestAsync<OkxTradeOrderPrecheck>(GetUri("api/v5/trade/order-precheck"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }
}
