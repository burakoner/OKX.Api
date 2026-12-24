namespace OKX.Api.Account;

public partial class OkxAccountRestClient
{
    /// <summary>Active GLP-A/B programs. Sub-account keys query the master account.</summary>
    public Task<RestCallResult<OkxAccountGlpOverview>> GetGlpV2OverviewAsync(CancellationToken ct = default)
        => ProcessOneRequestAsync<OkxAccountGlpOverview>(GetUri("api/v5/users/glp/v2/overview"), HttpMethod.Get, ct, signed: true);

    /// <summary>Daily and cumulative assessment for business ID 14–19 in the current week.</summary>
    public Task<RestCallResult<OkxAccountGlpAssessmentDetails>> GetGlpV2AssessmentDetailsAsync(int businessId, CancellationToken ct = default)
        => ProcessOneRequestAsync<OkxAccountGlpAssessmentDetails>(GetUri("api/v5/users/glp/v2/details"), HttpMethod.Get, ct,
            signed: true, queryParameters: GlpBusinessQuery(businessId));

    /// <summary>Weekly assessments for business ID 14–19. Sub-account keys query the master account.</summary>
    public Task<RestCallResult<OkxAccountGlpPerformanceHistory>> GetGlpV2PerformanceHistoryAsync(int businessId, CancellationToken ct = default)
        => ProcessOneRequestAsync<OkxAccountGlpPerformanceHistory>(GetUri("api/v5/users/glp/v2/history/performance"), HttpMethod.Get, ct,
            signed: true, queryParameters: GlpBusinessQuery(businessId));

    private static ParameterCollection GlpBusinessQuery(int businessId)
    {
        businessId.ValidateIntBetween(nameof(businessId), 14, 19);
        return new() { ["bizId"] = businessId.ToOkxString() };
    }

    /// <summary>GLP-C eligible instruments for SPOT or PERP. Filter 1 selects all, 2 registered, 3 open.</summary>
    public async Task<RestCallResult<OkxGlpCInstrumentPage>> GetGlpCEligibleInstrumentsAsync(
        string instrumentType, int page, int pageSize, int filterType, string? instrumentId = null, CancellationToken ct = default)
    {
        ValidateGlpCType(instrumentType);
        page.ValidateIntBetween(nameof(page), 1, int.MaxValue);
        pageSize.ValidateIntBetween(nameof(pageSize), 1, 100);
        filterType.ValidateIntBetween(nameof(filterType), 1, 3);
        var query = new ParameterCollection
        {
            ["instType"] = instrumentType, ["page"] = page, ["pageSize"] = pageSize, ["filterType"] = filterType
        };
        query.AddOptional("instId", instrumentId);
        var result = await ProcessModelRequestAsync<OkxGlpCInstrumentPage>(GetUri("api/v5/users/glp-c/instruments"), HttpMethod.Get, ct,
            signed: true, queryParameters: query).ConfigureAwait(false);
        if (result.Success && result.Data == null)
            return new(result.Request, result.Response, result.Raw ?? "", new ServerError("Missing OKX GLP-C eligibility page."));
        return result;
    }

