namespace OKX.Api.Base;

/// <summary>
/// OKX WebSocket Api Base Client
/// </summary>
public abstract class OkxBaseSocketClient : WebSocketApiClient
{
    private const string ServiceUpgradeNoticeHandler = "service-upgrade-notice";
    private const string PortRetirementNoticeHandler = "port-retirement-notice";
    private const string ChannelConnectionCountHandler = "channel-connection-count";
    private const string SubscriptionAcknowledgementHandler = "subscription-acknowledgement";
    private readonly AsyncLocal<UnsubscribeConfirmation?> _unsubscribeConfirmation = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<WebSocketSubscription, byte> _confirmedUnsubscribes = new();

    /// <summary>
    /// Application logger for WebSocket diagnostics. The SDK does not receive this logger.
    /// </summary>
    public ILogger Logger { get; }

    /// <summary>
    /// Client Options
    /// </summary>
    public OkxWebSocketApiOptions Options { get; }

    /// <summary>
    /// Raised when OKX reports that a public, private, or business WebSocket connection will close for a service upgrade.
    /// </summary>
    public event Action<OkxSocketServiceUpgradeNotice>? ServiceUpgradeNotice;

    /// <summary>Port 8443 retirement warning (64010). The connection stays open.</summary>
    public event Action<OkxSocketServiceUpgradeNotice>? PortRetirementNotice;

    /// <summary>
    /// Raised for server channel connection counts and connection-limit termination notices.
    /// A subscription acknowledgement does not guarantee that a subsequent limit error will not terminate it.
    /// No automatic reconnect or subscription restoration is performed by this event.
    /// </summary>
    public event Action<OkxSocketChannelConnectionCount>? ChannelConnectionCount;

    /// <summary>
    /// Legacy client-level flag updated by authentication attempts, not a per-connection readiness/disconnect signal.
    /// </summary>
    public bool IsAuthendicated { get; private set; }

    /// <summary>
    /// OKXWebSocketBaseClient Constructor
    /// </summary>
    public OkxBaseSocketClient() : this(null, new OkxWebSocketApiOptions())
    {
    }

    /// <summary>
    /// OKXWebSocketBaseClient Constructor
    /// </summary>
    /// <param name="options">Options</param>
    public OkxBaseSocketClient(OkxWebSocketApiOptions options) : this(null, options)
    {
    }

    /// <summary>
    /// OKXWebSocketBaseClient Constructor
    /// </summary>
    /// <param name="logger">ILogger</param>
    /// <param name="options">Options</param>
    public OkxBaseSocketClient(ILogger? logger, OkxWebSocketApiOptions options)
        : base(Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, options)
    {
        // ApiSharp logs entire frames, including login credentials, before calling ILogger.
        Logger = logger ?? LoggerFactory.CreateLogger("OKX.Api");
        RateLimitPerConnectionPerSecond = 4;
        IgnoreHandlingList = ["pong"];
        Options = options;

        SetDataInterpreter(DecompressData, CheckFrame);
        AddGenericHandler(ServiceUpgradeNoticeHandler, HandleServiceUpgradeNotice);
        AddGenericHandler(PortRetirementNoticeHandler, HandleServiceUpgradeNotice);
        AddGenericHandler(ChannelConnectionCountHandler, HandleChannelConnectionCount);
        // Intermediate ACKs keep their pending request open and must not become unhandled-message warnings.
        AddGenericHandler(SubscriptionAcknowledgementHandler,
            _ => LogEvent(LogLevel.Debug, "Subscription acknowledgement"));
        SendPeriodic("Ping", TimeSpan.FromSeconds(5), con => "ping");
    }

    // Only fixed event names. Neither exception objects nor server strings are safe log fields.
    private void LogEvent(LogLevel level, string name)
    {
        try
        {
            if (Logger.IsEnabled(level)) Logger.Log(level, "WebSocket: {Event}", name);
        }
        catch (Exception)
        {
            // A failing provider must not change authentication or prevent event delivery.
        }
    }

