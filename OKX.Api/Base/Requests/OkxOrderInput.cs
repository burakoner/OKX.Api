namespace OKX.Api.Base;

internal static class OkxOrderInput
{
    internal static void RequireTarget(long? orderId, string? clientOrderId)
    {
        if (orderId is null && clientOrderId is null)
            throw new ArgumentException("Supply an order ID or client order ID.");
        if (orderId is <= 0)
            throw new ArgumentOutOfRangeException(nameof(orderId), "Order ID must be positive.");
        if (clientOrderId != null && string.IsNullOrWhiteSpace(clientOrderId))
            throw new ArgumentException("Omit unused identifiers instead of sending blank values.", nameof(clientOrderId));
    }

    internal static void RequirePositive(decimal quantity, string name)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(name, "Quantity must be greater than zero.");
    }

    // Validate the wire text without converting, rounding or limiting its decimal precision.
    internal static void ValidateQuantity(string? quantity, string name)
    {
        if (quantity is null) return;
        var nonzero = false;
        var point = false;
        for (var i = 0; i < quantity.Length; i++)
        {
            var c = quantity[i];
            if (c == '.' && !point && i > 0 && i < quantity.Length - 1) point = true;
            else if (c is >= '0' and <= '9') nonzero |= c != '0';
            else throw new ArgumentException("Use a positive decimal quantity with '.' as the decimal separator.", name);
        }
        if (!nonzero) throw new ArgumentException("Quantity must be greater than zero.", name);
    }
}
