namespace OKX.Api.Trade;

// Identity of one submitted command, independent of its position in a batch.
internal readonly struct OkxTradeOrderTarget(long? orderId, string? clientOrderId, string? requestId = null)
{
    public string? ClientId => clientOrderId;
    public static OkxTradeOrderTarget From(OkxTradeOrderPlaceRequest order) => new(null, order.ClientOrderId);
    public static OkxTradeOrderTarget From(OkxTradeOrderAmendRequest order) => new(order.OrderId, order.ClientOrderId, order.RequestId);
    public static OkxTradeOrderTarget From(OkxTradeOrderCancelRequest order) => new(order.OrderId, order.ClientOrderId);

    public bool Matches(JToken row, bool algo = false)
    {
        var rejected = row["sCode"]!.ToString() != "0";
        if (!MatchesEcho(requestId, row["reqId"], rejected)) return false;

        // OKX uses the exchange ID instead of the client ID when both are sent.
        if (orderId is null) return MatchesEcho(clientOrderId, row[algo ? "algoClOrdId" : "clOrdId"], rejected);
        var id = row[algo ? "algoId" : "ordId"];
        if (rejected && Missing(id)) return true;
        return id?.Type is JTokenType.String or JTokenType.Integer
            && id.ToString() == orderId.Value.ToOkxString();
    }

    private static bool Missing(JToken? value) => value is null || value.Type == JTokenType.Null
        || value.Type == JTokenType.String && (string?)value == "";

    private static bool MatchesEcho(string? sent, JToken? value, bool rejected)
        => string.IsNullOrEmpty(sent) || rejected && Missing(value)
            || value?.Type == JTokenType.String && (string?)value == sent;
}
