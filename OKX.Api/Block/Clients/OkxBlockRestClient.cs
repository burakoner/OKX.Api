namespace OKX.Api.Block;

/// <summary>
/// OKX Rest Api Block Trading Client
/// </summary>
public partial class OkxBlockRestClient(OkxRestApiClient root) : OkxBaseRestClient(root)
{
    /// <summary>
    /// Retrieves the list of counterparties that the user is permitted to trade with.
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxBlockCounterparty>>> GetCounterpartiesAsync(CancellationToken ct = default)
    {
        return ProcessListRequestAsync<OkxBlockCounterparty>(GetUri("api/v5/rfq/counterparties"), HttpMethod.Get, ct, signed: true);
    }

    /// <summary>
    /// Creates a new RFQ
    /// </summary>
    /// <param name="counterparties">The trader code(s) of the counterparties who receive the RFQ. Can be found via /api/v5/rfq/counterparties/</param>
    /// <param name="legs">An Array of objects containing each leg of the RFQ. Maximum 15 legs can be placed per request</param>
    /// <param name="clientRfqId">Client-supplied RFQ ID. A combination of case-sensitive alpha-numeric, all numbers, or all letters of up to 32 characters.</param>
    /// <param name="anonymous">Submit RFQ on a disclosed or anonymous basis. Valid values are true or false.
    /// If not specified, the default value is false.
    /// When anonymous = true, the taker’s identify is not disclosed to maker even after trade execution.</param>
    /// <param name="allowPartialExecution">Whether the RFQ can be partially filled provided that the shape of legs stays the same. Valid values are true or false. false by default.</param>
    /// <param name="accountAllocations">Account level allocation of the RFQ</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxBlockRfq>> CreateRfqAsync(
        IEnumerable<string> counterparties,
        IEnumerable<OkxBlockLegRequest> legs,
        string? clientRfqId = null,
        bool anonymous = false,
        bool allowPartialExecution = false,
        IEnumerable<OkxBlockAllocationRequest>? accountAllocations = null,
        CancellationToken ct = default)
        => CreateRfqAsync(counterparties, legs, clientRfqId, anonymous, allowPartialExecution, accountAllocations, null, ct);

    /// <summary>
    /// Creates a new RFQ
    /// </summary>
    /// <param name="counterparties">The trader code(s) of the counterparties who receive the RFQ. Can be found via /api/v5/rfq/counterparties/</param>
    /// <param name="legs">An Array of objects containing each leg of the RFQ. Maximum 15 legs can be placed per request</param>
    /// <param name="clientRfqId">Client-supplied RFQ ID. A combination of case-sensitive alpha-numeric, all numbers, or all letters of up to 32 characters.</param>
    /// <param name="anonymous">Submit RFQ on a disclosed or anonymous basis. Valid values are true or false.
    /// If not specified, the default value is false.
    /// When anonymous = true, the taker’s identify is not disclosed to maker even after trade execution.</param>
    /// <param name="allowPartialExecution">Whether the RFQ can be partially filled provided that the shape of legs stays the same. Valid values are true or false. false by default.</param>
    /// <param name="accountAllocations">Account level allocation of the RFQ</param>
    /// <param name="tag">RFQ tag. When omitted, the wrapper broker tag is used.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxBlockRfq>> CreateRfqAsync(
        IEnumerable<string> counterparties,
        IEnumerable<OkxBlockLegRequest> legs,
        string? clientRfqId,
        bool anonymous,
        bool allowPartialExecution,
        IEnumerable<OkxBlockAllocationRequest>? accountAllocations,
        string? tag,
        CancellationToken ct = default)
    {
        if (ct.IsCancellationRequested) return Task.FromResult(new RestCallResult<OkxBlockRfq>(new CancellationRequestedError()));
        var parameters = CreateRfqRequestParameters(counterparties, legs, clientRfqId, anonymous, allowPartialExecution, accountAllocations, tag);

        return SendBlockAsync<OkxBlockRfq>("create-rfq", parameters, ct, row => RfqMatches(row, parameters, clientRfqId));
    }

    /// <summary>
    /// Cancel an existing active RFQ that you have created previously.
    /// </summary>
    /// <param name="rfqId">RFQ ID created .</param>
    /// <param name="clientRfqId">Client-supplied RFQ ID. A combination of case-sensitive alpha-numeric, all numbers, or all letters of up to 32 characters.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxBlockCancelRfqResponse>> CancelRfqAsync(
        string? rfqId = null,
        string? clientRfqId = null,
        CancellationToken ct = default)
        => CancelOneAsync<OkxBlockCancelRfqResponse>("cancel-rfq", rfqId, clientRfqId, ct);

    /// <summary>
    /// Cancel one or multiple active RFQ(s) in a single batch. Maximum 100 RFQ orders can be canceled per request.
    /// </summary>
    /// <param name="rfqIds">RFQ IDs .</param>
    /// <param name="clientRfqIds">Client-supplied RFQ IDs.
    /// Either rfqIds or clRfqIds is required.
    /// If both attributes are sent, rfqIds will be used as primary identifier.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxBlockCancelRfqResponse>>> CancelRfqsAsync(
        IEnumerable<string>? rfqIds = null,
        IEnumerable<string>? clientRfqIds = null,
        CancellationToken ct = default)
        => CancelAsync<OkxBlockCancelRfqResponse>("cancel-batch-rfqs", true, rfqIds, clientRfqIds, ct);

    /// <summary>
    /// Cancels all active RFQs.
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxTimestamp>> CancelAllRfqsAsync(CancellationToken ct = default)
    {
        return SendTimestampAsync("cancel-all-rfqs", ct);
    }

    /// <summary>
    /// Execute a quote as the RFQ creator. Check account outcomes even on failure. Never replay an uncertain fill.
    /// Group fills must match the reported size and comparable fee totals for each instrument.
    /// </summary>
    /// <param name="rfqId">RFQ ID.</param>
    /// <param name="quoteId">Quote ID.</param>
    /// <param name="legs">An Array of objects containing the execution size of each leg of the RFQ.
    /// Keep the RFQ leg ratio. Group RFQs require full sizes.
    /// *Note: tgtCcy and side of each leg will be same as ones in the RFQ. px will be the same as the ones in the Quote.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns>One trade on confirmation. Inspect any returned account allocations even on failure.</returns>
    public async Task<RestCallResult<List<OkxBlockTrade>>> ExecuteQuoteAsync(
        string rfqId,
        string quoteId,
        IEnumerable<OkxBlockLegSize>? legs = null,
        CancellationToken ct = default)
    {
        if (ct.IsCancellationRequested) return new(new CancellationRequestedError());
        RequireId(rfqId, nameof(rfqId));
        RequireId(quoteId, nameof(quoteId));
        var parameters = new ParameterCollection
        {
            { "rfqId", rfqId },
            { "quoteId", quoteId },
        };
        var requested = legs?.Take(16).Select(leg =>
        {
            if (leg is null || string.IsNullOrWhiteSpace(leg.InstrumentId) || string.IsNullOrEmpty(leg.Size))
                throw new ArgumentException("Supply an instrument and execution size for every leg.", nameof(legs));
            OkxOrderInput.ValidateQuantity(leg.Size, nameof(leg.Size));
            return leg with { };
        }).ToArray();
        if (requested?.Length is 0 or > 15) throw new ArgumentException("Supply 1–15 execution legs or omit them.", nameof(legs));
        if (requested != null) parameters.Add("legs", requested);
        var result = await SendBlockAsync<OkxBlockTrade>("execute-quote", parameters, ct,
            row => ExecutionMatches(row, rfqId, quoteId, requested)).ConfigureAwait(false);
        if (result.Data != null) result.Data.IsSuccessful = result.Success;
        return result.As<List<OkxBlockTrade>>(result.Data is null ? [] : [result.Data]);
    }

    /// <summary>
    /// Retrieve the products which makers want to quote and receive RFQs for, and the corresponding price and size limit.
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxBlockQuoteProduct>>> GetQuoteProductsAsync(CancellationToken ct = default)
    {
        return ProcessListRequestAsync<OkxBlockQuoteProduct>(GetUri("api/v5/rfq/maker-instrument-settings"), HttpMethod.Get, ct, signed: true);
    }

    /// <summary>
    /// Customize the products which makers want to quote and receive RFQs for, and the corresponding price and size limit.
    /// </summary>
    /// <param name="products">Products request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<bool?>> SetQuoteProductsAsync(
        IEnumerable<OkxBlockQuoteProductRequest> products,
        CancellationToken ct = default)
    {
        if (products is null) throw new ArgumentNullException(nameof(products));
        var parameters = new ParameterCollection();
        // ApiSharp serializes the body more than once. Resolve the source once, after rate limiting.
        parameters.SetBody(BodyArray(products, CaptureProduct, nameof(products)));

        var result = await SendBlockAsync<OkxBooleanResponse>("maker-instrument-settings", parameters, ct,
            row => row["result"] is JValue { Value: true }).ConfigureAwait(false);
        return result.As(result.Data?.Result);
    }

    /// <summary>
    /// Reset the MMP status to be inactive.
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxTimestamp>> ResetMmpAsync(CancellationToken ct = default)
    {
        return SendTimestampAsync("mmp-reset", ct);
    }

    /// <summary>
    /// This endpoint is used to set MMP configure and only applicable to block trading makers
    /// </summary>
    /// <param name="timeInterval">Time window (ms). MMP interval where monitoring is done.
    /// "0" means disable MMP. Maximum time interval is 600,000.</param>
    /// <param name="frozenInterval">Frozen period (ms).
    /// "0" means the trade will remain frozen until you request "Reset MMP Status" to unfrozen.</param>
    /// <param name="countLimit">Limit in number of execution attempts.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxBlockMmp>> SetMmpAsync(int timeInterval, int frozenInterval, int countLimit, CancellationToken ct = default)
    {
        if (timeInterval is < 0 or > 600000) throw new ArgumentOutOfRangeException(nameof(timeInterval));
        if (frozenInterval < 0) throw new ArgumentOutOfRangeException(nameof(frozenInterval));
        if (countLimit < 0) throw new ArgumentOutOfRangeException(nameof(countLimit));
        var parameters = new ParameterCollection
        {
            { "timeInterval", timeInterval.ToOkxString() },
            { "frozenInterval", frozenInterval.ToOkxString() },
            { "countLimit", countLimit.ToOkxString() },
        };

        return SendBlockAsync<OkxBlockMmp>("mmp-config", parameters, ct, row =>
            Matches(row["timeInterval"], timeInterval.ToOkxString()) &&
            Matches(row["frozenInterval"], frozenInterval.ToOkxString()) &&
            Matches(row["countLimit"], countLimit.ToOkxString()));
    }

    /// <summary>
    /// This endpoint is used to get MMP configure information and only applicable to block trading market makers
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxBlockMmpConfiguration>> GetMmpAsync(CancellationToken ct = default)
    {
        return ProcessOneRequestAsync<OkxBlockMmpConfiguration>(GetUri("api/v5/rfq/mmp-config"), HttpMethod.Get, ct, signed: true);
    }

    /// <summary>
    /// Quote the entire RFQ. This replaces the existing active quote for that RFQ; two-sided quoting is not supported.
    /// </summary>
    /// <param name="rfqId">RFQ ID .</param>
    /// <param name="quoteSide">The trading direction of the Quote. Its value can be buy or sell. For example, if quoteSide is buy, all the legs are executed in their leg sides; otherwise, all the legs are executed in the opposite of their leg sides.</param>
    /// <param name="legs">The legs of the Quote.</param>
    /// <param name="clientQuoteId">Client-supplied Quote ID. A combination of case-sensitive alphanumerics, all numbers, or all letters of up to 32 characters.</param>
    /// <param name="anonymous">Submit Quote on a disclosed or anonymous basis. Valid value is true or false. false by default.</param>
    /// <param name="expiresIn">Seconds that a quote expires in. Must be an integer between 10-120. Default is 60.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxBlockQuote>> CreateQuoteAsync(
        string rfqId,
        OkxTradeOrderSide quoteSide,
        IEnumerable<OkxBlockLegQuote> legs,
        string? clientQuoteId = null,
        bool anonymous = false,
        int? expiresIn = null,
        CancellationToken ct = default)
        => CreateQuoteAsync(rfqId, quoteSide, legs, clientQuoteId, anonymous, expiresIn, null, ct);

    /// <summary>
    /// Quote the entire RFQ. This replaces the existing active quote for that RFQ; two-sided quoting is not supported.
    /// </summary>
    /// <param name="rfqId">RFQ ID .</param>
    /// <param name="quoteSide">The trading direction of the Quote. Its value can be buy or sell. For example, if quoteSide is buy, all the legs are executed in their leg sides; otherwise, all the legs are executed in the opposite of their leg sides.</param>
    /// <param name="legs">The legs of the Quote.</param>
    /// <param name="clientQuoteId">Client-supplied Quote ID. A combination of case-sensitive alphanumerics, all numbers, or all letters of up to 32 characters.</param>
    /// <param name="anonymous">Submit Quote on a disclosed or anonymous basis. Valid value is true or false. false by default.</param>
    /// <param name="expiresIn">Seconds that a quote expires in. Must be an integer between 10-120. Default is 60.</param>
    /// <param name="tag">Quote tag. When omitted, the wrapper broker tag is used.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxBlockQuote>> CreateQuoteAsync(
        string rfqId,
        OkxTradeOrderSide quoteSide,
        IEnumerable<OkxBlockLegQuote> legs,
        string? clientQuoteId,
        bool anonymous,
        int? expiresIn,
        string? tag,
        CancellationToken ct = default)
    {
        if (ct.IsCancellationRequested) return Task.FromResult(new RestCallResult<OkxBlockQuote>(new CancellationRequestedError()));
        var parameters = CreateQuoteRequestParameters(rfqId, quoteSide, legs, clientQuoteId, anonymous, expiresIn, tag);

        return SendBlockAsync<OkxBlockQuote>("create-quote", parameters, ct,
            row => Created(row, clientQuoteId, rfqId) && Matches(row["quoteSide"], MapConverter.GetString(quoteSide)) &&
                MatchLegs(row, (List<OkxBlockLegQuote>)parameters["legs"], (leg, actual) =>
                    Matches(actual["instId"], leg.InstrumentId) && Matches(actual["side"], MapConverter.GetString(leg.Side)) &&
                    SameNumber(actual["px"], leg.Price) && SameNumber(actual["sz"], leg.Size)));
    }

    /// <summary>
    /// Cancel an active quote. Wait for creation first: replacing a quote can cause error 70400 on the old ID.
    /// </summary>
    /// <param name="quoteId">Quote ID.</param>
    /// <param name="clientQuoteId">Client-supplied Quote ID. Either quoteId or clQuoteId is required. If both clQuoteId and quoteId are passed, quoteId will be treated as primary identifier.</param>
    /// <param name="rfqId">RFQ ID.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxBlockCancelQuoteResponse>> CancelQuoteAsync(
        string? quoteId = null,
        string? clientQuoteId = null,
        string? rfqId = null,
        CancellationToken ct = default)
        => CancelOneAsync<OkxBlockCancelQuoteResponse>("cancel-quote", quoteId, clientQuoteId, ct, rfqId);

    /// <summary>
    /// Cancel one or multiple active Quote(s) in a single batch. Maximum 100 quote orders can be canceled per request.
    /// </summary>
    /// <param name="quoteIds">Quote IDs .</param>
    /// <param name="clientQuoteIds">Client-supplied Quote IDs. Either quoteIds or clQuoteIds is required.If both attributes are sent, quoteIds will be used as primary identifier.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxBlockCancelQuoteResponse>>> CancelQuotesAsync(
        IEnumerable<string>? quoteIds = null,
        IEnumerable<string>? clientQuoteIds = null,
        CancellationToken ct = default)
        => CancelAsync<OkxBlockCancelQuoteResponse>("cancel-batch-quotes", true, quoteIds, clientQuoteIds, ct);

    /// <summary>
    /// Cancels all active Quotes.
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxTimestamp>> CancelAllQuotesAsync(CancellationToken ct = default)
    {
        return SendTimestampAsync("cancel-all-quotes", ct);
    }

    /// <summary>
    /// Cancel all quotes after the countdown timeout.
    /// </summary>
    /// <param name="timeout">The countdown for quotes cancellation, with second as the unit.
    /// Range of value can be 0, [10, 120].
    /// Setting timeOut to 0 disables Cancel All After.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxCancelAllAfter>> CancelAllQuotesAfterAsync(int timeout, CancellationToken ct = default)
    {
        if (timeout != 0 && (timeout < 10 || timeout > 120)) throw new ArgumentOutOfRangeException(nameof(timeout));
        var parameters = new ParameterCollection
        {
            { "timeOut", timeout.ToOkxString() },
        };

        return SendBlockAsync<OkxCancelAllAfter>("cancel-all-after", parameters, ct, row => CountdownMatches(row, timeout));
    }

    /// <summary>
    /// Retrieves details of RFQs that the user is a counterparty to (either as the creator or the receiver of the RFQ).
    /// </summary>
    /// <param name="rfqId">RFQ ID .</param>
    /// <param name="clientRfqId">Client-supplied RFQ ID. If both clRfqId and rfqId are passed, rfqId will be treated as primary identifier</param>
    /// <param name="state">The status of the RFQ. filled means it was executed against the maker's quote. traded_away only applies to makers and means it was filled against another maker's quote.</param>
    /// <param name="beginId">Start rfq id the request to begin with. Pagination of data to return records newer than the requested rfqId, not including beginId</param>
    /// <param name="endId">End rfq id the request to end with. Pagination of data to return records earlier than the requested rfqId, not including endId</param>
    /// <param name="limit">Number of results per request. The maximum is 100 which is also the default value.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxBlockRfq>>> GetRfqsAsync(
        string? rfqId = null,
        string? clientRfqId = null,
        OkxBlockState? state = null,
        string? beginId = null,
        string? endId = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        limit.ValidateIntBetween(nameof(limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddOptional("rfqId", rfqId);
        parameters.AddOptional("clRfqId", clientRfqId);
        parameters.AddOptionalEnum("state", state);
        parameters.AddOptional("beginId", beginId);
        parameters.AddOptional("endId", endId);
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxBlockRfq>(GetUri("api/v5/rfq/rfqs"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve all Quotes that the user is a counterparty to (either as the creator or the receiver).
    /// </summary>
    /// <param name="rfqId">RFQ ID .</param>
    /// <param name="clientRfqId">Client-supplied RFQ ID. If both clRfqId and rfqId are passed, rfqId will be be treated as primary identifier.</param>
    /// <param name="quoteId">Quote ID</param>
    /// <param name="clientQuoteId">Client-supplied Quote ID. If both clQuoteId and quoteId are passed, quoteId will be treated as primary identifier</param>
    /// <param name="state">The status of the quote. Valid values can be active canceled pending_fill filled expired or failed.</param>
    /// <param name="beginId">Start quote id the request to begin with. Pagination of data to return records newer than the requested quoteId, not including beginId</param>
    /// <param name="endId">End quote id the request to end with. Pagination of data to return records earlier than the requested quoteId, not including endId</param>
    /// <param name="limit">Number of results per request. The maximum is 100 which is also the default value.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxBlockQuote>>> GetQuotesAsync(
        string? rfqId = null,
        string? clientRfqId = null,
        string? quoteId = null,
        string? clientQuoteId = null,
        OkxBlockState? state = null,
        string? beginId = null,
        string? endId = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        limit.ValidateIntBetween(nameof(limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddOptional("rfqId", rfqId);
        parameters.AddOptional("clRfqId", clientRfqId);
        parameters.AddOptional("quoteId", quoteId);
        parameters.AddOptional("clQuoteId", clientQuoteId);
        parameters.AddOptionalEnum("state", state);
        parameters.AddOptional("beginId", beginId);
        parameters.AddOptional("endId", endId);
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxBlockQuote>(GetUri("api/v5/rfq/quotes"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieves the executed trades that the user is a counterparty to (either as the creator or the receiver).
    /// </summary>
    /// <param name="rfqId">RFQ ID .</param>
    /// <param name="clientRfqId">Client-supplied RFQ ID. If both clRfqId and rfqId are passed, rfqId will be treated as primary identifier</param>
    /// <param name="quoteId">Quote ID</param>
    /// <param name="clientQuoteId">Client-supplied Quote ID. If both clQuoteId and quoteId are passed, quoteId will be treated as primary identifier</param>
    /// <param name="blockTradeId">Block trade ID</param>
    /// <param name="isSuccessful">Whether the trade is filled successfully. true: the default value. false.</param>
    /// <param name="beginId">The starting rfq id the request to begin with. Pagination of data to return records newer than the requested blockTdId, not including beginId.</param>
    /// <param name="endId">The last rfq id the request to end withPagination of data to return records earlier than the requested blockTdId, not including endId.</param>
    /// <param name="beginTimestamp">Filter trade execution time with a begin timestamp (UTC timezone). Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="endTimestamp">	Filter trade execution time with an end timestamp (UTC timezone). Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100 which is also the default value.
    /// If the number of trades in the requested range is bigger than 100, the latest 100 trades in the range will be returned.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxBlockTrade>>> GetTradesAsync(
        string? rfqId = null,
        string? clientRfqId = null,
        string? quoteId = null,
        string? clientQuoteId = null,
        string? blockTradeId = null,
        bool? isSuccessful = null,
        string? beginId = null,
        string? endId = null,
        long? beginTimestamp = null,
        long? endTimestamp = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        limit.ValidateIntBetween(nameof(limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddOptional("rfqId", rfqId);
        parameters.AddOptional("clRfqId", clientRfqId);
        parameters.AddOptional("quoteId", quoteId);
        parameters.AddOptional("clQuoteId", clientQuoteId);
        parameters.AddOptional("blockTdId", blockTradeId);
        parameters.AddOptional("isSuccessful", isSuccessful);
        parameters.AddOptional("beginId", beginId);
        parameters.AddOptional("endId", endId);
        parameters.AddOptional("beginTs", beginTimestamp?.ToOkxString());
        parameters.AddOptional("endTs", endTimestamp?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxBlockTrade>(GetUri("api/v5/rfq/trades"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Get block tickers
    /// Retrieve the latest block trading volume in the last 24 hours.
    /// Rate Limit: 20 requests per 2 seconds
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentFamily">Instrument Family</param>
    /// <param name="underlying">Underlying</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxBlockTicker>>> GetTickersAsync(OkxInstrumentType instrumentType, string? instrumentFamily = null, string? underlying = null, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddEnum("instType", instrumentType);
        parameters.AddOptional("uly", underlying);
        parameters.AddOptional("instFamily", instrumentFamily);

        return ProcessListRequestAsync<OkxBlockTicker>(GetUri("api/v5/market/block-tickers"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// Get block ticker
    /// Retrieve the latest block trading volume in the last 24 hours.
    /// Rate Limit: 20 requests per 2 seconds
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxBlockTicker>> GetTickerAsync(string instrumentId, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "instId", instrumentId },
        };

        return ProcessOneRequestAsync<OkxBlockTicker>(GetUri("api/v5/market/block-ticker"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieves the executed block trades.
    /// </summary>
    /// <param name="beginId">The starting blockTdId the request to begin with. Pagination of data to return records newer than the requested blockTdId, not including beginId.</param>
    /// <param name="endId">The last blockTdId the request to end with. Pagination of data to return records earlier than the requested blockTdId, not including endId.</param>
    /// <param name="limit">Number of results per request. The maximum is 100 which is also the default value.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxBlockPublicExecutedTrade>>> GetPublicExecutedTradesAsync(
        string? beginId = null,
        string? endId = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        limit.ValidateIntBetween(nameof(limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddOptional("beginId", beginId);
        parameters.AddOptional("endId", endId);
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxBlockPublicExecutedTrade>(GetUri("api/v5/rfq/public-trades"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// Get block trades
    /// Retrieve the recent block trading transactions of an instrument. Descending order by tradeId.
    /// Rate Limit: 20 requests per 2 seconds
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxBlockPublicRecentTrade>>> GetPublicRecentTradesAsync(string instrumentId, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "instId", instrumentId },
        };

        return ProcessListRequestAsync<OkxBlockPublicRecentTrade>(GetUri("api/v5/market/block-trades"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    private static ParameterCollection CreateRfqRequestParameters(
        IEnumerable<string> counterparties,
        IEnumerable<OkxBlockLegRequest> legs,
        string? clientRfqId,
        bool anonymous,
        bool allowPartialExecution,
        IEnumerable<OkxBlockAllocationRequest>? accountAllocations,
        string? tag)
    {
        if (clientRfqId != null) ValidateLabel(clientRfqId, 32, nameof(clientRfqId));
        if (tag != null) ValidateLabel(tag, 16, nameof(tag));
        var captured = legs.Take(16).Select(leg =>
        {
            if (leg is null) throw new ArgumentException("A leg is required.", nameof(legs));
            CheckLeg(leg.InstrumentId, leg.Size, leg.Side, leg.TargetCurrency);
            if (!string.IsNullOrEmpty(leg.LimitPrice)) OkxOrderInput.ValidateQuantity(leg.LimitPrice, nameof(leg.LimitPrice));
            return leg with { };
        }).ToArray();
        if (captured.Length is < 1 or > 15) throw new ArgumentException("Supply 1–15 RFQ legs.", nameof(legs));
        if (captured.Any(l => string.IsNullOrEmpty(l.LimitPrice)) && captured.Any(l => !string.IsNullOrEmpty(l.LimitPrice)))
            throw new ArgumentException("Supply limit prices on all legs for automatic execution, or none.", nameof(legs));

        var parameters = new ParameterCollection
        {
            { "counterparties", BodyArray(counterparties, requiredField: nameof(counterparties)) },
            { "legs", captured },
            { "anonymous", anonymous },
            { "allowPartialExecution", allowPartialExecution },
        };
        parameters.AddOptional("clRfqId", clientRfqId);
        parameters.AddOptional("tag", tag ?? OkxConstants.BrokerId);
        if (accountAllocations != null) parameters.Add("acctAlloc", CaptureAllocations(accountAllocations, captured));
        return parameters;
    }

    private static ParameterCollection CreateQuoteRequestParameters(
        string rfqId,
        OkxTradeOrderSide quoteSide,
        IEnumerable<OkxBlockLegQuote> legs,
        string? clientQuoteId,
        bool anonymous,
        int? expiresIn,
        string? tag)
    {
        RequireId(rfqId, nameof(rfqId));
        if (clientQuoteId != null) ValidateLabel(clientQuoteId, 32, nameof(clientQuoteId));
        if (tag != null) ValidateLabel(tag, 16, nameof(tag));
        if (expiresIn is < 10 or > 120) throw new ArgumentOutOfRangeException(nameof(expiresIn));
        if (quoteSide is not (OkxTradeOrderSide.Buy or OkxTradeOrderSide.Sell))
            throw new ArgumentOutOfRangeException(nameof(quoteSide));
        var parameters = new ParameterCollection
        {
            { "rfqId", rfqId },
            { "legs", BodyArray(legs, leg =>
                {
                    CheckLeg(leg.InstrumentId, leg.Size, leg.Side, leg.TargetCurrency);
                    if (leg.Price is null) throw new ArgumentNullException(nameof(leg.Price));
                    OkxOrderInput.ValidateQuantity(leg.Price, nameof(leg.Price));
                    return leg with { };
                }, nameof(legs), maximum: 15)() },
            { "anonymous", anonymous },
        };
        parameters.AddEnum("quoteSide", quoteSide);
        parameters.AddOptional("clQuoteId", clientQuoteId);
        parameters.AddOptional("expiresIn", expiresIn?.ToOkxString());
        parameters.AddOptional("tag", tag ?? OkxConstants.BrokerId);
        return parameters;
    }
}