    /// <summary>
    /// Enroll for the entire participant starting this minute. Requires Trade permission.
    /// Withdrawal is unsupported. Supply each (type, ID) once. Success means every pair was
    /// accounted for, not that all enrolled. Inspect both lists even on failure; reconcile before retrying.
    /// </summary>
    public async Task<RestCallResult<OkxGlpCEnrollment>> EnrollGlpCInstrumentsAsync(
        IEnumerable<OkxGlpCInstrument> instruments, CancellationToken ct = default)
    {
        if (instruments is null) throw new ArgumentNullException(nameof(instruments));
        var pending = new HashSet<(string Type, string Id)>();
        var items = instruments.Select(item =>
        {
            var id = item?.InstrumentId;
            if (item is null || string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("Each GLP-C instrument requires an ID.", nameof(instruments));
            var type = item.InstrumentType;
            ValidateGlpCType(type);
            if (!pending.Add((type, id!)))
                throw new ArgumentException("Supply each GLP-C instrument type and ID only once.", nameof(instruments));
            return new { instType = type, instId = id };
        }).ToArray();
        if (items.Length == 0) throw new ArgumentException("Supply at least one instrument.", nameof(instruments));

        var result = await SendRawRequestAsync<JToken>(GetUri("api/v5/users/glp-c/enroll-instruments"), HttpMethod.Post, ct,
            signed: true, bodyParameters: new() { ["instsToEnroll"] = items }).ConfigureAwait(false);
        // ApiSharp also supplies raw bodies for non-2xx responses when RawResponse is off.
        var raw = Options.RawResponse ? result.Raw ?? "" : "";
        if (!result.Success)
            return new(result.Request, result.Response, (result.Error as GlpCEnrollmentError)?.Outcomes, raw, result.Error);

        var data = (result.Data as JObject)?["data"] as JObject;
        var outcome = ReadEnrollment(data, pending, out var complete);
        var error = complete && pending.Count == 0 ? null :
            new ServerError("Inconsistent OKX GLP-C enrollment results. Reconcile enrollment before retrying.");
        return new(result.Request, result.Response, outcome, raw, error);
    }

    private static OkxGlpCEnrollment? ReadEnrollment(JObject? data, HashSet<(string Type, string Id)>? pending, out bool complete)
    {
        var outcome = new OkxGlpCEnrollment();
        complete = ReadList(data?["enrolledInsts"], outcome.EnrolledInstruments);
        complete &= ReadList(data?["failedInsts"], outcome.FailedInstruments);
        return outcome.EnrolledInstruments.Count == 0 && outcome.FailedInstruments.Count == 0 ? null : outcome;

        bool ReadList(JToken? list, List<OkxGlpCInstrument> destination)
        {
            if (list is not JArray rows) return false;
            var valid = true;
            foreach (var row in rows)
            {
                if (row is not JObject obj ||
                    obj["instType"] is not JValue { Value: string type } || type is not ("SPOT" or "PERP") ||
                    obj["instId"] is not JValue { Value: string id } || string.IsNullOrWhiteSpace(id))
                {
                    valid = false;
                    continue;
                }
                destination.Add(new() { InstrumentType = type, InstrumentId = id });
                if (pending != null && !pending.Remove((type, id))) valid = false;
            }
            return valid;
        }
    }

    // ApiSharp skips deserialization on errors, even when OKX reports individual outcomes.
    // Keep the error path intact, without enabling raw responses or sharing state across calls.
    private sealed class GlpCEnrollmentError(ServerError error, OkxGlpCEnrollment? outcomes)
        : ServerError(error.Code, error.Message, error.Data)
    {
        internal OkxGlpCEnrollment? Outcomes { get; } = outcomes;
    }

    /// <inheritdoc />
    protected override async Task<ServerError?> TryParseErrorAsync(JToken message)
    {
        var error = await base.TryParseErrorAsync(message).ConfigureAwait(false);
        return error is null ? null : KeepEnrollmentOutcomes(message, error);
    }

    /// <inheritdoc />
    protected override Error ParseErrorResponse(JToken message)
    {
        var error = base.ParseErrorResponse(message);
        return error is ServerError server ? KeepEnrollmentOutcomes(message, server) : error;
    }

    private static ServerError KeepEnrollmentOutcomes(JToken message, ServerError error)
    {
        if (message is not JObject envelope || envelope["data"] is not JObject data ||
            (data["enrolledInsts"] is not JArray && data["failedInsts"] is not JArray))
            return error;
        if (error.Code is int code && code != 0 && OkxResponseCode.TryRead(envelope["code"], out var reported)
            && code == reported && (envelope["msg"] is not JValue { Value: string msg } || string.IsNullOrWhiteSpace(msg)))
            error.Message = $"OKX error {code}";
        return new GlpCEnrollmentError(error, ReadEnrollment(data, null, out bool _));
    }

    /// <summary>GLP-C registration counts for SPOT or PERP.</summary>
    public Task<RestCallResult<OkxGlpCEnrollmentStatistics>> GetGlpCEnrollmentStatisticsAsync(
        string instrumentType, CancellationToken ct = default)
    {
        ValidateGlpCType(instrumentType);
        return ProcessModelRequestAsync<OkxGlpCEnrollmentStatistics>(GetUri("api/v5/users/glp-c/enroll/stats"), HttpMethod.Get, ct,
            signed: true, queryParameters: new() { ["instType"] = instrumentType });
    }

    /// <summary>GLP-C minute assessments in an inclusive Unix millisecond range within 72 hours. Code takes precedence over ID.</summary>
    public Task<RestCallResult<List<OkxGlpCMinuteAssessment>>> GetGlpCMinuteAssessmentAsync(
        long begin, long end, string? instrumentId = null, string? instrumentIdCode = null, string? instrumentType = null, CancellationToken ct = default)
        => ProcessListRequestAsync<OkxGlpCMinuteAssessment>(GetUri("api/v5/users/glp-c/quote-assessment/minute"), HttpMethod.Get, ct,
            signed: true, queryParameters: GlpCInstrumentQuery(begin, end, instrumentId, instrumentIdCode, instrumentType));

    /// <summary>GLP-C completed hours in an inclusive Unix millisecond range within 72 hours. Code takes precedence over ID.</summary>
    public Task<RestCallResult<List<OkxGlpCHourlyInstrumentAssessment>>> GetGlpCHourlyInstrumentAssessmentAsync(
        long begin, long end, string? instrumentId = null, string? instrumentIdCode = null, string? instrumentType = null, CancellationToken ct = default)
        => ProcessListRequestAsync<OkxGlpCHourlyInstrumentAssessment>(GetUri("api/v5/users/glp-c/quote-assessment/hour/instrument"), HttpMethod.Get, ct,
            signed: true, queryParameters: GlpCInstrumentQuery(begin, end, instrumentId, instrumentIdCode, instrumentType));

    /// <summary>GLP-C summary including provisional hours. Inclusive Unix milliseconds within 72 hours. PERP returns SWAP.</summary>
    public Task<RestCallResult<List<OkxGlpCHourlySummary>>> GetGlpCHourlyAssessmentSummaryAsync(
        long begin, long end, string? instrumentType = null, CancellationToken ct = default)
        => ProcessListRequestAsync<OkxGlpCHourlySummary>(GetUri("api/v5/users/glp-c/quote-assessment/hour/summary"), HttpMethod.Get, ct,
            signed: true, queryParameters: GlpCWindow(begin, end, instrumentType));

    private static void ValidateGlpCType(string instrumentType)
    {
        if (instrumentType is not ("SPOT" or "PERP")) throw new ArgumentOutOfRangeException(nameof(instrumentType));
    }

    private static ParameterCollection GlpCInstrumentQuery(long begin, long end, string? instrumentId, string? instrumentIdCode, string? instrumentType)
    {
        if (string.IsNullOrWhiteSpace(instrumentId) && string.IsNullOrWhiteSpace(instrumentIdCode))
            throw new ArgumentException("Supply an instrument ID or code.");
        var query = GlpCWindow(begin, end, instrumentType);
        query.AddOptional("instId", instrumentId);
        query.AddOptional("instIdCode", instrumentIdCode);
        return query;
    }

    private static ParameterCollection GlpCWindow(long begin, long end, string? instrumentType)
    {
        if (instrumentType != null) ValidateGlpCType(instrumentType);
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (begin < now - 72 * 3600000L || begin > end) throw new ArgumentOutOfRangeException(nameof(begin));
        if (end > now) throw new ArgumentOutOfRangeException(nameof(end));
        var query = new ParameterCollection { ["beginTs"] = begin, ["endTs"] = end };
        query.AddOptional("instType", instrumentType);
        return query;
    }
}
