namespace OKX.Api.Grid;

/// <summary>One Grid stop. Specify exactly the stop mode for the selected product.</summary>
public record OkxGridOrderStopRequest
{
    /// <summary>Grid strategy ID.</summary>
    public long AlgoOrderId { get; set; }

    /// <summary>Instrument ID.</summary>
    public string InstrumentId { get; set; } = string.Empty;

    /// <summary>Spot or contract grid.</summary>
    public OkxGridAlgoOrderType AlgoOrderType { get; set; }

    /// <summary>Sell or keep the base currency for a spot grid.</summary>
    public OkxGridSpotAlgoStopType? SpotAlgoStopType { get; set; }

    /// <summary>Close or keep the positions for a contract grid.</summary>
    public OkxGridContractAlgoStopType? ContractAlgoStopType { get; set; }
}
