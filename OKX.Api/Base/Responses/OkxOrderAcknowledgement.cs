namespace OKX.Api.Base;

// Only for single Spread, Algo and DCA commands that return an ID and sCode.
internal static class OkxOrderAcknowledgement
{
    internal static (T? Item, ServerError? Error) Read<T>(JToken? response, OkxTradeOrderTarget target)
        where T : OkxRestApiErrorBase
    {
        var envelope = response as JObject;
        var hasCode = OkxResponseCode.TryRead(envelope?["code"], out var code);
        var message = (envelope?["msg"] as JValue)?.Value as string;
        var error = hasCode && code != 0 ? OkxBaseRestClient.CreateServerError(code, message, null) : null;
        if (hasCode && code is not (0 or 1 or 2)) return (null, error);

        ServerError Unconfirmed(string reason)
        {
            var warning = $"{reason} Reconcile orders before retrying.";
            return error is null ? new ServerError(warning) : new ServerError(code, $"{error.Message} {warning}");
        }

        const string incomplete = "Incomplete OKX order acknowledgement.";
        if (envelope?["data"] is not JArray { Count: 1 } rows || rows[0] is not JObject row
            || !OkxResponseCode.TryRead(row["sCode"], out var status))
            return (null, Unconfirmed(incomplete));

        var stringId = typeof(T) == typeof(OkxAlgoOrderResponse) || typeof(T) == typeof(OkxAlgoAmendOrderResponse);
        var algo = stringId || typeof(T) == typeof(OkxDcaOrderResponse);
        var id = row[algo ? "algoId" : "ordId"];
        if (!ValidId(id, stringId, rejected: status != 0)) return (null, Unconfirmed(incomplete));

        T? item;
        try
        {
            item = row.ToObject<T>(JsonSerializer.Create(SerializerOptions.WithConverters));
        }
        catch (Exception ex) when (ex is JsonException or OverflowException or InvalidCastException)
        {
            return (null, Unconfirmed(incomplete));
        }

        if (item is null || !hasCode) return (item, Unconfirmed(incomplete));
        if (!target.Matches(row, algo))
            return (item, Unconfirmed("OKX acknowledgement IDs do not match the submitted order."));
        if (code == 2 || code == 1 && status == 0)
            return (item, Unconfirmed("Conflicting OKX order outcomes."));
        if (status != 0)
            error = OkxBaseRestClient.CreateServerError(status, item.ErrorMessage, item.SubCode);
        return (item, error);
    }

    private static bool ValidId(JToken? id, bool stringId, bool rejected)
    {
        if (id is null || id.Type == JTokenType.Null || id is JValue { Value: "" }) return rejected;
        if (id is not JValue { Value: string value } || string.IsNullOrWhiteSpace(value) || value == "0") return false;
        // Algo IDs stay strings. For Int64 DTOs prevent rounding, overflow and exponent notation.
        return stringId || long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            && number > 0 && number.ToOkxString() == value;
    }
}
