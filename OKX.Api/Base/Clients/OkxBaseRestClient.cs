namespace OKX.Api.Base;

/// <summary>
/// OKX Rest Api Base Client
/// </summary>
public abstract class OkxBaseRestClient : RestApiClient
{
    internal OkxRestApiClient _ { get; }
    internal OkxRestApiOptions Options { get { return _.Options; } }
    internal TimeSyncState TimeSyncState { get; } = new("OKX RestApi");

    // ApiSharp formats headers, bodies and raw errors before calling ILogger. Never forward that state.
    internal OkxBaseRestClient(OkxRestApiClient root) : base(Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, root.Options)
    {
        _ = root;
        ManualParseError = true;

        RequestBodyFormat = RestRequestBodyFormat.Json;
        ArraySerialization = ArraySerialization.MultipleValues;

        Thread.CurrentThread.CurrentCulture = OkxConstants.OkxCultureInfo;
        Thread.CurrentThread.CurrentUICulture = OkxConstants.OkxCultureInfo;
    }

    // ApiSharp resolves a body factory once after throttling, then serializes its result
    // repeatedly. Copy mutable rows during enumeration, before the producer can reuse them.
    internal static Func<object> BodyArray<T>(IEnumerable<T> source, Func<T, T>? copy = null,
        string? requiredField = null, int? maximum = null) where T : class
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        return () =>
        {
            var items = new List<T>();
            foreach (var item in source)
            {
                if (items.Count == maximum)
                    throw new ArgumentException($"At most {maximum} items are allowed.", requiredField);
                if (item is null || item is string text && string.IsNullOrWhiteSpace(text))
                    throw new ArgumentException("A request array cannot contain null or blank items.", requiredField);
                items.Add(copy is null ? item : copy(item));
            }
            if (requiredField != null && items.Count == 0)
                throw new ArgumentException("A non-empty request array is required.", requiredField);
            return items;
        };
    }

    #region Override Methods
    /// <inheritdoc />
    protected override async Task<RestCallResult<T>> SendRequestAsync<T>(
        Uri uri, HttpMethod method, CancellationToken cancellationToken, bool signed = false,
        Dictionary<string, object>? queryParameters = null, Dictionary<string, object>? bodyParameters = null,
        Dictionary<string, string>? headerParameters = null, ArraySerialization? serialization = null,
        JsonSerializer? deserializer = null, bool ignoreRatelimit = false, int requestWeight = 1)
    {
        var result = await base.SendRequestAsync<T>(uri, method, cancellationToken, signed, queryParameters,
            bodyParameters, headerParameters, serialization, deserializer, ignoreRatelimit, requestWeight).ConfigureAwait(false);

        // ApiSharp 4.5.1 retains non-2xx bodies regardless of RawResponse. It also puts
        // non-JSON HTTP errors and parser input directly into the returned error object.
        var raw = Options.RawResponse ? result.Raw : "";
        var error = result.Error;
        if (error is DeserializeError)
            error = new DeserializeError("Could not read the OKX response. The outcome is unconfirmed.", null) { Code = error.Code };
        else if (error is ServerError && result.Response?.StatusCode is { } status &&
            (int)status is (< 200 or >= 300) && error.Message == result.Raw)
            error = new ServerError(error.Code ?? (int)status, $"Invalid OKX error response (HTTP {(int)status}).");

        if (error != result.Error || raw != result.Raw)
            result = new(result.Request, result.Response, result.Data, raw, error);

        // Travel Rule deposits stay silent. Public endpoints can also be signed, so use the same
        // allowlist everywhere else. A transport response does not confirm an order or a transfer.
        if (uri.AbsolutePath.IndexOf("/api/v5/asset/travel-rule/", StringComparison.Ordinal) >= 0)
            return result;

        try
        {
            var level = result.Success ? LogLevel.Debug : LogLevel.Warning;
            if (_.Logger.IsEnabled(level))
                _.Logger.Log(level, "REST {Client} {Method}: HTTP {StatusCode}, elapsed {ElapsedMs} ms, error code {ErrorCode}",
                    GetType().Name, method.Method, (int?)result.Response?.StatusCode,
                    result.Response?.ResponseTime?.TotalMilliseconds, result.Error?.Code);
        }
        catch (Exception)
        {
            // A failing log provider must not hide the outcome of an already submitted request.
        }
        return result;
    }

    /// <inheritdoc />
    protected override AuthenticationProvider CreateAuthenticationProvider(ApiCredentials credentials) => new OkxAuthenticationProvider((OkxApiCredentials)credentials);
    /// <inheritdoc />
    protected override Error ParseErrorResponse(JToken message)
    {
        if (message is not JObject envelope || !OkxResponseCode.TryRead(envelope["code"], out var code) || code == 0)
            return new ServerError("Invalid OKX error response.");

        return CreateServerError(code, envelope["msg"]?.Type == JTokenType.String ? (string?)envelope["msg"] : null, null);
    }

    // ApiSharp's error hook receives no URI. These commands interpret the envelope
    // and individual outcomes together, including readable rows on failure.
    private readonly AsyncLocal<bool> _readingAcknowledgement = new();

    internal async Task<RestCallResult<JToken>> SendAcknowledgementRequestAsync(Uri uri, ParameterCollection? parameters,
        CancellationToken ct, long? expiryTimestamp = null)
    {
        try
        {
            _readingAcknowledgement.Value = true;
            return await SendRawRequestAsync<JToken>(uri, HttpMethod.Post, ct, signed: true,
                bodyParameters: parameters, headerParameters: expiryTimestamp.HasValue
                    ? new() { ["expTime"] = expiryTimestamp.Value.ToOkxString() } : null).ConfigureAwait(false);
        }
        finally
        {
            _readingAcknowledgement.Value = false;
        }
    }

    internal async Task<RestCallResult<T>> SendOrderCommandAsync<T>(string endpoint, ParameterCollection parameters,
        OkxTradeOrderTarget target, CancellationToken ct) where T : OkxRestApiErrorBase
    {
        var result = await SendAcknowledgementRequestAsync(GetUri(endpoint), parameters, ct).ConfigureAwait(false);
        if (!result.Success) return new(result.Request, result.Response, result.Raw ?? "", result.Error);
        var (item, error) = OkxOrderAcknowledgement.Read<T>(result.Data, target);
        return new(result.Request, result.Response, item!, result.Raw ?? "", error);
    }

    internal async Task<RestCallResult<List<T>>> SendBotStopsAsync<T>(string endpoint, ParameterCollection parameters,
        HashSet<long> pending, CancellationToken ct) where T : OkxRestApiErrorBase
    {
        var expected = pending.Count;
        var result = await SendAcknowledgementRequestAsync(GetUri(endpoint), parameters, ct).ConfigureAwait(false);
        var raw = result.Raw ?? "";
        if (!result.Success) return new(result.Request, result.Response, raw, result.Error);
        var envelope = result.Data as JObject;
        var hasCode = OkxResponseCode.TryRead(envelope?["code"], out var code);
        var error = hasCode && code != 0 ? CreateServerError(code, (envelope?["msg"] as JValue)?.Value as string, null) : null;
        if (hasCode && code is not (0 or 1 or 2)) return new(result.Request, result.Response, raw, error!);

        var items = new List<T>();
        var rows = envelope?["data"] as JArray;
        var complete = hasCode && rows?.Count == expected;
        var unidentifiedRejections = 0;
        var accepted = 0;
        ServerError? rejection = null;
        if (rows != null)
        {
            foreach (var row in rows)
            {
                if (row is not JObject obj ||
                    OkxOrderAcknowledgement.ReadItem<T>(obj, "algoId", false, out var status) is not { } item)
                {
                    complete = false;
                    continue;
                }
                items.Add(item);
                if (!long.TryParse((string?)obj["algoId"], NumberStyles.None, CultureInfo.InvariantCulture, out var id))
                    unidentifiedRejections++;
                else if (!pending.Remove(id)) complete = false;
                if (status == 0) accepted++;
                else rejection ??= CreateServerError(status, item.ErrorMessage, item.SubCode);
            }
        }
        // Aggregate 1 means complete failure; 2 requires both successes and failures.
        var conflict = code == 1 && accepted != 0 || code == 2 && (accepted == 0 || rejection is null);
        if (!complete || conflict || pending.Count != unidentifiedRejections)
        {
            const string warning = "Unconfirmed bot stops. Reconcile strategies before retrying.";
            error = error is null ? new ServerError(warning) : new ServerError(code, $"{error.Message} {warning}");
        }
        else if (code == 0 || code == 1 && expected == 1)
            error = rejection ?? error;
        return new(result.Request, result.Response, items, raw, error);
    }

    /// <inheritdoc />
    protected override Task<ServerError?> TryParseErrorAsync(JToken message)
        => Task.FromResult(_readingAcknowledgement.Value ? null : ParseEnvelopeError(message));

    private static ServerError? ParseEnvelopeError(JToken message)
    {
        if (message is not JObject envelope || !OkxResponseCode.TryRead(envelope["code"], out var code))
            return new ServerError("Missing or invalid OKX response code. The outcome is unconfirmed.");

        // Item rejections do not replace a batch's aggregate result. The Trade client also
        // defers incomplete acknowledgements so it can recover readable siblings.
        if (code is 0 or 1 or 2 && envelope["data"] is JArray { Count: > 0 } rows &&
            rows.All(row => row is JObject obj && OkxResponseCode.TryRead(obj["sCode"], out var _)))
            return null;

        if (code != 0)
            return CreateServerError(code, envelope["msg"]?.Type == JTokenType.String ? (string?)envelope["msg"] : null, null);

        var item = envelope["data"] is JArray data ? data.First as JObject : envelope["data"] as JObject;
        if (item?["sMsg"]?.Type == JTokenType.String && OkxResponseCode.TryRead(item["sCode"], out var itemCode)
            && itemCode != 0 && !string.IsNullOrWhiteSpace((string?)item["sMsg"]))
            return CreateServerError(itemCode, (string?)item["sMsg"],
                item["subCode"]?.Type == JTokenType.String ? (string?)item["subCode"] : null);

        return null;
    }
    /// <inheritdoc />
    protected override Task<RestCallResult<DateTime>> GetServerTimestampAsync() => _.Public.GetServerTimeAsync();
    /// <inheritdoc />
    protected override TimeSyncInfo GetTimeSyncInfo() => new(_logger, Options.AutoTimestamp, Options.AutoTimestampInterval, TimeSyncState);
    /// <inheritdoc />
    protected override TimeSpan GetTimeOffset() => TimeSyncState.TimeOffset;
    #endregion

    #region Internal Methods
    internal Uri GetUri(string endpoint, string param = "")
    {
        var x = endpoint.IndexOf('<');
        var y = endpoint.IndexOf('>');
        if (x > -1 && y > -1) endpoint = endpoint.Replace(endpoint.Substring(x, y - x + 1), param);

        return new Uri($"{Options.BaseAddress.TrimEnd('/')}/{endpoint}");
    }
    internal void SetApiCredentials(OkxApiCredentials credentials) => base.SetApiCredentials(credentials);
    internal void SetApiCredentials(string apiKey, string apiSecret, string passPhrase) => SetApiCredentials(new OkxApiCredentials(apiKey, apiSecret, passPhrase));

    // Use only for endpoints with one Boolean outcome. Other operations can legitimately
    // return an empty data array, and false can be a valid query answer or setting.
    internal async Task<RestCallResult<T>> ProcessBooleanRequestAsync<T>(Uri uri, HttpMethod method,
        CancellationToken ct, ParameterCollection? queryParameters = null, ParameterCollection? bodyParameters = null,
        bool? requested = null) where T : class
    {
        var response = await ProcessListRequestAsync<T>(uri, method, ct, signed: true,
            queryParameters: queryParameters, bodyParameters: bodyParameters).ConfigureAwait(false);
        if (!response.Success) return new(response.Request, response.Response, response.Raw ?? "", response.Error);
        if (response.Data is not { Count: 1 } || response.Data[0] is not T item)
            return new(response.Request, response.Response, response.Raw ?? "", new ServerError("Expected one OKX Boolean result."));

        var confirmed = item switch
        {
            OkxBooleanResponse command => command.Result,
            OkxAccountAutoLoanContainer loan => loan.Payload == requested,
            OkxAccountAutoRepayContainer repay => repay.Payload == requested,
            _ => true
        };
        if (!confirmed)
            return new(response.Request, response.Response, item, response.Raw ?? "", new ServerError("OKX did not confirm the requested action."));
        return response.As(item);
    }

    internal Task<RestCallResult<T>> SendRawRequestAsync<T>(Uri uri, HttpMethod method, CancellationToken cancellationToken, bool signed = false, Dictionary<string, object>? queryParameters = null, Dictionary<string, object>? bodyParameters = null, Dictionary<string, string>? headerParameters = null, ArraySerialization? arraySerialization = null, JsonSerializer? deserializer = null, bool ignoreRatelimit = false, int requestWeight = 1) where T : class
    {
        // Pre-Actions
        var culture = Thread.CurrentThread.CurrentCulture;
        var cultureUI = Thread.CurrentThread.CurrentUICulture;
        Thread.CurrentThread.CurrentCulture = OkxConstants.OkxCultureInfo;
        Thread.CurrentThread.CurrentUICulture = OkxConstants.OkxCultureInfo;

        try
        {
            // Main Action
            return SendRequestAsync<T>(uri, method, cancellationToken, signed, queryParameters, bodyParameters, headerParameters, arraySerialization, deserializer, ignoreRatelimit, requestWeight);
        }
        finally
        {
            // Post-Actions
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = cultureUI;
        }
    }
    internal async Task<RestCallResult<List<T>>> ProcessListRequestAsync<T>(Uri uri, HttpMethod method, CancellationToken cancellationToken, bool signed = false, Dictionary<string, object>? queryParameters = null, Dictionary<string, object>? bodyParameters = null, Dictionary<string, string>? headerParameters = null, ArraySerialization? arraySerialization = null, JsonSerializer? deserializer = null, bool ignoreRatelimit = false, int requestWeight = 1) where T : class
    {
        // Pre-Actions
        var culture = Thread.CurrentThread.CurrentCulture;
        var cultureUI = Thread.CurrentThread.CurrentUICulture;
        Thread.CurrentThread.CurrentCulture = OkxConstants.OkxCultureInfo;
        Thread.CurrentThread.CurrentUICulture = OkxConstants.OkxCultureInfo;

        try
        {
            // Main Action
            var result = await SendRequestAsync<OkxRestApiResponse<List<T>>>(uri, method, cancellationToken, signed, queryParameters, bodyParameters, headerParameters, arraySerialization, deserializer, ignoreRatelimit, requestWeight).ConfigureAwait(false);

            // Post-Actions
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = cultureUI;

            // Return Error
            if (!result.Success) return new RestCallResult<List<T>>(result.Request, result.Response, result.Raw ?? "", result.Error);
            if (result.Data is null) return new RestCallResult<List<T>>(result.Request, result.Response, result.Raw ?? "", result.Error);
            if (result.Data.ErrorCode != 0)
            {
                var error = CreateServerError(result.Data.ErrorCode, result.Data.ErrorMessage, null);
                // Aggregate order codes do not replace the individual accepted/rejected outcomes.
                if (result.Data.ErrorCode is 1 or 2 && typeof(OkxRestApiErrorBase).IsAssignableFrom(typeof(T))
                    && result.Data.Data is { Count: > 0 })
                    return new RestCallResult<List<T>>(result.Request, result.Response, result.Data.Data, result.Raw ?? "", error);
                return new RestCallResult<List<T>>(result.Request, result.Response, result.Raw ?? "", error);
            }

            // Return Success
            return new RestCallResult<List<T>>(result.Request, result.Response, result.Data.Data!, result.Raw ?? "", result.Error);
        }
        finally
        {
            // Post-Actions
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = cultureUI;
        }
    }

    internal async Task<RestCallResult<OkxPaginatedResult<T>>> ProcessPaginatedListRequestAsync<T>(Uri uri, HttpMethod method, CancellationToken cancellationToken, bool signed = false, Dictionary<string, object>? queryParameters = null, Dictionary<string, object>? bodyParameters = null, Dictionary<string, string>? headerParameters = null, ArraySerialization? arraySerialization = null, JsonSerializer? deserializer = null, bool ignoreRatelimit = false, int requestWeight = 1) where T : class
    {
        var culture = Thread.CurrentThread.CurrentCulture;
        var cultureUI = Thread.CurrentThread.CurrentUICulture;
        Thread.CurrentThread.CurrentCulture = OkxConstants.OkxCultureInfo;
        Thread.CurrentThread.CurrentUICulture = OkxConstants.OkxCultureInfo;

        try
        {
            var result = await SendRequestAsync<OkxRestApiResponse<List<T>>>(uri, method, cancellationToken, signed, queryParameters, bodyParameters, headerParameters, arraySerialization, deserializer, ignoreRatelimit, requestWeight).ConfigureAwait(false);

            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = cultureUI;

            if (!result.Success) return new RestCallResult<OkxPaginatedResult<T>>(result.Request, result.Response, result.Raw ?? "", result.Error);
            if (result.Data is null) return new RestCallResult<OkxPaginatedResult<T>>(result.Request, result.Response, result.Raw ?? "", result.Error);
            if (result.Data.ErrorCode != 0)
                return new RestCallResult<OkxPaginatedResult<T>>(result.Request, result.Response, result.Raw ?? "", CreateServerError(result.Data.ErrorCode, result.Data.ErrorMessage, null));

            var page = new OkxPaginatedResult<T>
            {
                TotalPages = result.Data.TotalPage ?? 0,
                Items = result.Data.Data ?? [],
            };
            return new RestCallResult<OkxPaginatedResult<T>>(result.Request, result.Response, page, result.Raw ?? "", result.Error);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = cultureUI;
        }
    }

    internal async Task<RestCallResult<T>> ProcessOneRequestAsync<T>(Uri uri, HttpMethod method, CancellationToken cancellationToken, bool signed = false, Dictionary<string, object>? queryParameters = null, Dictionary<string, object>? bodyParameters = null, Dictionary<string, string>? headerParameters = null, ArraySerialization? arraySerialization = null, JsonSerializer? deserializer = null, bool ignoreRatelimit = false, int requestWeight = 1) where T : class
    {
        // Pre-Actions
        var culture = Thread.CurrentThread.CurrentCulture;
        var cultureUI = Thread.CurrentThread.CurrentUICulture;
        Thread.CurrentThread.CurrentCulture = OkxConstants.OkxCultureInfo;
        Thread.CurrentThread.CurrentUICulture = OkxConstants.OkxCultureInfo;

        try
        {
            // Main Action
            var result = await SendRequestAsync<OkxRestApiResponse<List<T>>>(uri, method, cancellationToken, signed, queryParameters, bodyParameters, headerParameters, arraySerialization, deserializer, ignoreRatelimit, requestWeight).ConfigureAwait(false);

            // Post-Actions
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = cultureUI;

            // Return Error
            if (!result.Success) return new RestCallResult<T>(result.Request, result.Response, result.Raw ?? "", result.Error);
            if (result.Data is null) return new RestCallResult<T>(result.Request, result.Response, result.Raw ?? "", result.Error);
            var item = result.Data.Data?.FirstOrDefault();
            if (result.Data.ErrorCode is 0 or 1 && item is OkxRestApiErrorBase data
                && int.TryParse(data.ErrorCode, out var itemCode) && itemCode != 0)
                return new RestCallResult<T>(result.Request, result.Response, item, result.Raw ?? "", CreateServerError(itemCode, data.ErrorMessage, data.SubCode));
            if (result.Data.ErrorCode != 0)
                return new RestCallResult<T>(result.Request, result.Response, result.Raw ?? "", CreateServerError(result.Data.ErrorCode, result.Data.ErrorMessage, null));

            // Return Success
            return new RestCallResult<T>(result.Request, result.Response, item!, result.Raw ?? "", result.Error);
        }
        finally
        {
            // Post-Actions
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = cultureUI;
        }

    }
    internal async Task<RestCallResult<T>> ProcessArrayModelRequestAsync<T>(Uri uri, HttpMethod method, CancellationToken cancellationToken, bool signed = false, Dictionary<string, object>? queryParameters = null, Dictionary<string, object>? bodyParameters = null, Dictionary<string, string>? headerParameters = null, ArraySerialization? arraySerialization = null, JsonSerializer? deserializer = null, bool ignoreRatelimit = false, int requestWeight = 1) where T : class
    {
        // Pre-Actions
        var culture = Thread.CurrentThread.CurrentCulture;
        var cultureUI = Thread.CurrentThread.CurrentUICulture;
        Thread.CurrentThread.CurrentCulture = OkxConstants.OkxCultureInfo;
        Thread.CurrentThread.CurrentUICulture = OkxConstants.OkxCultureInfo;

        try
        {
            // Main Action
            var result = await SendRequestAsync<OkxRestApiResponse<T>>(uri, method, cancellationToken, signed, queryParameters, bodyParameters, headerParameters, arraySerialization, deserializer, ignoreRatelimit, requestWeight).ConfigureAwait(false);

            // Post-Actions
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = cultureUI;

            // Return Error
            if (!result.Success) return new RestCallResult<T>(result.Request, result.Response, result.Raw ?? "", result.Error);
            if (result.Data is null) return new RestCallResult<T>(result.Request, result.Response, result.Raw ?? "", result.Error);
            if (result.Data.ErrorCode != 0)
                return new RestCallResult<T>(result.Request, result.Response, result.Raw ?? "", CreateServerError(result.Data.ErrorCode, result.Data.ErrorMessage, null));

            // Return Success
            return new RestCallResult<T>(result.Request, result.Response, result.Data.Data!, result.Raw ?? "", result.Error);
        }
        finally
        {
            // Post-Actions
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = cultureUI;
        }
    }
    internal async Task<RestCallResult<T>> ProcessModelRequestAsync<T>(Uri uri, HttpMethod method, CancellationToken cancellationToken, bool signed = false, Dictionary<string, object>? queryParameters = null, Dictionary<string, object>? bodyParameters = null, Dictionary<string, string>? headerParameters = null, ArraySerialization? arraySerialization = null, JsonSerializer? deserializer = null, bool ignoreRatelimit = false, int requestWeight = 1) where T : class
    {
        // Pre-Actions
        var culture = Thread.CurrentThread.CurrentCulture;
        var cultureUI = Thread.CurrentThread.CurrentUICulture;
        Thread.CurrentThread.CurrentCulture = OkxConstants.OkxCultureInfo;
        Thread.CurrentThread.CurrentUICulture = OkxConstants.OkxCultureInfo;

        try
        {
            // Main Action
            var result = await SendRequestAsync<OkxRestApiResponse<T>>(uri, method, cancellationToken, signed, queryParameters, bodyParameters, headerParameters, arraySerialization, deserializer, ignoreRatelimit, requestWeight).ConfigureAwait(false);

            // Post-Actions
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = cultureUI;

            // Return Error
            if (!result.Success) return new RestCallResult<T>(result.Request, result.Response, result.Raw ?? "", result.Error);
            if (result.Data is null) return new RestCallResult<T>(result.Request, result.Response, result.Raw ?? "", result.Error);
            if (result.Data.ErrorCode != 0)
                return new RestCallResult<T>(result.Request, result.Response, result.Raw ?? "", CreateServerError(result.Data.ErrorCode, result.Data.ErrorMessage, null));

            // Return Success
            return new RestCallResult<T>(result.Request, result.Response, result.Data.Data!, result.Raw ?? "", result.Error);
        }
        finally
        {
            // Post-Actions
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = cultureUI;
        }

    }

    internal static ServerError CreateServerError(int code, string? errorMessage, string? subCode)
    {
        var message = string.IsNullOrWhiteSpace(errorMessage) ? $"OKX error {code}" : errorMessage!;
        if (!string.IsNullOrWhiteSpace(subCode))
            message = $"{message} (subCode: {subCode})";

        return new ServerError(code, message, string.IsNullOrWhiteSpace(subCode) ? null : subCode);
    }
    #endregion

}
