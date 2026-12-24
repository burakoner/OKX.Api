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
        if (!message.HasValues)
            return new ServerError(message.ToString());

        if (message["msg"] is null || message["code"] is null)
            return new ServerError(message.ToString());

        return new ServerError((int)message["code"]!, (string)message["msg"]!);
    }
    /// <inheritdoc />
    protected override async Task<ServerError?> TryParseErrorAsync(JToken message)
    {
        await Task.CompletedTask;
        var str = message.ToString();
        if (!message.HasValues) return null;

        // Order acknowledgements carry per-item outcomes. Parsing only the first sCode here
        // discards accepted orders in a mixed batch, including one-order batches.
        if (int.TryParse(message["code"]?.ToString(), out var envelopeCode))
        {
            if (envelopeCode is 0 or 1 or 2 && message["data"] is JArray acknowledgements
                && acknowledgements.Count > 0
                && acknowledgements.All(item => item is JObject && int.TryParse(item["sCode"]?.ToString(), out var _)))
                return null;

            if (envelopeCode != 0)
                return CreateServerError(envelopeCode, (string?)message["msg"], null, str);
        }

        if (message["data"] is null)
        {
            if (message["code"] is not null && message["msg"] is not null)
            {
                if (message["code"]!.Type == JTokenType.String && message["msg"]!.Type == JTokenType.String)
                {
                    if (int.TryParse((string)message["code"]!, out int code) && code != 0 && !string.IsNullOrWhiteSpace((string)message["msg"]!))
                        return new ServerError(code, (string)message["msg"]!);
                }
                else if (message["code"]!.Type == JTokenType.Integer && ((int)message["code"]!) != 0 && message["msg"]!.Type == JTokenType.String)
                {
                    if (!string.IsNullOrWhiteSpace((string)message["msg"]!))
                        return new ServerError((int)message["code"]!, (string)message["msg"]!);
                }
            }
        }

        else if (message["data"] is not null)
        {
            JToken? data = null;
            if (message["data"]!.Type == JTokenType.Array) data = message["data"]!.FirstOrDefault();
            if (message["data"]!.Type == JTokenType.Object) data = message["data"]!;

            if (data is not null && data.Type == JTokenType.Object && data["sCode"] != null && data["sMsg"] != null)
            {
                if (data["sCode"]!.Type == JTokenType.String && data["sMsg"]!.Type == JTokenType.String)
                {
                    if (int.TryParse((string)data["sCode"]!, out int code) && code != 0 && !string.IsNullOrWhiteSpace((string)data["sMsg"]!))
                        return CreateServerError(code, (string)data["sMsg"]!, (string?)data["subCode"]);
                }
                else if (data["sCode"]!.Type == JTokenType.Integer && ((int)data["sCode"]!) != 0 && data["sMsg"]!.Type == JTokenType.String)
                {
                    if (!string.IsNullOrWhiteSpace((string)data["sMsg"]!))
                        return CreateServerError((int)data["sCode"]!, (string)data["sMsg"]!, (string?)data["subCode"]);
                }
            }
        }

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
                var error = CreateServerError(result.Data.ErrorCode, result.Data.ErrorMessage, null, result.Raw);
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
                return new RestCallResult<OkxPaginatedResult<T>>(result.Request, result.Response, result.Raw ?? "", CreateServerError(result.Data.ErrorCode, result.Data.ErrorMessage, null, result.Raw));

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
                return new RestCallResult<T>(result.Request, result.Response, item, result.Raw ?? "", CreateServerError(itemCode, data.ErrorMessage, data.SubCode, result.Raw));
            if (result.Data.ErrorCode != 0)
                return new RestCallResult<T>(result.Request, result.Response, result.Raw ?? "", CreateServerError(result.Data.ErrorCode, result.Data.ErrorMessage, null, result.Raw));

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
                return new RestCallResult<T>(result.Request, result.Response, result.Raw ?? "", CreateServerError(result.Data.ErrorCode, result.Data.ErrorMessage, null, result.Raw));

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
                return new RestCallResult<T>(result.Request, result.Response, result.Raw ?? "", CreateServerError(result.Data.ErrorCode, result.Data.ErrorMessage, null, result.Raw));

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

    private static ServerError CreateServerError(int code, string? errorMessage, string? subCode, string? rawResponse = null)
    {
        var message = string.IsNullOrWhiteSpace(errorMessage)
            ? (string.IsNullOrWhiteSpace(rawResponse) ? $"OKX error {code}" : rawResponse!) : errorMessage!;
        if (!string.IsNullOrWhiteSpace(subCode))
            message = $"{message} (subCode: {subCode})";

        return new ServerError(code, message, string.IsNullOrWhiteSpace(subCode) ? null : subCode);
    }
    #endregion

}
