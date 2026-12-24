namespace OKX.Api.Trade;

// Shared by Trade commands and REST Algo cancellation. Do not apply these rules to
// other endpoints that also use "data" (including legitimate empty lists).
internal static class OkxTradeAcknowledgements
{
    internal static (List<T>? Items, ServerError? Error) Read<T>(JToken? response, int expected, bool single, bool socket,
        OkxTradeOrderTarget[]? targets = null)
        where T : OkxRestApiErrorBase
    {
        var envelope = response as JObject;
        var hasCode = OkxResponseCode.TryRead(envelope?["code"], out var code);
        var message = envelope?["msg"]?.Type == JTokenType.String ? (string?)envelope["msg"] : null;
        ServerError? error = null;
        if (hasCode && code != 0)
        {
            error = new ServerError(code, string.IsNullOrWhiteSpace(message) ? $"OKX error {code}" : message!);
            if (code is not (1 or 2)) return (null, error);
        }

        var rows = envelope?["data"] as JArray;
        var complete = hasCode && expected > 0 && rows?.Count == expected;
        var items = new List<T>();
        if (rows is not null)
        {
            var serializer = JsonSerializer.Create(SerializerOptions.WithConverters);
            foreach (var row in rows)
            {
                if (row is not JObject obj || !OkxResponseCode.TryRead(obj["sCode"], out var status))
                {
                    complete = false;
                    continue;
                }

                // A rejected order may not have an ID. Never infer acceptance without one.
                if (status == 0 && !HasOrderId<T>(obj))
                {
                    complete = false;
                    continue;
                }

                try
                {
                    var item = obj.ToObject<T>(serializer);
                    if (item is null) complete = false;
                    else items.Add(item);
                }
                catch (JsonException)
                {
                    // An unreadable sibling must not hide an already accepted order.
                    complete = false;
                }
            }
        }

        // A repeated placement ID cannot confirm two new orders. Amendments and cancellations
        // may refer to the same existing order; preserve all rows in either case.
        if (typeof(T) == typeof(OkxTradeOrderPlaceResponse) && items.Count > 1)
        {
            var accepted = new HashSet<long>();
            foreach (var item in items.OfType<OkxTradeOrderPlaceResponse>())
                if (item.ErrorCode == "0" && item.OrderId is long id && !accepted.Add(id))
                    complete = false;
        }

        // Check original tokens before relying on any coerced DTO identifiers.
        var mismatch = complete && targets != null
            && !MatchTargets(targets, rows!, typeof(T) == typeof(OkxTradeOrderPlaceResponse));

        if (!complete || mismatch)
        {
            var warning = mismatch
                ? "OKX acknowledgement IDs do not match the submitted orders. Reconcile orders before retrying."
                : "Incomplete OKX order acknowledgement. Reconcile orders before retrying.";
            error = error is null ? new ServerError(warning) : new ServerError(code, $"{error.Message} {warning}");
        }
        else if (single && (code == 1 || !socket && code == 0)
            && int.TryParse(items[0].ErrorCode, out var rejection) && rejection != 0)
        {
            // Keep the legacy WS code-0 command convention and REST numeric item errors.
            var item = items[0];
            var detail = string.IsNullOrWhiteSpace(item.ErrorMessage) ? $"OKX order error {rejection}" : item.ErrorMessage!;
            var subCode = string.IsNullOrWhiteSpace(item.SubCode) ? null : item.SubCode;
            if (subCode is not null) detail += $" (subCode: {subCode})";
            error = new ServerError(rejection, detail, subCode);
        }

        // Algo cancellation returns a list even for one target. Only scalar Trade calls
        // must avoid choosing a single reply out of several inconsistent rows.
        var scalar = single && typeof(T) != typeof(OkxAlgoCancelOrderResponse);
        return (items.Count == 0 || scalar && rows?.Count != 1 ? null : items, error);
    }

    private static bool MatchTargets(OkxTradeOrderTarget[] targets, JArray rows, bool placement)
    {
        if (targets.Length != rows.Count || targets.Length > 20) return false;
        if (targets.Length == 1) return targets[0].Matches(rows[0]);

        // Reserve named placements so an unnamed order cannot absorb a duplicate echo.
        if (placement)
        {
            var named = new HashSet<string>(StringComparer.Ordinal);
            foreach (var target in targets)
                if (target.ClientId is { Length: > 0 } id) named.Add(id);
            if (named.Count == 0) return true;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in rows)
                if (row["clOrdId"] is JValue { Value: string id } && named.Contains(id) && !seen.Add(id))
                    return false;
        }

        // A rejection with no ID might fit several targets. Reassign earlier matches
        // when necessary so a less specific row cannot take the only valid match.
        var assigned = new int[rows.Count];
        var visited = new int[rows.Count];
        bool Assign(int target, int attempt)
        {
            for (var i = 0; i < rows.Count; i++)
            {
                if (visited[i] == attempt || !targets[target].Matches(rows[i])) continue;
                visited[i] = attempt;
                if (assigned[i] != 0 && !Assign(assigned[i] - 1, attempt)) continue;
                assigned[i] = target + 1;
                return true;
            }
            return false;
        }

        for (var i = 0; i < targets.Length; i++)
            if (!Assign(i, i + 1)) return false;
        return true;
    }

    private static bool HasOrderId<T>(JObject row)
    {
        // Algo IDs are strings and need not fit a Trade order's Int64 representation.
        if (typeof(T) == typeof(OkxAlgoCancelOrderResponse))
            return row["algoId"] is JValue { Value: string algoId } && !string.IsNullOrWhiteSpace(algoId);
        return row["ordId"]?.Type is JTokenType.String or JTokenType.Integer
            && long.TryParse(row["ordId"]!.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0;
    }
}
