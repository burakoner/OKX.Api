namespace OKX.Api.Trade;

internal static class OkxTradeBatch
{
    // Copy each parent and its protection before MoveNext can change either.
    internal static List<T> Capture<T>(IEnumerable<T> orders, Func<T, T> copy, string parameterName)
    {
        const string message = "A Place or Amend batch requires between 1 and 20 orders.";
        var result = new List<T>();
        HashSet<string>? placementIds = null;
        foreach (var order in orders)
        {
            if (result.Count == 20) throw new ArgumentException(message, parameterName);
            var item = copy(order);
            if (item is OkxTradeOrderPlaceRequest { ClientOrderId: { Length: > 0 } id }
                && !(placementIds ??= new(StringComparer.Ordinal)).Add(id))
                throw new ArgumentException("Each supplied client order ID must be unique in a Place batch.", parameterName);
            result.Add(item);
        }
        if (result.Count == 0) throw new ArgumentException(message, parameterName);
        return result;
    }
}
