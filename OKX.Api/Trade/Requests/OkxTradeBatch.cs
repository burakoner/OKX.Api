namespace OKX.Api.Trade;

internal static class OkxTradeBatch
{
    // Copy each parent and its protection before MoveNext can change either.
    internal static List<T> Capture<T>(IEnumerable<T> orders, Func<T, T> copy, string parameterName)
    {
        const string message = "A Place or Amend batch requires between 1 and 20 orders.";
        var result = new List<T>();
        foreach (var order in orders)
        {
            if (result.Count == 20) throw new ArgumentException(message, parameterName);
            result.Add(copy(order));
        }
        if (result.Count == 0) throw new ArgumentException(message, parameterName);
        return result;
    }
}

// One instance per batch. Copy a leg before its iterator can reuse it for the next level.
internal sealed class OkxTradeAttachments<T>(Func<T, T> copy) where T : class
{
    private readonly List<(IEnumerable<T> Source, T[] Items)> _shared = [];

    public T[]? Capture(IEnumerable<T>? source)
    {
        if (source is null) return null;

        // A parent iterator can repopulate the same list between yields. A shared
        // one-shot sequence, on the other hand, must not be drained a second time.
        if (source is IList<T> or IReadOnlyList<T>) return source.Select(copy).ToArray();
        foreach (var snapshot in _shared)
            if (ReferenceEquals(snapshot.Source, source)) return snapshot.Items;

        var items = source.Select(copy).ToArray();
        _shared.Add((source, items));
        return items;
    }
}
