namespace OKX.Api.Trade;

// Shared by Trade commands and REST Algo cancellation. Do not apply these rules to
// other endpoints that also use "data" (including legitimate empty lists).
internal static class OkxTradeAcknowledgements
{
    internal static (List<T>? Items, ServerError? Error) Read<T>(JToken? response, int expected, bool single, bool socket)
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

        if (!complete)
        {
            const string warning = "Incomplete OKX order acknowledgement. Reconcile orders before retrying.";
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

    private static bool HasOrderId<T>(JObject row)
    {
        // Algo IDs are strings and need not fit a Trade order's Int64 representation.
        if (typeof(T) == typeof(OkxAlgoCancelOrderResponse))
            return row["algoId"] is JValue { Value: string algoId } && !string.IsNullOrWhiteSpace(algoId);
        return row["ordId"]?.Type is JTokenType.String or JTokenType.Integer
            && long.TryParse(row["ordId"]!.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0;
    }
}
