namespace OKX.Api.Account;

public partial class OkxAccountRestClient
{
    private async Task<RestCallResult<OkxAccountMovePosition>> SendMovePositionsAsync(
        OkxAccountMovePositionRequest request, CancellationToken ct)
    {
        var parameters = new ParameterCollection
        {
            { "fromAcct", request.FromAccount },
            { "toAcct", request.ToAccount },
            { "legs", request.Legs },
            { "clientId", request.ClientOrderId },
        };
        var result = await SendAcknowledgementRequestAsync(GetUri("api/v5/account/move-positions"), parameters, ct)
            .ConfigureAwait(false);
        var raw = result.Raw ?? "";
        if (!result.Success) return new(result.Request, result.Response, raw, result.Error);

        var envelope = result.Data as JObject;
        var hasCode = OkxResponseCode.TryRead(envelope?["code"], out var code);
        OkxAccountMovePosition? item = null;
        var row = envelope?["data"] is JArray { Count: 1 } rows ? rows[0] as JObject : null;
        if (row != null)
        {
            try
            {
                item = row.ToObject<OkxAccountMovePosition>(JsonSerializer.Create(SerializerOptions.WithConverters));
            }
            catch (Exception ex) when (ex is JsonException or FormatException or OverflowException or InvalidCastException)
            {
                // Do not leak parser input or claim the move was rejected.
            }
        }
        var error = !hasCode ? UnconfirmedMove()
            : code != 0 ? CreateServerError(code, (envelope?["msg"] as JValue)?.Value as string, null)
            : row is null || item is null ? UnconfirmedMove()
            : VerifyMove(request, row, item);
        return new(result.Request, result.Response, item!, raw, error);
    }

    private static ServerError UnconfirmedMove()
        => new("Unconfirmed position transfer. Reconcile with OKX before retrying.");

    private static ServerError? VerifyMove(OkxAccountMovePositionRequest request, JObject row, OkxAccountMovePosition item)
    {
        static string? Text(JToken? token) => (token as JValue)?.Value as string;
        var pending = request.Legs.ToList();
        if (Text(row["clientId"]) != request.ClientOrderId || Text(row["fromAcct"]) != request.FromAccount ||
            Text(row["toAcct"]) != request.ToAccount || row["legs"] is not JArray legs ||
            legs.Count != pending.Count || item.Legs?.Count != legs.Count)
            return UnconfirmedMove();

        // Each submitted leg can be confirmed once, independent of reply order.
        for (var i = 0; i < legs.Count; i++)
        {
            if (legs[i] is not JObject leg || leg["from"] is not JObject from || leg["to"] is not JObject to ||
                !OkxResponseCode.TryRead(from["sCode"], out var sourceCode) ||
                !OkxResponseCode.TryRead(to["sCode"], out var destinationCode))
                return UnconfirmedMove();

            var id = Text(from["posId"]);
            if (sourceCode != 0 || destinationCode != 0)
            {
                if (!pending.Any(x => x.From.PositionId == id)) return UnconfirmedMove();
                var rejection = sourceCode != 0 ? from : to;
                return CreateServerError(sourceCode != 0 ? sourceCode : destinationCode,
                    Text(rejection["sMsg"]), Text(rejection["subCode"]));
            }

            var actual = item.Legs[i];
            var side = Text(from["side"]);
            if (actual?.From is null || actual.To is null ||
                string.IsNullOrWhiteSpace(Text(from["instId"])) || Text(from["instId"]) != Text(to["instId"]) ||
                Text(to["side"]) != (side == "buy" ? "sell" : "buy") ||
                !SameMoveAmount(Text(from["px"]), Text(to["px"]), actual.From.Price) ||
                Text(to["tdMode"]) is not ("cross" or "isolated") ||
                Text(to["posSide"]) is not ("net" or "long" or "short"))
                return UnconfirmedMove();

            // to.sz appears in the example but not in the response table.
            var match = pending.FindIndex(x => x.From.PositionId == id && MapConverter.GetString(x.From.Side) == side &&
                SameMoveAmount(x.From.Quantity, Text(from["sz"]), actual.From.Quantity) &&
                (to["sz"] is null || SameMoveAmount(x.From.Quantity, Text(to["sz"]), actual.To.Quantity)) &&
                (!x.To.TradeMode.HasValue || x.To.TradeMode == actual.To.TradeMode) &&
                (!x.To.PositionSide.HasValue || x.To.PositionSide == actual.To.PositionSide) &&
                (string.IsNullOrEmpty(x.To.Currency) || x.To.Currency == Text(to["ccy"])));
            if (match < 0) return UnconfirmedMove();
            pending.RemoveAt(match);
        }

        return Text(row["state"]) == "filled" && item.State == OkxAccountMovePositionState.Filled &&
            !string.IsNullOrWhiteSpace(Text(row["blockTdId"])) &&
            item.BlockTradeIdText != "0" && Text(row["ts"]) == item.Timestamp.ToOkxString() &&
            item.Timestamp is >= 1000000000000 and <= 253402300799999 ? null : UnconfirmedMove();
    }

    // Do not let decimal conversion round distinct quantities or transfer prices into a match.
    private static bool SameMoveAmount(string? expected, string? received, decimal? parsed)
    {
        static string Normalize(string text)
            => (text.Contains(".") ? text.TrimEnd('0').TrimEnd('.') : text).TrimStart('0');

        const string number = @"\A[0-9]+(?:\.[0-9]+)?\z";
        return parsed is > 0 && expected != null && received != null &&
            Regex.IsMatch(expected, number) && Regex.IsMatch(received, number) &&
            Normalize(expected) == Normalize(received) &&
            Normalize(received) == Normalize(parsed.Value.ToString(CultureInfo.InvariantCulture));
    }
}