    private string CheckFrame(string frame)
    {
        if (frame is "" or "pong") return frame;
        // ApiSharp 4.5.1 retries failed JSON parsing without a logger. That fallback
        // writes the entire malformed frame to System.Diagnostics.Trace on failure.
        try
        {
            // Use the SDK's JSON reader without building a second object tree. Skip()
            // can stop at EOF on a truncated object, so require the closing token.
            using var reader = new JsonTextReader(new StringReader(frame));
            if (reader.Read() && reader.TokenType == JsonToken.StartObject)
            {
                reader.Skip();
                if (reader.TokenType == JsonToken.EndObject && reader.Depth == 0 && !reader.Read())
                    return frame;
            }
        }
        catch (JsonException)
        {
            // Parser details can contain the frame.
        }
        LogEvent(LogLevel.Warning, "Invalid JSON frame ignored");
        return string.Empty;
    }

    /// <summary>
    /// Close a local subscription using the existing SDK lifecycle and report server acknowledgement separately.
    /// SDK local closure is still attempted on missing/rejected acknowledgements; no retry or compensating request is sent.
    /// Success requires both local closure and acknowledgements for every requested argument.
    /// </summary>
    /// <param name="subscription">A user subscription owned by this client.</param>
    /// <returns>Local closure and server confirmation, including on failure. Raw contains the terminal ACK/error, not an ACK history.</returns>
    public async Task<CallResult<OkxSocketUnsubscribeResult>> UnsubscribeWithConfirmationAsync(WebSocketUpdateSubscription subscription)
    {
        if (subscription is null) throw new ArgumentNullException(nameof(subscription));
        var connection = subscription.GetConnection();
        var target = subscription.GetSubscription();
        if (!target.UserSubscription || !WebSocketConnections.TryGetValue(connection.Id, out var ownedConnection)
            || !ReferenceEquals(connection, ownedConnection))
            return UnsubscribeFailure(connection, target, "Subscription is not a user subscription owned by this client; no request was sent.");

        if (!_confirmedUnsubscribes.TryAdd(target, 0))
            return UnsubscribeFailure(connection, target, "A confirmed unsubscribe is already in progress; no additional request was sent. Outcome is uncertain.");

        var previous = _unsubscribeConfirmation.Value;
        var confirmation = new UnsubscribeConfirmation(connection, target);
        try
        {
            if (target.Closed || !ReferenceEquals(connection.GetSubscription(target.Id), target))
                return UnsubscribeFailure(connection, target, "Subscription is marked closed or absent; remote removal is not confirmed by this call.");

            // Capture the protected helper's result within this SDK close call only. AsyncLocal isolates
            // concurrent subscriptions without mutating SDK confirmation state or sending a second request.
            _unsubscribeConfirmation.Value = confirmation;
            await connection.CloseAsync(target).ConfigureAwait(false);
            var response = confirmation.Response ?? new CallResult<object>(new ServerError(
                "Unsubscribe not confirmed: no server acknowledgement was awaited; outcome is uncertain."));
            var outcome = new OkxSocketUnsubscribeResult(target.Id, IsLocallyClosed(connection, target), response.Success);
            if (response.Success && !outcome.LocalClosed)
                return new CallResult<object>(new InvalidOperationError("Server acknowledged unsubscribe but local closure did not complete."), response.Raw).As(outcome);
            return response.As(outcome);
        }
        finally
        {
            _unsubscribeConfirmation.Value = previous;
            _confirmedUnsubscribes.TryRemove(target, out _);
        }
    }

    #region Overrided Methods
    /// <inheritdoc />
    protected override AuthenticationProvider CreateAuthenticationProvider(ApiCredentials credentials)
        => new OkxAuthenticationProvider((OkxApiCredentials)credentials);

    /// <inheritdoc />
    protected override async Task<CallResult<bool>> AuthenticateAsync(WebSocketConnection connection)
    {
        IsAuthendicated = false;
        // Check Point
        // if (connection.Authenticated)
        //    return new CallResult<bool>(true, null);

        // Credentials
        var creds = AuthenticationProvider.Credentials;

        // Check Point
        if (creds is null || creds.Key is null || creds.Secret is null || ((OkxApiCredentials)creds).PassPhrase is null)
            return new CallResult<bool>(new NoApiCredentialsError());

        // Get Credentials
        var key = creds.Key.GetString();
        var secret = creds.Secret.GetString();
        var passphrase = ((OkxApiCredentials)creds).PassPhrase.GetString();

        // Check Point
        if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(secret) || string.IsNullOrEmpty(passphrase))
            return new CallResult<bool>(new NoApiCredentialsError());

