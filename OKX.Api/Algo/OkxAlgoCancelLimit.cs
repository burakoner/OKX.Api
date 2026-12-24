namespace OKX.Api.Algo;

// One batch can charge several scopes. Reserve all of them together or none.
internal sealed class OkxAlgoCancelLimit
{
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(2);
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<Entry> _entries = [];

    // An option ID ends in -expiry-strike-C/P. Preserve the complete family, including _UM.
    private static string Scope(string instrument)
    {
        var option = Regex.Match(instrument, @"^(.+)-[0-9]{6}-[0-9]+(?:\.[0-9]+)?-[CP]\z");
        return option.Success ? "option:" + option.Groups[1].Value : instrument;
    }

    internal async Task<Entry?> ReserveAsync(List<OkxAlgoCancelOrderRequest> orders, RateLimitingBehavior behavior, CancellationToken ct)
    {
        var weights = orders.GroupBy(order => Scope(order.InstrumentId!)).ToDictionary(group => group.Key, group => group.Count());
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var wait = TimeSpan.Zero;
            lock (_entries)
            {
                var now = _clock.Elapsed;
                _entries.RemoveAll(entry => entry.Until <= now);
                foreach (var demand in weights)
                {
                    var used = demand.Value;
                    var firstRelease = now + Window;
                    foreach (var entry in _entries)
                    {
                        if (!entry.Weights.TryGetValue(demand.Key, out var weight)) continue;
                        used += weight;
                        if (entry.Until < firstRelease) firstRelease = entry.Until;
                    }
                    if (used > 20 && firstRelease - now > wait) wait = firstRelease - now;
                }
                if (wait == TimeSpan.Zero)
                {
                    var entry = new Entry(this, weights);
                    _entries.Add(entry);
                    return entry;
                }
            }
            if (behavior == RateLimitingBehavior.Fail) return null;
            await Task.Delay((int)Math.Ceiling(wait.TotalMilliseconds), ct).ConfigureAwait(false);
        }
    }

    // Pending requests may still be waiting for transport throttling or time synchronization.
    internal sealed class Entry(OkxAlgoCancelLimit owner, Dictionary<string, int> weights) : IDisposable
    {
        internal Dictionary<string, int> Weights { get; } = weights;
        internal TimeSpan Until { get; private set; } = TimeSpan.MaxValue;

        public void Dispose()
        {
            lock (owner._entries) Until = owner._clock.Elapsed + Window;
        }
    }
}
