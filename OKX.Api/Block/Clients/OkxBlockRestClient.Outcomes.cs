using System.Numerics;

namespace OKX.Api.Block;

public partial class OkxBlockRestClient
{
    private static T? ReadRow<T>(JObject row) where T : class
    {
        try
        {
            return row.ToObject<T>(JsonSerializer.Create(SerializerOptions.WithConverters));
        }
        catch (Exception ex) when (ex is JsonException or FormatException or OverflowException or InvalidCastException)
        {
            return null;
        }
    }

    private static ServerError Unconfirmed(ServerError? error)
    {
        const string warning = "Unconfirmed Block Trading outcome. Reconcile with OKX before retrying.";
        return error?.Code is int code ? new ServerError(code, $"{error.Message} {warning}", error.Data) : new ServerError(warning);
    }

    private static ServerError? EnvelopeError(JObject? envelope, out int code)
    {
        if (!OkxResponseCode.TryRead(envelope?["code"], out code))
            return Unconfirmed(null);
        return code == 0 ? null : CreateServerError(code, (envelope?["msg"] as JValue)?.Value as string, null);
    }

    private static ServerError Rejection(JObject row, int code)
        => CreateServerError(code, (row["sMsg"] as JValue)?.Value as string, (row["subCode"] as JValue)?.Value as string);

    private static bool IsId(JToken? token) => token is JValue { Value: string value } &&
        !string.IsNullOrWhiteSpace(value) && value != "0" && !value.Any(char.IsWhiteSpace);

    private static bool Matches(JToken? token, string? expected)
        => expected is null || token is JValue { Value: string value } && value == expected;

    private async Task<RestCallResult<T>> CancelOneAsync<T>(string action, string? id, string? clientId,
        CancellationToken ct, string? rfqId = null) where T : OkxRestApiErrorBase
    {
        var result = await CancelAsync<T>(action, false, id == null ? null : [id],
            clientId == null ? null : [clientId], ct, rfqId).ConfigureAwait(false);
        return result.As(result.Data is { Count: 1 } rows ? rows[0] : default!);
    }

    private async Task<RestCallResult<List<T>>> CancelAsync<T>(string action, bool batch, IEnumerable<string>? ids,
        IEnumerable<string>? clientIds, CancellationToken ct, string? rfqId = null) where T : OkxRestApiErrorBase
    {
        if (ct.IsCancellationRequested) return new(new CancellationRequestedError());
        if (ids is null && clientIds is null) throw new ArgumentException("Supply an exchange ID or client ID.");
        var quote = typeof(T) == typeof(OkxBlockCancelQuoteResponse);
        var exchangeField = quote ? "quoteId" : "rfqId";
        var clientField = quote ? "clQuoteId" : "clRfqId";
        var primary = ids != null ? exchangeField : clientField;
        var exchange = ids?.Take(101).ToArray();
        var clients = ReferenceEquals(ids, clientIds) ? exchange : clientIds?.Take(101).ToArray();
        var parameters = new ParameterCollection();
        void AddIds(string field, string[]? values)
        {
            if (values is null) return;
            if (values.Length is < 1 or > 100 || values.Distinct(StringComparer.Ordinal).Count() != values.Length)
                throw new ArgumentException("Supply 1–100 distinct IDs.", field);
            foreach (var id in values)
            {
                if (field == clientField) ValidateLabel(id, 32, field);
                else RequireId(id, field);
            }
            parameters.Add(batch ? field + "s" : field, batch ? values : values[0]);
        }
        AddIds(exchangeField, exchange);
        AddIds(clientField, clients);
        if (rfqId != null)
        {
            RequireId(rfqId, nameof(rfqId));
            parameters.Add("rfqId", rfqId);
        }
        var pending = new HashSet<string>(exchange ?? clients!, StringComparer.Ordinal);
        var returnedIds = new HashSet<string>(StringComparer.Ordinal);
        var result = await SendAcknowledgementRequestAsync(GetUri("api/v5/rfq/" + action), parameters, ct).ConfigureAwait(false);
        var raw = result.Raw ?? "";
        if (!result.Success) return new(result.Request, result.Response, raw, result.Error);
        var envelope = result.Data as JObject;
        var error = EnvelopeError(envelope, out var code);
        if (code is not (0 or 1 or 2)) return new(result.Request, result.Response, raw, error!);

        var items = new List<T>();
        var rows = envelope?["data"] as JArray;
        var complete = rows?.Count == pending.Count;
        var accepted = 0;
        var unidentified = 0;
        ServerError? rejected = null;
        if (rows != null)
        {
            foreach (var token in rows)
            {
                if (token is not JObject row || !OkxResponseCode.TryRead(row["sCode"], out var status) ||
                    ReadRow<T>(row) is not { } item)
                {
                    complete = false;
                    continue;
                }
                items.Add(item);
                if (status != 0 && row[primary] is null or JValue { Value: "" or null }) unidentified++;
                else if (row[primary] is not JValue { Value: string id } || !pending.Remove(id)) complete = false;
                if (status == 0)
                {
                    if (!IsId(row[exchangeField]) || !returnedIds.Add((string)row[exchangeField]!)) complete = false;
                    accepted++;
                }
                else rejected ??= Rejection(row, status);
                if (row["rfqId"] != null && !Matches(row["rfqId"], rfqId)) complete = false;
            }
        }

        if (!complete || pending.Count != unidentified || code == 1 && accepted > 0 ||
            code == 2 && (accepted == 0 || rejected is null))
            error = Unconfirmed(error);
        else if (error is null || code == 1 && items.Count == 1)
            error = rejected ?? error;
        return new(result.Request, result.Response, items, raw, error);
    }

