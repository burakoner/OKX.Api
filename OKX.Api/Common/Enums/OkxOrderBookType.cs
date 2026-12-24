namespace OKX.Api.Common;

/// <summary>
/// OKX Order Book Type
/// </summary>
public enum OkxOrderBookType : byte
{
    /// <summary>
    /// OrderBook
    /// </summary>
    [Map("books")]
    OrderBook = 1,

    /// <summary>
    /// OrderBook_5
    /// </summary>
    [Map("books5")]
    OrderBook_5 = 2,

    /// <summary>
    /// OrderBook_50_l2_TBT
    /// </summary>
    [Map("books50-l2-tbt")]
    OrderBook_50_l2_TBT = 3,

    /// <summary>
    /// OrderBook_l2_TBT
    /// </summary>
    [Map("books-l2-tbt")]
    OrderBook_l2_TBT = 4,

    /// <summary>
    /// BBO_TBT
    /// </summary>
    [Map("bbo-tbt")]
    BBO_TBT = 5,

    /// <summary>
    /// Deprecated Enhanced Liquidity Program order book. Use <see cref="OrderBook_RPI"/>.
    /// </summary>
    [Obsolete("OKX retired books-elp. Select OrderBook_RPI or BBO_RPI_TBT explicitly.")]
    [Map("books-elp")]
    OrderBook_ELP = 6,

    /// <summary>
    /// Consolidated organic and Retail Price Improvement order book.
    /// </summary>
    [Map("books-rpi")]
    OrderBook_RPI = 7,

    /// <summary>Best RPI bid and ask, including hidden orders. Public one-level snapshots every 10 ms on change.</summary>
    [Map("bbo-rpi-tbt")]
    BBO_RPI_TBT = 8
}