        // Timestamp
        var timestamp = (DateTime.UtcNow.ToUnixTimeMilliSeconds() / 1000.0m).ToString(OkxConstants.OkxCultureInfo);

        // Signature
        var signtext = timestamp + "GET" + "/users/self/verify";
        var hmacEncryptor = new HMACSHA256(Encoding.ASCII.GetBytes(secret));
        var signature = OkxAuthenticationProvider.Base64Encode(hmacEncryptor.ComputeHash(Encoding.UTF8.GetBytes(signtext)));
        var request = new OkxSocketAuthRequest(OkxSocketOperation.Login, new OkxSocketAuthRequestArgument
        {
            ApiKey = key,
            Passphrase = passphrase,
            Timestamp = timestamp,
            Signature = signature,
        });

        // Try to Login
        var result = new CallResult<bool>(new ServerError("No response from server"));
        var authenticationLock = new object();
        var waiting = true;
        var completed = false;
        try
        {
            await connection.SendAndWaitAsync(request, TimeSpan.FromSeconds(10), data =>
            {
                lock (authenticationLock)
                {
                    if (!waiting || completed || data.Type != JTokenType.Object || data["event"]?.Type != JTokenType.String
                        || ((string?)data["event"] != "login" && !IsAuthenticationError(data)))
                        return false;

                    completed = true;
                    var authResponse = Deserialize<OkxSocketResponse>(data);
                    if (!authResponse)
                    {
                        LogEvent(LogLevel.Warning, "Invalid login response");
                        result = new CallResult<bool>(authResponse.Error!);
                        return true;
                    }
                    if (!authResponse.Data.Success)
                    {
                        var message = authResponse.Data.ErrorMessage;
                        LogEvent(LogLevel.Warning, "Login rejected");
                        var codeText = authResponse.Data.ErrorCode;
                        var error = int.TryParse(codeText, out var code)
                            ? new ServerError(code, message) : new ServerError($"{codeText}, {message}");
                        result = new CallResult<bool>(error, data.ToString());
                        return true;
                    }

                    LogEvent(LogLevel.Debug, "Login succeeded");
                    result = new CallResult<bool>(true);
                    IsAuthendicated = true;
                    return true;
                }
            }).ConfigureAwait(false);
        }
        finally
        {
            // The SDK may retain this callback after completion, timeout, or a send exception.
            lock (authenticationLock) waiting = false;
        }