    private static void RequireId(string? id, string name)
    {
        if (string.IsNullOrWhiteSpace(id) || id == "0" || id!.Any(char.IsWhiteSpace))
            throw new ArgumentException("Supply a nonblank exchange ID.", name);
    }

    private static void ValidateLabel(string? text, int limit, string name)
    {
        if (text is null || text.Length > limit || !Regex.IsMatch(text, @"\A[A-Za-z0-9]+\z"))
            throw new ArgumentException($"Use 1–{limit} case-sensitive alphanumeric characters.", name);
    }

    // One outcome per action, including one parent trade for a Group RFQ.
    private async Task<RestCallResult<T>> SendBlockAsync<T>(string action, ParameterCollection? parameters,
        CancellationToken ct, Func<JObject, bool> matches) where T : class
    {
        var result = await SendAcknowledgementRequestAsync(GetUri("api/v5/rfq/" + action), parameters, ct).ConfigureAwait(false);
        var raw = result.Raw ?? "";
        if (!result.Success) return new(result.Request, result.Response, raw, result.Error);
        var envelope = result.Data as JObject;
        var error = EnvelopeError(envelope, out var code);
        if (code is not (0 or 1 or 2)) return new(result.Request, result.Response, raw, error!);
        if (envelope?["data"] is not JArray { Count: 1 } rows || rows[0] is not JObject row)
            return new(result.Request, result.Response, raw, Unconfirmed(error));

        var matched = matches(row);
        var item = ReadRow<T>(row);
        var status = 0;
        if (row["sCode"] != null && !OkxResponseCode.TryRead(row["sCode"], out status))
            return new(result.Request, result.Response, raw, Unconfirmed(error));
        if (status != 0 && code is 0 or 1 && (error is null || error.Code.HasValue))
            error = Rejection(row, status);
        else if (item is null || !matched || code is 1 or 2)
            error = Unconfirmed(error);
        return new(result.Request, result.Response, item!, raw, error);
    }

