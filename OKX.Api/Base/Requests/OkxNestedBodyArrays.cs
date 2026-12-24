namespace OKX.Api.Base;

// Per request: preserve nested lists and one-shot sequences shared across parents.
internal sealed class OkxNestedBodyArrays<T>(Func<T, T> copy) where T : class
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