        return result;
    }

    private static CallResult<T> OrderReply<T, TItem>(JToken data, bool single, OkxTradeOrderTarget[] targets) where TItem : OkxRestApiErrorBase
    {
        var (items, error) = OkxTradeAcknowledgements.Read<TItem>(data, single ? 1 : targets.Length, single, socket: true, targets);
        object? outcome = single ? items?.SingleOrDefault() : items;
        var result = outcome is T typed ? typed : default!;
        return error is null ? new CallResult<T>(result, data.ToString()) : new CallResult<T>(error, data.ToString()).As(result);
    }

    private CallResult<T> SpreadReply<T, TItem>(JToken data, OkxTradeOrderTarget target) where TItem : OkxRestApiErrorBase
    {
        var (item, error) = OkxOrderAcknowledgement.Read<TItem>(data, target);
        if (item is null && error?.Code is null) LogEvent(LogLevel.Warning, "Invalid trading response");
        var result = item is T typed ? typed : default!;
        return error is null ? new CallResult<T>(result, data.ToString()) : new CallResult<T>(error, data.ToString()).As(result);
    }

    /// <inheritdoc />
    protected override bool HandleQueryResponse<T>(WebSocketConnection connection, object request, JToken data, out CallResult<T>? callResult)
    {
        callResult = null;

        // Ping Request
        if (request.ToString() == "ping" && data.ToString() == "pong")
        {
            return true;
        }

        if (data.Type != JTokenType.Object)
            return false;

        // Web Socket Orders
        if (data["id"]?.Type == JTokenType.String && data["op"]?.Type == JTokenType.String)
        {
            var id = (string)data["id"]!;
            var op = (string)data["op"]!;

            var placeOrderRequest = op == "order" && request is OkxSocketRequest<OkxTradeOrderPlaceRequest> socRequest01 && socRequest01.RequestId == id && socRequest01.Operation == OkxSocketOperation.Order;
            var amendOrderRequest = op == "amend-order" && request is OkxSocketRequest<OkxTradeOrderAmendRequest> socRequest02 && socRequest02.RequestId == id && socRequest02.Operation == OkxSocketOperation.AmendOrder;
            var cancelOrderRequest = op == "cancel-order" && request is OkxSocketRequest<OkxTradeOrderCancelRequest> socRequest03 && socRequest03.RequestId == id && socRequest03.Operation == OkxSocketOperation.CancelOrder;
            var massCancelOrderRequest = op == "mass-cancel" && request is OkxSocketRequest<OkxTradeMassCancelRequest> socRequest04 && socRequest04.RequestId == id && socRequest04.Operation == OkxSocketOperation.MassCancel;
            var spreadMassCancelOrderRequest = op == "sprd-mass-cancel" && request is OkxSocketRequest<OkxSpreadMassCancelRequest> socRequest11 && socRequest11.RequestId == id && socRequest11.Operation == OkxSocketOperation.SpreadMassCancel;
            var placeBatchOrdersRequest = op == "batch-orders" && request is OkxSocketRequest<OkxTradeOrderPlaceRequest> socRequest05 && socRequest05.RequestId == id && socRequest05.Operation == OkxSocketOperation.BatchOrders;
            var amendBatchOrdersRequest = op == "batch-amend-orders" && request is OkxSocketRequest<OkxTradeOrderAmendRequest> socRequest06 && socRequest06.RequestId == id && socRequest06.Operation == OkxSocketOperation.BatchAmendOrders;
            var cancelBatchOrdersRequest = op == "batch-cancel-orders" && request is OkxSocketRequest<OkxTradeOrderCancelRequest> socRequest07 && socRequest07.RequestId == id && socRequest07.Operation == OkxSocketOperation.BatchCancelOrders;
            if (placeOrderRequest || placeBatchOrdersRequest)
            {
                callResult = OrderReply<T, OkxTradeOrderPlaceResponse>(data, placeOrderRequest,
                    ((OkxSocketRequest<OkxTradeOrderPlaceRequest>)request).Arguments.Select(OkxTradeOrderTarget.From).ToArray());
                return true;
            }
            if (amendOrderRequest || amendBatchOrdersRequest)
            {
                callResult = OrderReply<T, OkxTradeOrderAmend>(data, amendOrderRequest,
                    ((OkxSocketRequest<OkxTradeOrderAmendRequest>)request).Arguments.Select(OkxTradeOrderTarget.From).ToArray());
                return true;
            }
            if (cancelOrderRequest || cancelBatchOrdersRequest)
            {
                callResult = OrderReply<T, OkxTradeOrderCancel>(data, cancelOrderRequest,
                    ((OkxSocketRequest<OkxTradeOrderCancelRequest>)request).Arguments.Select(OkxTradeOrderTarget.From).ToArray());
                return true;
            }

            if (op == "sprd-order" && request is OkxSocketRequest<OkxSpreadOrderPlaceRequest>
                { Operation: OkxSocketOperation.SpreadOrder, Arguments.Count: 1 } spreadPlace && spreadPlace.RequestId == id)
            {
                var place = spreadPlace.Arguments[0];
                callResult = SpreadReply<T, OkxSpreadOrderPlace>(data, new(null, place.ClientOrderId));
                return true;
            }
            if (op == "sprd-amend-order" && request is OkxSocketRequest<OkxSpreadOrderAmendRequest>
                { Operation: OkxSocketOperation.SpreadAmendOrder, Arguments.Count: 1 } spreadAmend && spreadAmend.RequestId == id)
            {
                var amend = spreadAmend.Arguments[0];
                callResult = SpreadReply<T, OkxSpreadOrderAmend>(data, new(amend.OrderId, amend.ClientOrderId, amend.RequestId));
                return true;
            }
            if (op == "sprd-cancel-order" && request is OkxSocketRequest<OkxSpreadOrderCancelRequest>
                { Operation: OkxSocketOperation.SpreadCancelOrder, Arguments.Count: 1 } spreadCancel && spreadCancel.RequestId == id)
            {
                var cancel = spreadCancel.Arguments[0];
                callResult = SpreadReply<T, OkxSpreadOrderCancel>(data, new(cancel.OrderId, cancel.ClientOrderId));
                return true;
            }

            if (!massCancelOrderRequest && !spreadMassCancelOrderRequest) return false;

            if (!OkxResponseCode.TryRead(data["code"], out var code))
            {
                callResult = new(new ServerError("Missing or invalid OKX command result code."), data.ToString());
                return true;
            }
            if (code != 0)
            {
                var message = data["msg"]?.Type == JTokenType.String ? (string?)data["msg"] : null;
                if (string.IsNullOrWhiteSpace(message)) message = $"OKX websocket error {code}";
                callResult = new(new ServerError(code, message!), data.ToString());
                return true;
            }

            if (data["data"] is not JArray { Count: 1 } rows || rows[0] is not JObject row
                || row["result"]?.Type != JTokenType.Boolean)
            {
                callResult = new(new ServerError("Expected one OKX mass cancellation result."), data.ToString());
                return true;
            }
            var accepted = (bool)row["result"]!;
            var result = (T)(object)new OkxBooleanResponse { Result = accepted };
            callResult = accepted ? new(result, data.ToString())
                : new CallResult<T>(new ServerError("OKX did not confirm mass cancellation."), data.ToString()).As(result);
            return true;
        }

        // Unidentified event:error messages are not evidence of a trading-query outcome.
        // Authentication has its own response wait; login replies cannot complete trading queries either.
        if (request is OkxSocketAuthRequest { Operation: OkxSocketOperation.Login }
            && data["event"]?.Type == JTokenType.String && (string?)data["event"] == "login")
        {
            var desResult = Deserialize<T>(data);
            if (!desResult)
            {
                LogEvent(LogLevel.Warning, "Invalid login response");
                return false;
            }

            callResult = new CallResult<T>(desResult.Data);
            return true;
        }

        return false;
    }

    /// <inheritdoc />
    protected override bool HandleSubscriptionResponse(WebSocketConnection connection, WebSocketSubscription subscription, object request, JToken data, out CallResult<object>? callResult)
    {
        callResult = null;
        if (request is not OkxSocketRequest { Operation: OkxSocketOperation.Subscribe } socketRequest)
            return false;
        if (socketRequest.Arguments is null)
            return false;
        // A standalone response cannot confirm an entire multi-argument request.
        // SubscribeAndWaitAsync keeps the remaining arguments local to each send attempt.
        return HandleSubscriptionAcknowledgement(socketRequest, data, socketRequest.Arguments.ToList(), out callResult);
    }

    /// <inheritdoc />
    public override async Task<CallResult<bool>> SubscribeAndWaitAsync(WebSocketConnection connection, object request, WebSocketSubscription subscription)
    {
        if (request is not OkxSocketRequest { Operation: OkxSocketOperation.Subscribe } socketRequest)
            return await base.SubscribeAndWaitAsync(connection, request, subscription).ConfigureAwait(false);

        subscription.Confirmed = false;
        if (socketRequest.Arguments is null || socketRequest.Arguments.Count == 0)
            return new CallResult<bool>(new InvalidOperationError("A subscription requires at least one argument."));

        // Keep the stored request unchanged. SDK reconnects call this method again, with fresh ACK state/ID.
        var wireRequest = socketRequest with { RequestId = socketRequest.RequestId ?? Guid.NewGuid().ToString("N") };
        var response = await WaitForSubscriptionAcknowledgementAsync(connection, wireRequest, ClientOptions.ResponseTimeout).ConfigureAwait(false);

        if (response.Success)
        {
            subscription.Confirmed = true;
            return new CallResult<bool>(true, response.Raw);
        }

        return new CallResult<bool>(response.Error!, response.Raw);
    }

    /// <inheritdoc />
    protected override bool MessageMatchesHandler(WebSocketConnection connection, JToken message, object request)
    {
        // Ping Request
        if (request.ToString() == "ping" && message.ToString() == "pong")
            return true;

        // Check Point
        if (message.Type != JTokenType.Object)
            return false;

        // Socket Request
        if (request is OkxSocketRequest hRequest)
        {
            // Check for Error
            if (message is JObject && message["event"] is not null && (string)message["event"]! == "error" && message["code"] is not null && message["msg"] is not null)
                return false;

            // Check for Channel
            if (hRequest.Operation != OkxSocketOperation.Subscribe || message["arg"] is null || message["arg"]!["channel"] is null)
                return false;

            // Compare Request and Response Arguments
            if (!TryDeserializeSocketRequestArgument(message["arg"], out var resArg))
                return false;

            // Check Data
            var data = message["data"];
            if (data?.HasValues ?? false)
            {
                if (hRequest.Arguments is not null)
                {
                    foreach (var arg in hRequest.Arguments)
                    {
                        // Orders pushes may identify a concrete instrument within an ANY/type/family subscription.
                        // Subscribe/unsubscribe acknowledgements still require exact argument equality.
                        if (arg.Channel == "orders"
                            ? OrderPushArgumentsMatch(arg, resArg!)
                            : SocketArgumentsMatch(arg, resArg!))
                        {
                            return true;
                        }
                    }
                }
            }
        }

        return false;
    }

    /// <inheritdoc />
    protected override bool MessageMatchesHandler(WebSocketConnection connection, JToken message, string identifier)
    {
        if (identifier == SubscriptionAcknowledgementHandler)
            return message.Type == JTokenType.Object && message["event"]?.Type == JTokenType.String
                && (string?)message["event"] is "subscribe" or "unsubscribe"
                && (string.IsNullOrEmpty(message["code"]?.ToString()) || message["code"]!.ToString() == "0")
                && TryDeserializeSocketRequestArgument(message["arg"], out var argument) && !string.IsNullOrEmpty(argument!.Channel);

        if (identifier == ChannelConnectionCountHandler)
            return message.Type == JTokenType.Object
                && ((string?)message["event"] == "channel-conn-count"
                    || (string?)message["event"] == "channel-conn-count-error");

        return identifier is ServiceUpgradeNoticeHandler or PortRetirementNoticeHandler
            && message.Type == JTokenType.Object
            && (string?)message["event"] == "notice"
            && (string?)message["code"] == (identifier == ServiceUpgradeNoticeHandler ? "64008" : "64010");
    }

    /// <inheritdoc />
    protected override async Task<bool> UnsubscribeAsync(WebSocketConnection connection, WebSocketSubscription subscription)
    {
        if (subscription is null || subscription.Request is null)
            return false;

        if (subscription.Request is not OkxSocketRequest subscriptionRequest
            || subscriptionRequest.Arguments is null || subscriptionRequest.Arguments.Count == 0)
            return false;

        var request = new OkxSocketRequest(OkxSocketOperation.Unsubscribe, subscriptionRequest.Arguments);
        // Orders documents id for both operations; the general unsubscribe table does not.
        if (request.Arguments.All(argument => argument.Channel == "orders"))
            request.RequestId = Guid.NewGuid().ToString("N");
        var response = await WaitForSubscriptionAcknowledgementAsync(connection, request, TimeSpan.FromSeconds(10)).ConfigureAwait(false);
        var confirmation = _unsubscribeConfirmation.Value;
        if (confirmation is not null && ReferenceEquals(confirmation.Connection, connection)
            && ReferenceEquals(confirmation.Subscription, subscription))
            confirmation.Response = response;
        return response.Success;
    }
    #endregion

    #region Private Methods
    private static bool IsLocallyClosed(WebSocketConnection connection, WebSocketSubscription subscription)
        => subscription.Closed && !ReferenceEquals(connection.GetSubscription(subscription.Id), subscription);

    private static CallResult<OkxSocketUnsubscribeResult> UnsubscribeFailure(WebSocketConnection connection, WebSocketSubscription subscription, string message)
        => new CallResult<object>(new InvalidOperationError(message))
            .As(new OkxSocketUnsubscribeResult(subscription.Id, IsLocallyClosed(connection, subscription), false));

    private sealed class UnsubscribeConfirmation(WebSocketConnection connection, WebSocketSubscription subscription)
    {
        public WebSocketConnection Connection { get; } = connection;
        public WebSocketSubscription Subscription { get; } = subscription;
        public CallResult<object>? Response { get; set; }
    }

    private static async Task<CallResult<object>> WaitForSubscriptionAcknowledgementAsync(
        WebSocketConnection connection, OkxSocketRequest request, TimeSpan timeout)
    {
        var remaining = request.Arguments.ToList();
        var acknowledgementLock = new object();
        var waiting = true;
        CallResult<object>? response = null;
        try
        {
            await connection.SendAndWaitAsync(request, timeout, data =>
            {
                lock (acknowledgementLock)
                    return waiting && response is null && HandleSubscriptionAcknowledgement(request, data, remaining, out response);
            }).ConfigureAwait(false);
        }
        finally
        {
            // ApiSharp can retain completed/timed-out pending handlers temporarily. Late ACKs must not consume
            // a subsequent attempt, overwrite a completed outcome, or resurrect its confirmation state.
            lock (acknowledgementLock) waiting = false;
        }

        return response ?? new CallResult<object>(new ServerError(
            $"{request.Operation} not confirmed: {remaining.Count} argument(s) lack acknowledgement; outcome is uncertain."));
    }

    private static bool IsAuthenticationError(JToken data)
        => (string?)data["event"] == "error" && data["id"] is null && data["op"] is null && data["arg"] is null
            && int.TryParse(data["code"]?.ToString(), out var code)
            // Only documented authentication-specific codes, never an ambiguous subscription/request error.
            && code is 60004 or 60005 or 60006 or 60007 or 60009 or 60023 or 60024 or 60026 or 60031 or 60032 or 63999;

    private static bool HandleSubscriptionAcknowledgement(OkxSocketRequest request, JToken data,
        List<OkxSocketRequestArgument> remaining, out CallResult<object>? result)
    {
        result = null;
        if (data.Type != JTokenType.Object || data["event"]?.Type != JTokenType.String || remaining.Count == 0)
            return false;

        var responseId = data["id"];
        if (responseId is not null && responseId.Type is not (JTokenType.String or JTokenType.Null))
            return false;
        if (!string.Equals(request.RequestId, (string?)responseId, StringComparison.Ordinal))
            return false;

        var operation = request.Operation == OkxSocketOperation.Subscribe ? "subscribe" : "unsubscribe";
        if (data["op"] is not null && (data["op"]!.Type != JTokenType.String || (string?)data["op"] != operation))
            return false;

        var eventName = (string?)data["event"];
        if (eventName != operation && eventName != "error")
            return false;
        var codeText = data["code"]?.ToString();
        if (eventName == "error" || (!string.IsNullOrEmpty(codeText) && codeText != "0"))
        {
            // Unidentified errors must not complete an unrelated pending request.
            if (string.IsNullOrEmpty(request.RequestId))
                return false;
            var message = data["msg"]?.ToString();
            if (string.IsNullOrWhiteSpace(message)) message = data.ToString();
            var error = int.TryParse(codeText, out var code)
                ? new ServerError(code, message!) : new ServerError(string.IsNullOrEmpty(codeText) ? message! : $"{codeText}, {message}");
            result = new CallResult<object>(error, data.ToString());
            return true;
        }

        if (!TryDeserializeSocketRequestArgument(data["arg"], out var argument) || string.IsNullOrEmpty(argument!.Channel))
            return false;
        if (remaining.RemoveAll(expected => SocketArgumentsMatch(expected, argument!)) == 0 || remaining.Count != 0)
            return false;

        result = new CallResult<object>(true, data.ToString());
        return true;
    }

    private static bool OrderPushArgumentsMatch(OkxSocketRequestArgument requestArgument, OkxSocketRequestArgument responseArgument)
    {
        return responseArgument.Channel == "orders"
            && responseArgument.InstrumentType.HasValue
            && (requestArgument.InstrumentType == OkxInstrumentType.Any
                || requestArgument.InstrumentType == responseArgument.InstrumentType)
            && (requestArgument.InstrumentFamily is null || requestArgument.InstrumentFamily == responseArgument.InstrumentFamily)
            && (requestArgument.InstrumentId is null || requestArgument.InstrumentId == responseArgument.InstrumentId)
            && requestArgument.Currency == responseArgument.Currency
            && requestArgument.AlgoOrderId == responseArgument.AlgoOrderId
            && requestArgument.SpreadId == responseArgument.SpreadId
            && DictionaryMatches(requestArgument.ExtraParameters, responseArgument.ExtraParameters);
    }

    private static bool SocketArgumentsMatch(OkxSocketRequestArgument requestArgument, OkxSocketRequestArgument responseArgument)
    {
        return requestArgument.Channel == responseArgument.Channel
            && requestArgument.Currency == responseArgument.Currency
            && requestArgument.AlgoOrderId == responseArgument.AlgoOrderId
            && requestArgument.InstrumentFamily == responseArgument.InstrumentFamily
            && requestArgument.InstrumentId == responseArgument.InstrumentId
            && requestArgument.SpreadId == responseArgument.SpreadId
            && requestArgument.InstrumentType == responseArgument.InstrumentType
            && DictionaryMatches(requestArgument.ExtraParameters, responseArgument.ExtraParameters);
    }

    private void HandleServiceUpgradeNotice(WebSocketMessageEvent message)
    {
        var result = Deserialize<OkxSocketServiceUpgradeNotice>(message.JsonData);
        if (!result)
        {
            LogEvent(LogLevel.Warning, "Invalid connection notice");
            return;
        }

        LogEvent(LogLevel.Warning, result.Data.Code == "64010" ? "Port retirement notice" : "Service upgrade notice");

        var handlers = result.Data.Code == "64010" ? PortRetirementNotice : ServiceUpgradeNotice;
        if (handlers is null)
            return;

        foreach (Action<OkxSocketServiceUpgradeNotice> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(result.Data);
            }
            catch (Exception)
            {
                LogEvent(LogLevel.Error, "Connection notice handler failed");
            }
        }
    }

    private void HandleChannelConnectionCount(WebSocketMessageEvent message)
    {
        var result = Deserialize<OkxSocketChannelConnectionCount>(message.JsonData);
        if (!result)
        {
            LogEvent(LogLevel.Warning, "Invalid channel connection count");
            return;
        }

        var notice = result.Data;
        if (notice.IsLimitError) LogEvent(LogLevel.Warning, "Channel connection limit exceeded");
        else LogEvent(LogLevel.Debug, "Channel connection count received");

        var handlers = ChannelConnectionCount;
        if (handlers is null) return;
        foreach (Action<OkxSocketChannelConnectionCount> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(notice);
            }
            catch (Exception)
            {
                LogEvent(LogLevel.Error, "Channel connection count handler failed");
            }
        }
    }

    private static bool DictionaryMatches(Dictionary<string, string>? left, Dictionary<string, string>? right)
    {
        if (ReferenceEquals(left, right))
            return true;

        if (left is null || right is null)
            return left is null && right is null;

        if (left.Count != right.Count)
            return false;

        foreach (var pair in left)
        {
            if (!right.TryGetValue(pair.Key, out var value) || value != pair.Value)
                return false;
        }

        return true;
    }

    private static bool TryDeserializeSocketRequestArgument(JToken? token, out OkxSocketRequestArgument? argument)
    {
        argument = null;
        if (token is null || token.Type != JTokenType.Object)
            return false;

        try
        {
            argument = token.ToObject<OkxSocketRequestArgument>(JsonSerializer.Create(SerializerOptions.WithConverters));
            return argument is not null;
        }
        catch
        {
            return false;
        }
    }

    private string DecompressData(byte[] byteData)
    {
        using var decompressedStream = new MemoryStream();
        using var compressedStream = new MemoryStream(byteData);
        using var deflateStream = new DeflateStream(compressedStream, CompressionMode.Decompress);
        deflateStream.CopyTo(decompressedStream);
        decompressedStream.Position = 0;

        using var streamReader = new StreamReader(decompressedStream);
        return streamReader.ReadToEnd();
    }
    #endregion

    /// <summary>
    /// Sets the API Credentials
    /// </summary>
    /// <param name="apiKey">The api key</param>
    /// <param name="apiSecret">The api secret</param>
    /// <param name="passPhrase">The passphrase you specified when creating the API key</param>
    public void SetApiCredentials(string apiKey, string apiSecret, string passPhrase)
    {
        var credentials = new OkxApiCredentials(apiKey, apiSecret, passPhrase);
        ClientOptions.ApiCredentials = credentials;
        SetApiCredentials(credentials);
    }

    #region Ping
    /// <summary>
    /// Send Ping Request
    /// </summary>
    /// <returns></returns>
    public async Task<CallResult<OkxSocketPingPong>> PingAsync()
    {
        var pit = DateTime.UtcNow;
        var sw = Stopwatch.StartNew();
        var response = await QueryAsync<string>("ping", false).ConfigureAwait(true);
        var pot = DateTime.UtcNow;
        sw.Stop();

        var result = new OkxSocketPingPong { PingTime = pit, PongTime = pot, Latency = sw.Elapsed, PongMessage = response.Data };
        return response.Error is not null ? new CallResult<OkxSocketPingPong>(response.Error) : new CallResult<OkxSocketPingPong>(result);
    }
    #endregion
}