    private static bool Milliseconds(JToken? token, out long value)
    {
        value = 0;
        return token is JValue { Value: string text } &&
            long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) &&
            value is >= 1000000000000 and <= 253402300799999 && text == value.ToOkxString();
    }

    private Task<RestCallResult<OkxTimestamp>> SendTimestampAsync(string action, CancellationToken ct)
        => SendBlockAsync<OkxTimestamp>(action, null, ct, row => Milliseconds(row["ts"], out var timestamp));

    private static bool CountdownMatches(JObject row, int timeout)
    {
        // Block's sample is in seconds, whereas the shared response model exposes milliseconds.
        if (row["ts"] is not JValue { Value: string received } ||
            row["triggerTime"] is not JValue { Value: string trigger }) return false;
        var seconds = received.Length == 10;
        if (seconds)
        {
            row["ts"] = received + "000";
            if (trigger != "0") row["triggerTime"] = trigger + "000";
        }
        if (!Milliseconds(row["ts"], out var ts)) return false;
        if (timeout == 0) return trigger == "0";
        return Milliseconds(row["triggerTime"], out var deadline) && deadline - ts == timeout * 1000L;
    }

    private static bool Created(JObject row, string? clientId, string? rfqId)
    {
        if (!IsId(row["rfqId"]) || !Matches(row["rfqId"], rfqId) ||
            row["state"] is not JValue { Value: "active" or "pending_fill" or "filled" }) return false;
        return rfqId is null ? Matches(row["clRfqId"], clientId)
            : IsId(row["quoteId"]) && Matches(row["clQuoteId"], clientId);
    }

    private static bool RfqMatches(JObject row, ParameterCollection request, string? clientId)
    {
        if (!Created(row, clientId, null)) return false;
        var legs = (OkxBlockLegRequest[])request["legs"];
        if (!MatchLegs(row, legs, (leg, actual) => Matches(actual["instId"], leg.InstrumentId) &&
            Matches(actual["side"], MapConverter.GetString(leg.Side)) && SameNumber(actual["sz"], leg.Size))) return false;

        var expected = request.TryGetValue("acctAlloc", out var value) ? (OkxBlockAllocationRequest[])value : [];
        if (expected.Length == 0) return row["acctAlloc"] is null or JArray { Count: 0 };
        if (!IsId(row["groupId"]) || row["acctAlloc"] is not JArray accounts || accounts.Count != expected.Length)
            return false;
        var pending = expected.ToDictionary(a => a.Account, StringComparer.Ordinal);
        return accounts.All(x => x is JObject account && account["acct"] is JValue { Value: string name }
            && pending.TryGetValue(name, out var allocation) && pending.Remove(name)
            && OkxResponseCode.TryRead(account["sCode"], out var code) && code == 0
            && MatchLegs(account, allocation.Legs, (leg, actual) =>
                Matches(actual["instId"], leg.InstrumentId) && SameNumber(actual["sz"], leg.Size)));
    }

    private static bool MatchLegs<T>(JObject row, IEnumerable<T> requested, Func<T, JObject, bool> matches)
    {
        if (row["legs"] is not JArray { Count: > 0 and <= 15 } legs) return false;
        var pending = legs.ToList();
        foreach (var leg in requested)
        {
            var index = pending.FindIndex(x => x is JObject actual && matches(leg, actual));
            if (index < 0) return false;
            pending.RemoveAt(index);
        }
        return pending.Count == 0;
    }

    private static bool SameNumber(JToken? token, string expected)
    {
        if (token is not JValue { Value: string text } || !Regex.IsMatch(text, @"\A[0-9]+(?:\.[0-9]+)?\z")) return false;
        static string Normalize(string s) => (s.Contains(".") ? s.TrimEnd('0').TrimEnd('.') : s).TrimStart('0');
        return Normalize(text) == Normalize(expected);
    }

    private static bool ExecutionMatches(JObject row, string rfqId, string quoteId, OkxBlockLegSize[]? requested)
    {
        // Execute Quote specifies milliseconds but shows a ten-digit Unix timestamp in the example.
        if (row["cTime"] is JValue { Value: string { Length: 10 } seconds }) row["cTime"] = seconds + "000";
        if (!Milliseconds(row["cTime"], out var timestamp) ||
            !Matches(row["rfqId"], rfqId) || !Matches(row["quoteId"], quoteId) ||
            row["legs"] is not JArray { Count: > 0 } legs ||
            row["isSuccessful"] is not (null or JValue { Value: true }) ||
            row["errorCode"] is not (null or JValue { Value: "" or "0" })) return false;
        if (requested != null && !MatchLegs(row, requested, (leg, actual) =>
            Matches(actual["instId"], leg.InstrumentId) && SameNumber(actual["sz"], leg.Size)))
            return false;

        var group = row["acctAlloc"] is JArray { Count: > 0 };
        if (legs.Count > 15 || !legs.All(x => x is JObject leg && IsId(leg["instId"]) &&
            leg["side"] is JValue { Value: "buy" or "sell" } && PositiveAmount(leg["px"]) && PositiveAmount(leg["sz"]) &&
            (group || IsId(leg["tradeId"])))) return false;
        if (!group) return IsId(row["blockTdId"]) && row["acctAlloc"] is null or JArray { Count: 0 };
        return GroupExecutionMatches(legs, (JArray)row["acctAlloc"]!);
    }

    private static bool GroupExecutionMatches(JArray legs, JArray allocations)
    {
        var fills = new Dictionary<string, List<JObject>>(StringComparer.Ordinal);
        foreach (JObject leg in legs)
        {
            var instrument = (string)leg["instId"]!;
            if (fills.ContainsKey(instrument)) return false;
            fills.Add(instrument, []);
        }

        var accounts = new HashSet<string>(StringComparer.Ordinal);
        foreach (var token in allocations)
        {
            if (token is not JObject account || account["acct"] is not JValue { Value: string name } ||
                string.IsNullOrWhiteSpace(name) || !accounts.Add(name) ||
                !OkxResponseCode.TryRead(account["sCode"], out var code) || code != 0 || !IsId(account["blockTdId"]) ||
                account["legs"] is not JArray children || children.Count != legs.Count) return false;
            // Trade history's errorCode maps to the same public Code as Execute Quote's sCode.
            if (account["errorCode"] is { } alias && (!OkxResponseCode.TryRead(alias, out var other) || other != 0))
                return false;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var child in children)
            {
                if (child is not JObject part || !IsId(part["tradeId"]) || !PositiveAmount(part["sz"])) return false;
                // A missing instrument is unambiguous only for a single-leg group.
                var id = part["instId"] ?? (legs.Count == 1 ? legs[0]!["instId"] : null);
                if (id is not JValue { Value: string instrument } || !seen.Add(instrument) ||
                    !fills.TryGetValue(instrument, out var parts)) return false;
                parts.Add(part);
            }
        }

        return legs.Cast<JObject>().All(leg => TotalsMatch(leg, fills[(string)leg["instId"]!]));
    }

    private static bool TotalsMatch(JObject parent, List<JObject> fills)
    {
        // All amounts must fit the decimal model exactly. Sum as integers to avoid rounding or overflow.
        const int scale = 28;
        var size = Units((string)parent["sz"]!, scale);
        foreach (var fill in fills) size -= Units((string)fill["sz"]!, scale);
        if (!size.IsZero) return false;

        var fee = BigInteger.Zero;
        string? currency = null;
        var comparable = true;
        foreach (var leg in fills.Append(parent))
        {
            if (leg["fee"] is null or { Type: JTokenType.Null } or JValue { Value: "" })
            {
                comparable = false;
                continue;
            }
            if (leg["fee"] is not JValue { Value: string text } ||
                !decimal.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out var amount) ||
                !SameNumber(text.StartsWith("-", StringComparison.Ordinal) ? text.Substring(1) : text,
                    Math.Abs(amount).ToString(CultureInfo.InvariantCulture))) return false;

            if (leg["feeCcy"] is not JValue { Value: string unit } || string.IsNullOrWhiteSpace(unit))
                comparable = false;
            else if (currency != null && currency != unit) return false;
            else currency = unit;

            var units = Units(text, scale);
            fee += ReferenceEquals(leg, parent) ? -units : units;
        }
        return !comparable || fee.IsZero;
    }

    private static bool PositiveAmount(JToken? value) => value is JValue { Value: string text } &&
        decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) &&
        amount > 0 && SameNumber(value, amount.ToString(CultureInfo.InvariantCulture));
}
