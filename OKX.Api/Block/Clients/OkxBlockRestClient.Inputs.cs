using System.Numerics;

namespace OKX.Api.Block;

public partial class OkxBlockRestClient
{
    private static void CheckLeg(string instrument, string size, OkxTradeOrderSide side, string? targetCurrency = null)
    {
        RequireId(instrument, nameof(instrument));
        if (size is null) throw new ArgumentNullException(nameof(size));
        OkxOrderInput.ValidateQuantity(size, nameof(size));
        if (side is not (OkxTradeOrderSide.Buy or OkxTradeOrderSide.Sell))
            throw new ArgumentOutOfRangeException(nameof(side));
        if (targetCurrency is not (null or "" or "base_ccy" or "quote_ccy"))
            throw new ArgumentException("Invalid target currency.", nameof(targetCurrency));
    }

    private static OkxBlockAllocationRequest[] CaptureAllocations(IEnumerable<OkxBlockAllocationRequest> accounts,
        OkxBlockLegRequest[] legs)
    {
        var nested = new OkxNestedBodyArrays<OkxBlockAllocationLegRequest>(leg =>
        {
            if (leg is null || string.IsNullOrWhiteSpace(leg.InstrumentId) || string.IsNullOrEmpty(leg.Size))
                throw new ArgumentException("Supply an instrument and size for each allocated leg.");
            OkxOrderInput.ValidateQuantity(leg.Size, nameof(leg.Size));
            return leg with { };
        });
        var names = new HashSet<string>(StringComparer.Ordinal);
        var items = new List<OkxBlockAllocationRequest>();
        foreach (var account in accounts)
        {
            if (account is null || string.IsNullOrWhiteSpace(account.Account) || !names.Add(account.Account))
                throw new ArgumentException("Supply distinct account names.", nameof(accounts));
            if (names.Count - (names.Contains("0") ? 1 : 0) > 10)
                throw new ArgumentException("At most ten allocated subaccounts are allowed.", nameof(accounts));
            var copy = account with { };
            var allocated = nested.Capture(copy.Legs);
            if (allocated is null || allocated.Length != legs.Length)
                throw new ArgumentException("Each account must allocate every RFQ leg.", nameof(accounts));
            copy.Legs = allocated;
            items.Add(copy);
        }
        if (items.Count > 0) ValidateAllocationSizes(legs, items);
        return items.ToArray();
    }

    private static void ValidateAllocationSizes(OkxBlockLegRequest[] legs, List<OkxBlockAllocationRequest> accounts)
    {
        // Scale to a common integer unit; dividing or rounding decimal ratios can hide a size mismatch.
        var sizes = legs.Select(leg => leg.Size).Concat(accounts.SelectMany(a => a.Legs).Select(leg => leg.Size));
        var scale = sizes.Max(s => s.Contains(".") ? s.Length - s.IndexOf('.') - 1 : 0);

        var totals = legs.ToDictionary(leg => leg.InstrumentId, leg => Units(leg.Size, scale));
        var remaining = new Dictionary<string, BigInteger>(totals);
        foreach (var account in accounts)
        {
            var allocated = account.Legs.ToDictionary(leg => leg.InstrumentId, leg => Units(leg.Size, scale));
            var first = allocated.First();
            foreach (var leg in allocated)
            {
                if (!totals.TryGetValue(leg.Key, out var parent) ||
                    leg.Value * totals[first.Key] != first.Value * parent)
                    throw new ArgumentException("Each account must keep the same proportion across RFQ instruments.");
                remaining[leg.Key] -= leg.Value;
            }
        }
        if (remaining.Values.Any(size => size != 0))
            throw new ArgumentException("Allocated sizes must sum to the RFQ size for each instrument.");
    }

    private static OkxBlockQuoteProductRequest CaptureProduct(OkxBlockQuoteProductRequest product)
    {
        var spot = product.InstrumentType == OkxInstrumentType.Spot;
        if (!spot && product.InstrumentType is not (OkxInstrumentType.Futures or OkxInstrumentType.Option or OkxInstrumentType.Swap))
            throw new ArgumentException("Invalid maker instrument type.", nameof(product));
        if (product.Data is null) throw new ArgumentException("Supply a product data array.", nameof(product));
        var data = new List<OkxBlockQuoteProductRequestData>();
        foreach (var entry in product.Data)
        {
            if (entry is null || (spot ? string.IsNullOrWhiteSpace(entry.InstrumentId) || entry.InstrumentFamily != null
                : string.IsNullOrWhiteSpace(entry.InstrumentFamily) || entry.InstrumentId != null))
                throw new ArgumentException("Specify instId for spot and instFamily for derivatives.", nameof(product));
            data.Add(entry with { });
        }
        return product with { Data = data };
    }

    private static BigInteger Units(string size, int scale)
    {
        var parts = size.Split('.');
        var fraction = parts.Length == 2 ? parts[1].TrimEnd('0') : "";
        return BigInteger.Parse(parts[0] + fraction.PadRight(scale, '0'), CultureInfo.InvariantCulture);
    }
}
