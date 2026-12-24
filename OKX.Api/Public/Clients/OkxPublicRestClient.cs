using System;
using System.Data;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace OKX.Api.Public;

/// <summary>
/// OKX Rest Api Public Data &amp; Market Data Client
/// </summary>
public class OkxPublicRestClient(OkxRestApiClient root) : OkxBaseRestClient(root)
{
    /// <summary>Retrieve underlying stock events by ticker or instrument. Check DataStatus for partial data and NextAfter for pagination.</summary>
    public Task<RestCallResult<OkxPublicCorporateActions>> GetCorporateActionsAsync(
        string? ticker = null, string? instrumentId = null, int? limit = null,
        string? after = null, string? before = null, CancellationToken ct = default)
    {
        if (ticker != null && instrumentId != null) throw new ArgumentException("Ticker and instrument ID are mutually exclusive.");
        if (ticker != null && string.IsNullOrWhiteSpace(ticker)) throw new ArgumentException("Invalid ticker.", nameof(ticker));
        if (instrumentId != null && string.IsNullOrWhiteSpace(instrumentId)) throw new ArgumentException("Invalid instrument ID.", nameof(instrumentId));
        limit?.ValidateIntBetween(nameof(limit), 1, 100);
        var query = new ParameterCollection();
        query.AddOptional("ticker", ticker);
        query.AddOptional("instId", instrumentId);
        query.AddOptional("limit", limit?.ToOkxString());
        query.AddOptional("after", after);
        query.AddOptional("before", before);
        return ProcessOneRequestAsync<OkxPublicCorporateActions>(GetUri("api/v5/public/corporate-actions"), HttpMethod.Get, ct,
            signed: false, queryParameters: query);
    }

    #region Market Data Methods
    /// <summary>
    /// Retrieve the latest price snapshot, best bid/ask price, and trading volume in the last 24 hours.
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentFamily">Instrument Family</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicTicker>>> GetTickersAsync(
        OkxInstrumentType instrumentType,
        string? instrumentFamily = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddEnum("instType", instrumentType);
        parameters.AddOptional("instFamily", instrumentFamily);

        return ProcessListRequestAsync<OkxPublicTicker>(GetUri("api/v5/market/tickers"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve the latest price snapshot, best bid/ask price, and trading volume in the last 24 hours.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxPublicTicker>> GetTickerAsync(string instrumentId, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "instId", instrumentId },
        };

        return ProcessOneRequestAsync<OkxPublicTicker>(GetUri("api/v5/market/ticker"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve a instrument is order book.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="depth">Order book depth per side. Maximum 400, e.g. 400 bids + 400 asks. Default returns to 1 depth data</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<OkxPublicOrderBook>> GetOrderBookAsync(string instrumentId, int? depth = null, CancellationToken ct = default)
    {
        depth?.ValidateIntBetween(nameof(depth), 1, 400);
        var parameters = new ParameterCollection
        {
            { "instId", instrumentId},
        };
        parameters.AddOptional("depth", depth?.ToOkxString());

        var result = await ProcessOneRequestAsync<OkxPublicOrderBook>(GetUri("api/v5/market/books"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
        if (!result.Success) return result;

        result.Data.InstrumentId = instrumentId;
        return result;
    }

    /// <summary>
    /// Retrieve the consolidated organic and currently tradeable Retail Price Improvement (RPI) order book.
    /// The server-side data is refreshed every 200 milliseconds and the endpoint returns the latest cached data.
    /// Hidden/non-tradeable RPI is excluded by OKX. If RPI tradeability is unavailable, every row's total and
    /// non-RPI quantities are equal (fail closed). This feed does not expose hidden RPI orders.
    /// </summary>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT-SWAP</param>
    /// <param name="depth">Order book depth per side. Maximum 400. The default is 1.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<OkxPublicOrderBook>> GetRpiOrderBookAsync(string instrumentId, int? depth = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(instrumentId))
            throw new ArgumentException("Instrument ID is required.", nameof(instrumentId));

        depth?.ValidateIntBetween(nameof(depth), 1, 400);
        var parameters = new ParameterCollection
        {
            { "instId", instrumentId },
        };
        parameters.AddOptional("sz", depth?.ToOkxString());

        var result = await ProcessOneRequestAsync<OkxPublicOrderBook>(GetUri("api/v5/market/books-rpi"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
        if (!result.Success) return result;

        result.Data.InstrumentId = instrumentId;
        return result;
    }

    /// <summary>
    /// Retrieve order book of the instrument.
    /// </summary>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT</param>
    /// <param name="depth">Order book depth per side. Maximum 5000, e.g. 5000 bids + 5000 asks. Default returns to 1 depth data.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<OkxPublicOrderBook>> GetOrderBookFullAsync(string instrumentId, int? depth = null, CancellationToken ct = default)
    {
        depth?.ValidateIntBetween(nameof(depth), 1, 5000);
        var parameters = new ParameterCollection
        {
            { "instId", instrumentId},
        };
        parameters.AddOptional("depth", depth?.ToOkxString());

        var result = await ProcessOneRequestAsync<OkxPublicOrderBook>(GetUri("api/v5/market/books-full"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
        if (!result.Success) return result;

        result.Data.InstrumentId = instrumentId;
        return result;
    }

    /// <summary>
    /// Retrieve the candlestick charts. This endpoint can retrieve the latest 1,440 data entries. Charts are returned in groups based on the requested bar.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="period">Bar size, the default is 1m
    /// e.g. [1s/1m/3m/5m/15m/30m/1H/2H/4H]
    /// Hong Kong time opening price k-line: [6H/12H/1D/2D/3D/1W/1M/3M]
    /// UTC time opening price k-line: [6Hutc/12Hutc/1Dutc/2Dutc/3Dutc/1Wutc/1Mutc/3Mutc]</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 300; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicCandlestick>>> GetCandlesticksAsync(
        string instrumentId,
        OkxPeriod period,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        return GetCandlesticksAsync(new OkxPublicCandlestickRequest
        {
            InstrumentId = instrumentId,
            Period = MapConverter.GetString(period)!,
            After = after,
            Before = before,
            Limit = limit
        }, ct);
    }

    /// <summary>
    /// Retrieve the candlestick charts. This endpoint can retrieve the latest 1,440 data entries. Charts are returned in groups based on the requested bar.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="period">Bar size, the default is 1m
    /// e.g. [1s/1m/3m/5m/15m/30m/1H/2H/4H]
    /// Hong Kong time opening price k-line: [6H/12H/1D/2D/3D/1W/1M/3M]
    /// UTC time opening price k-line: [6Hutc/12Hutc/1Dutc/2Dutc/3Dutc/1Wutc/1Mutc/3Mutc]</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 300; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<List<OkxPublicCandlestick>>> GetCandlesticksAsync(
        string instrumentId,
        string period,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
        => await GetCandlesticksAsync(new OkxPublicCandlestickRequest
        {
            InstrumentId = instrumentId,
            Period = period,
            After = after,
            Before = before,
            Limit = limit
        }, ct).ConfigureAwait(false);

    /// <summary>
    /// Retrieve the candlestick charts. This endpoint can retrieve the latest 1,440 data entries. Charts are returned in groups based on the requested bar.
    /// </summary>
    public async Task<RestCallResult<List<OkxPublicCandlestick>>> GetCandlesticksAsync(OkxPublicCandlestickRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        if (string.IsNullOrWhiteSpace(request.InstrumentId))
            throw new ArgumentException("Instrument ID is required.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.Period))
            throw new ArgumentException("Period is required.", nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 300);
        var parameters = new ParameterCollection
        {
            { "instId", request.InstrumentId! },
            { "bar", request.Period! },
        };
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        var result = await ProcessListRequestAsync<OkxPublicCandlestick>(GetUri("api/v5/market/candles"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
        if (!result.Success) return result;

        foreach (var candle in result.Data) candle.InstrumentId = request.InstrumentId!;
        return result;
    }

    /// <summary>
    /// Retrieve history candlestick charts from recent years.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="period">Bar size, the default is 1m
    /// e.g. [1s/1m/3m/5m/15m/30m/1H/2H/4H]
    /// Hong Kong time opening price k-line: [6H/12H/1D/2D/3D/1W/1M/3M]
    /// UTC time opening price k-line: [6Hutc/12Hutc/1Dutc/2Dutc/3Dutc/1Wutc/1Mutc/3Mutc]</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<List<OkxPublicCandlestick>>> GetCandlestickHistoryAsync(string instrumentId, OkxPeriod period, long? after = null, long? before = null, int limit = 100, CancellationToken ct = default)
    {
        return await GetCandlestickHistoryAsync(new OkxPublicCandlestickRequest
        {
            InstrumentId = instrumentId,
            Period = MapConverter.GetString(period)!,
            After = after,
            Before = before,
            Limit = limit
        }, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Retrieve history candlestick charts from recent years.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="period">Bar size, the default is 1m
    /// e.g. [1s/1m/3m/5m/15m/30m/1H/2H/4H]
    /// Hong Kong time opening price k-line: [6H/12H/1D/2D/3D/1W/1M/3M]
    /// UTC time opening price k-line: [6Hutc/12Hutc/1Dutc/2Dutc/3Dutc/1Wutc/1Mutc/3Mutc]</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<List<OkxPublicCandlestick>>> GetCandlestickHistoryAsync(string instrumentId, string period, long? after = null, long? before = null, int limit = 100, CancellationToken ct = default)
        => await GetCandlestickHistoryAsync(new OkxPublicCandlestickRequest
        {
            InstrumentId = instrumentId,
            Period = period,
            After = after,
            Before = before,
            Limit = limit
        }, ct).ConfigureAwait(false);

    /// <summary>
    /// Retrieve history candlestick charts from recent years.
    /// </summary>
    public async Task<RestCallResult<List<OkxPublicCandlestick>>> GetCandlestickHistoryAsync(OkxPublicCandlestickRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        if (string.IsNullOrWhiteSpace(request.InstrumentId))
            throw new ArgumentException("Instrument ID is required.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.Period))
            throw new ArgumentException("Period is required.", nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection
        {
            { "instId", request.InstrumentId! },
            { "bar", request.Period! },
        };
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        var result = await ProcessListRequestAsync<OkxPublicCandlestick>(GetUri("api/v5/market/history-candles"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
        if (!result.Success) return result;

        foreach (var candle in result.Data) candle.InstrumentId = request.InstrumentId!;
        return result;
    }

    /// <summary>
    /// Retrieve the recent transactions of an instrument.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="limit">Number of results per request. The maximum is 500; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicTrade>>> GetTradesAsync(string instrumentId, int limit = 100, CancellationToken ct = default)
    {
        limit.ValidateIntBetween(nameof(limit), 1, 500);
        var parameters = new ParameterCollection
        {
            { "instId", instrumentId },
        };
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxPublicTrade>(GetUri("api/v5/market/trades"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// Get trades history
    /// Retrieve the recent transactions of an instrument from the last 3 months with pagination.
    /// Rate Limit: 10 requests per 2 seconds
    /// </summary>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT</param>
    /// <param name="type">Pagination Type</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicTrade>>> GetTradeHistoryAsync(
        string instrumentId,
        OkxPublicTradeHistoryPaginationType? type = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetTradeHistoryAsync(new OkxPublicTradeHistoryRequest
        {
            InstrumentId = instrumentId,
            Type = type,
            After = after,
            Before = before,
            Limit = limit
        }, ct);

    /// <summary>
    /// Get trades history
    /// Retrieve the recent transactions of an instrument from the last 3 months with pagination.
    /// Rate Limit: 10 requests per 2 seconds
    /// </summary>
    public Task<RestCallResult<List<OkxPublicTrade>>> GetTradeHistoryAsync(OkxPublicTradeHistoryRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        if (string.IsNullOrWhiteSpace(request.InstrumentId))
            throw new ArgumentException("Instrument ID is required.", nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection
        {
            { "instId", request.InstrumentId! },
        };

        parameters.AddOptionalEnum("type", request.Type);
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        return ProcessListRequestAsync<OkxPublicTrade>(GetUri("api/v5/market/history-trades"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve the recent transactions of an instrument under same instFamily. The maximum is 100.
    /// </summary>
    /// <param name="instrumentFamily">Instrument family, e.g. BTC-USD. Applicable to OPTION</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicOptionTradeByInstrumentFamily>>> GetOptionTradesByInstrumentFamilyAsync(
        string instrumentFamily,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "instFamily", instrumentFamily },
        };

        return ProcessListRequestAsync<OkxPublicOptionTradeByInstrumentFamily>(GetUri("api/v5/market/option/instrument-family-trades"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// The maximum is 100.
    /// </summary>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USD-221230-4000-C, Either instId or instFamily is required. If both are passed, instId will be used.</param>
    /// <param name="instrumentFamily">Instrument family, e.g. BTC-USD</param>
    /// <param name="optionType">Option type, C: Call P: put</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicOptionTrade>>> GetOptionTradesAsync(
    string? instrumentId = null,
    string? instrumentFamily = null,
    OkxOptionType? optionType = null,
    CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptional("instId", instrumentId);
        parameters.AddOptional("instFamily", instrumentFamily);
        parameters.AddOptionalEnum("optType", optionType);

        return ProcessListRequestAsync<OkxPublicOptionTrade>(GetUri("api/v5/public/option-trades"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// The 24-hour trading volume is calculated on a rolling basis, using USD as the pricing unit.
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxPublicVolume>> Get24HourVolumeAsync(CancellationToken ct = default)
    {
        return ProcessOneRequestAsync<OkxPublicVolume>(GetUri("api/v5/market/platform-24-volume"), HttpMethod.Get, ct);
    }

    /// <summary>
    /// Retrieve call auction details.
    /// </summary>
    /// <param name="instrumentId">Instrument Id</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxPublicCallAuction>> GetCallAuctionDetailsAsync(string instrumentId, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddParameter("instId", instrumentId);

        return ProcessOneRequestAsync<OkxPublicCallAuction>(GetUri("api/v5/market/call-auction-details"), HttpMethod.Get, ct);
    }
    #endregion

    #region Public Data Methods
    /// <summary>
    /// Retrieve currencies that share the same underlying asset and can form a Delta hedge relationship.
    /// Relationships are symmetric; the response is returned as supplied by OKX without adding reverse entries.
    /// This public endpoint is limited to 20 requests per 2 seconds per IP.
    /// </summary>
    /// <param name="currency">Optional currency, e.g. ETH. When supplied, only that currency's mapping entry is returned; otherwise, the full mapping is returned.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicDeltaHedgeCurrency>>> GetDeltaHedgeCurrenciesAsync(
        string? currency = null,
        CancellationToken ct = default)
    {
        if (currency is not null && string.IsNullOrWhiteSpace(currency))
            throw new ArgumentException("Currency cannot be empty when provided.", nameof(currency));

        var parameters = new ParameterCollection();
        parameters.AddOptional("ccy", currency);

        return ProcessListRequestAsync<OkxPublicDeltaHedgeCurrency>(GetUri("api/v5/public/delta-hedge-currencies"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve Market Maker Program classifications for spot and swap instruments.
    /// </summary>
    /// <param name="instrumentType">Optional instrument type. Only Spot and Swap are supported.</param>
    /// <param name="instrumentId">Optional instrument ID. When specified, OKX returns at most one record.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicMarketMakerInstrumentType>>> GetMarketMakerInstrumentTypesAsync(
        OkxInstrumentType? instrumentType = null,
        string? instrumentId = null,
        CancellationToken ct = default)
    {
        if (instrumentType.HasValue && instrumentType.Value != OkxInstrumentType.Spot && instrumentType.Value != OkxInstrumentType.Swap)
            throw new ArgumentOutOfRangeException(nameof(instrumentType), instrumentType, "Market Maker instrument classifications support only Spot and Swap.");
        if (instrumentId is not null && string.IsNullOrWhiteSpace(instrumentId))
            throw new ArgumentException("Instrument ID cannot be empty when provided.", nameof(instrumentId));

        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("instType", instrumentType);
        parameters.AddOptional("instId", instrumentId);

        return ProcessListRequestAsync<OkxPublicMarketMakerInstrumentType>(GetUri("api/v5/public/mm-instrument-types"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve a list of instruments with open contracts.
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="instrumentFamily">Instrument family. Only applicable to FUTURES/SWAP/OPTION and required for OPTION.</param>
    /// <param name="seriesId">Series ID. Required when instType is EVENTS.</param>
    /// <param name="signed">Sign Request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicInstrument>>> GetInstrumentsAsync(
        OkxInstrumentType instrumentType,
        string? instrumentId = null,
        string? instrumentFamily = null,
        string? seriesId = null,
        bool signed = false,
        CancellationToken ct = default)
        => GetInstrumentsAsync(new OkxPublicInstrumentQueryRequest
        {
            InstrumentType = instrumentType,
            InstrumentId = instrumentId,
            InstrumentFamily = instrumentFamily,
            SeriesId = seriesId,
            Signed = signed
        }, ct);

    /// <summary>
    /// Retrieve a list of instruments with open contracts.
    /// </summary>
    public Task<RestCallResult<List<OkxPublicInstrument>>> GetInstrumentsAsync(OkxPublicInstrumentQueryRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));

        ValidateInstrumentQuery(request.InstrumentType, request.InstrumentFamily, request.SeriesId);

        var parameters = new ParameterCollection();
        parameters.AddEnum("instType", request.InstrumentType);
        parameters.AddOptional("instId", request.InstrumentId);
        parameters.AddOptional("instFamily", request.InstrumentFamily);
        parameters.AddOptional("seriesId", request.SeriesId);

        return ProcessListRequestAsync<OkxPublicInstrument>(GetUri("api/v5/public/instruments"), HttpMethod.Get, ct, signed: request.Signed, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve prediction market series.
    /// This is a public endpoint and does not require authentication.
    /// </summary>
    /// <param name="seriesId">Series ID. If omitted, all series are returned.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicEventContractSeries>>> GetEventContractSeriesAsync(string? seriesId = null, CancellationToken ct = default)
    {
        if (seriesId is not null && string.IsNullOrWhiteSpace(seriesId))
            throw new ArgumentException("Series ID cannot be empty.", nameof(seriesId));

        var parameters = new ParameterCollection();
        parameters.AddOptional("seriesId", seriesId);

        return ProcessListRequestAsync<OkxPublicEventContractSeries>(GetUri("api/v5/public/event-contract/series"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve prediction market events for a series.
    /// This is a public endpoint and does not require authentication.
    /// </summary>
    /// <param name="seriesId">Series ID</param>
    /// <param name="eventId">Optional event ID filter</param>
    /// <param name="state">Optional event state filter</param>
    /// <param name="limit">Number of results per request. Maximum 100.</param>
    /// <param name="before">Pagination. Returns records newer than the requested expTime, not included.</param>
    /// <param name="after">Pagination. Returns records earlier than the requested expTime, not included.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicEventContractEvent>>> GetEventContractEventsAsync(
        string seriesId,
        string? eventId = null,
        OkxInstrumentState? state = null,
        int limit = 100,
        long? before = null,
        long? after = null,
        CancellationToken ct = default)
        => GetEventContractEventsAsync(new OkxPublicEventContractEventsRequest
        {
            SeriesId = seriesId,
            EventId = eventId,
            State = state,
            Limit = limit,
            Before = before,
            After = after
        }, ct);

    /// <summary>
    /// Retrieve prediction market events for a series.
    /// This is a public endpoint and does not require authentication.
    /// </summary>
    public Task<RestCallResult<List<OkxPublicEventContractEvent>>> GetEventContractEventsAsync(OkxPublicEventContractEventsRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        if (string.IsNullOrWhiteSpace(request.SeriesId))
            throw new ArgumentException("Series ID is required.", nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        ValidateEventContractState(request.State, nameof(request));

        var parameters = new ParameterCollection
        {
            { "seriesId", request.SeriesId! },
        };
        parameters.AddOptional("eventId", request.EventId);
        parameters.AddOptionalEnum("state", request.State);
        parameters.AddOptional("limit", request.Limit.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("after", request.After?.ToOkxString());

        return ProcessListRequestAsync<OkxPublicEventContractEvent>(GetUri("api/v5/public/event-contract/events"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve prediction market markets for a series.
    /// This is a public endpoint and does not require authentication.
    /// </summary>
    /// <param name="seriesId">Series ID</param>
    /// <param name="eventId">Optional event ID filter</param>
    /// <param name="instrumentId">Optional instrument ID filter</param>
    /// <param name="state">Optional market state filter</param>
    /// <param name="limit">Number of results per request. Maximum 100.</param>
    /// <param name="before">Pagination. Returns records newer than the requested expTime, not included.</param>
    /// <param name="after">Pagination. Returns records earlier than the requested expTime, not included.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicEventContractMarket>>> GetEventContractMarketsAsync(
        string seriesId,
        string? eventId = null,
        string? instrumentId = null,
        OkxInstrumentState? state = null,
        int limit = 100,
        long? before = null,
        long? after = null,
        CancellationToken ct = default)
        => GetEventContractMarketsAsync(new OkxPublicEventContractMarketsRequest
        {
            SeriesId = seriesId,
            EventId = eventId,
            InstrumentId = instrumentId,
            State = state,
            Limit = limit,
            Before = before,
            After = after
        }, ct);

    /// <summary>
    /// Retrieve prediction market markets for a series.
    /// This is a public endpoint and does not require authentication.
    /// </summary>
    public Task<RestCallResult<List<OkxPublicEventContractMarket>>> GetEventContractMarketsAsync(OkxPublicEventContractMarketsRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        if (string.IsNullOrWhiteSpace(request.SeriesId))
            throw new ArgumentException("Series ID is required.", nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        ValidateEventContractState(request.State, nameof(request));

        var parameters = new ParameterCollection
        {
            { "seriesId", request.SeriesId! },
        };
        parameters.AddOptional("eventId", request.EventId);
        parameters.AddOptional("instId", request.InstrumentId);
        parameters.AddOptionalEnum("state", request.State);
        parameters.AddOptional("limit", request.Limit.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("after", request.After?.ToOkxString());

        return ProcessListRequestAsync<OkxPublicEventContractMarket>(GetUri("api/v5/public/event-contract/markets"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve the estimated delivery/exercise price.
    /// The estimated price only has a return value during the last 30 minutes before delivery/exercise and is calculated
    /// from index price samples recorded approximately every 200 milliseconds during that window.
    /// </summary>
    /// <param name="instrumentId">Instrument ID, only applicable to FUTURES, OPTION, and EVENTS</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxPublicEstimatedPrice>> GetEstimatedPriceAsync(string instrumentId, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "instId", instrumentId },
        };

        return ProcessOneRequestAsync<OkxPublicEstimatedPrice>(GetUri("api/v5/public/estimated-price"), HttpMethod.Get, ct, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve delivery records of Futures and exercise records of Options in the last 3 months.
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentFamily">Instrument Family</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicDeliveryExerciseHistory>>> GetDeliveryExerciseHistoryAsync(
        OkxInstrumentType instrumentType,
        string? instrumentFamily = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetDeliveryExerciseHistoryAsync(new OkxPublicDeliveryExerciseHistoryRequest
        {
            InstrumentType = instrumentType,
            InstrumentFamily = instrumentFamily,
            After = after,
            Before = before,
            Limit = limit
        }, ct);

    /// <summary>
    /// Retrieve history delivery or exercise data.
    /// </summary>
    public Task<RestCallResult<List<OkxPublicDeliveryExerciseHistory>>> GetDeliveryExerciseHistoryAsync(OkxPublicDeliveryExerciseHistoryRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        if (request.InstrumentType.IsNotIn(OkxInstrumentType.Futures, OkxInstrumentType.Option))
            throw new ArgumentException("Instrument Type can be only Futures or Option.");

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddEnum("instType", request.InstrumentType);
        parameters.AddOptional("instFamily", request.InstrumentFamily);
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        return ProcessListRequestAsync<OkxPublicDeliveryExerciseHistory>(GetUri("api/v5/public/delivery-exercise-history"), HttpMethod.Get, ct, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve the estimated settlement price.
    /// The estimated price only has a return value during the last 30 minutes before settlement and is calculated
    /// from index price samples recorded approximately every 200 milliseconds during that window.
    /// </summary>
    /// <param name="instrumentId">Instrument ID, e.g. XRP-USDT-250307. only applicable to FUTURES</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxPublicEstimatedSettlementInfo>> GetEstimatedSettlementInfoAsync(string instrumentId, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddParameter("instId", instrumentId);

        return ProcessOneRequestAsync<OkxPublicEstimatedSettlementInfo>(GetUri("api/v5/public/estimated-settlement-info"), HttpMethod.Get, ct, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve the settlement history of the instrument family.
    /// </summary>
    /// <param name="instrumentFamily">Instrument family</param>
    /// <param name="after">Pagination of data to return records earlier than (not include) the requested ts</param>
    /// <param name="before">Pagination of data to return records newer than (not include) the requested ts</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicSettlementHistory>>> GetSettlementHistoryAsync(
        string instrumentFamily,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetSettlementHistoryAsync(new OkxPublicSettlementHistoryRequest
        {
            InstrumentFamily = instrumentFamily,
            After = after,
            Before = before,
            Limit = limit
        }, ct);

    /// <summary>
    /// Retrieve settlement history.
    /// </summary>
    public Task<RestCallResult<List<OkxPublicSettlementHistory>>> GetSettlementHistoryAsync(OkxPublicSettlementHistoryRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        if (string.IsNullOrWhiteSpace(request.InstrumentFamily))
            throw new ArgumentException("Instrument family is required.", nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddParameter("instFamily", request.InstrumentFamily!);
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        return ProcessListRequestAsync<OkxPublicSettlementHistory>(GetUri("api/v5/public/settlement-history"), HttpMethod.Get, ct, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve funding rate.
    /// </summary>
    /// <param name="instrumentId">Instrument ID. Pass null or empty to request OKX's ANY aggregate across perpetual swaps and X-Perps futures contracts.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicFundingRate>>> GetFundingRatesAsync(string? instrumentId = null, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        if (string.IsNullOrEmpty(instrumentId)) parameters.Add("instId", "ANY");
        else parameters.AddOptionalParameter("instId", instrumentId);

        return ProcessListRequestAsync<OkxPublicFundingRate>(GetUri("api/v5/public/funding-rate"), HttpMethod.Get, ct, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve funding rate history. This endpoint can retrieve data from the last 3 months.
    /// </summary>
    /// <param name="instrumentId">Instrument ID for a perpetual swap or current X-Perps futures contract.</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicFundingRateHistory>>> GetFundingRateHistoryAsync(string instrumentId, long? after = null, long? before = null, int limit = 100, CancellationToken ct = default)
        => GetFundingRateHistoryAsync(new OkxPublicFundingRateHistoryRequest
        {
            InstrumentId = instrumentId,
            After = after,
            Before = before,
            Limit = limit
        }, ct);

    /// <summary>
    /// Retrieve funding rate history. This endpoint can retrieve data from the last 3 months.
    /// </summary>
    public Task<RestCallResult<List<OkxPublicFundingRateHistory>>> GetFundingRateHistoryAsync(OkxPublicFundingRateHistoryRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        if (string.IsNullOrWhiteSpace(request.InstrumentId))
            throw new ArgumentException("Instrument ID is required.", nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection
        {
            { "instId", request.InstrumentId! },
        };
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        return ProcessListRequestAsync<OkxPublicFundingRateHistory>(GetUri("api/v5/public/funding-rate-history"), HttpMethod.Get, ct, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve the total open interest for contracts on OKX
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="instrumentFamily">Instrument Family</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicOpenInterest>>> GetOpenInterestsAsync(
        OkxInstrumentType instrumentType,
        string? instrumentId = null,
        string? instrumentFamily = null,
        CancellationToken ct = default)
        => GetOpenInterestsAsync(new OkxPublicOpenInterestRequest
        {
            InstrumentType = instrumentType,
            InstrumentId = instrumentId,
            InstrumentFamily = instrumentFamily
        }, ct);

    /// <summary>
    /// Retrieve the total open interest for contracts on OKX
    /// </summary>
    public Task<RestCallResult<List<OkxPublicOpenInterest>>> GetOpenInterestsAsync(OkxPublicOpenInterestRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        if (request.InstrumentType.IsNotIn(OkxInstrumentType.Futures, OkxInstrumentType.Option, OkxInstrumentType.Swap, OkxInstrumentType.Events))
            throw new ArgumentException("Instrument Type can be only Futures, Option, Swap or Events.");

        var parameters = new ParameterCollection();
        parameters.AddEnum("instType", request.InstrumentType);
        parameters.AddOptional("instId", request.InstrumentId);
        parameters.AddOptional("instFamily", request.InstrumentFamily);

        return ProcessListRequestAsync<OkxPublicOpenInterest>(GetUri("api/v5/public/open-interest"), HttpMethod.Get, ct, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve the highest buy limit and lowest sell limit of the instrument.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxPublicLimitPrice>> GetLimitPriceAsync(string instrumentId, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "instId", instrumentId },
        };

        return ProcessOneRequestAsync<OkxPublicLimitPrice>(GetUri("api/v5/public/price-limit"), HttpMethod.Get, ct, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve option market data.
    /// </summary>
    /// <param name="instrumentFamily">Instrument family, only applicable to OPTION. Either uly or instFamily is required. If both are passed, instFamily will be used.</param>
    /// <param name="expiryDate">Contract expiry date, the format is "YYMMDD", e.g. "200527"</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicOptionSummary>>> GetOptionMarketDataAsync(
        string instrumentFamily,
        DateTime? expiryDate = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptional("instFamily", instrumentFamily);
        parameters.AddOptional("expTime", expiryDate?.ToString("yyMMdd"));

        return ProcessListRequestAsync<OkxPublicOptionSummary>(GetUri("api/v5/public/opt-summary"), HttpMethod.Get, ct, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve discount rate level and interest-free quota.
    /// </summary>
    /// <param name="currency">Currency</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicDiscountInfo>>> GetDiscountInfoAsync(string? currency = null, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptional("ccy", currency);

        return ProcessListRequestAsync<OkxPublicDiscountInfo>(GetUri("api/v5/public/discount-rate-interest-free-quota"), HttpMethod.Get, ct, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve API server time.
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<DateTime>> GetServerTimeAsync(CancellationToken ct = default)
    {
        var result = await ProcessOneRequestAsync<OkxPublicTimeContainer>(GetUri("api/v5/public/time"), HttpMethod.Get, ct);
        return result.As(result.Data?.Time ?? default);
    }

    /// <summary>
    /// Retrieve mark price.
    /// We set the mark price based on the SPOT index and at a reasonable basis to prevent individual users from manipulating the market and causing the contract price to fluctuate.
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="instrumentFamily">Instrument Family</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicMarkPrice>>> GetMarkPricesAsync(
        OkxInstrumentType instrumentType,
        string? instrumentId = null,
        string? instrumentFamily = null,
        CancellationToken ct = default)
    {
        if (instrumentType.IsNotIn(OkxInstrumentType.Margin, OkxInstrumentType.Futures, OkxInstrumentType.Option, OkxInstrumentType.Swap, OkxInstrumentType.Events))
            throw new ArgumentException("Instrument Type can be only Margin, Futures, Option, Swap or Events.");

        var parameters = new ParameterCollection();
        parameters.AddEnum("instType", instrumentType);
        parameters.AddOptional("instId", instrumentId);
        parameters.AddOptional("instFamily", instrumentFamily);

        return ProcessListRequestAsync<OkxPublicMarkPrice>(GetUri("api/v5/public/mark-price"), HttpMethod.Get, ct, queryParameters: parameters);
    }

    /// <summary>
    /// Position information,Maximum leverage depends on your borrowings and margin ratio.
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="marginMode">Margin Mode</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="instrumentFamily">Instrument Family</param>
    /// <param name="currency">Currency</param>
    /// <param name="tier"></param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicPositionTier>>> GetPositionTiersAsync(
        OkxInstrumentType instrumentType,
        OkxAccountMarginMode marginMode,
        string? instrumentId = null,
        string? instrumentFamily = null,
        string? currency = null,
        string? tier = null,
        CancellationToken ct = default)
        => GetPositionTiersAsync(new OkxPublicPositionTierRequest
        {
            InstrumentType = instrumentType,
            MarginMode = marginMode,
            InstrumentId = instrumentId,
            InstrumentFamily = instrumentFamily,
            Currency = currency,
            Tier = tier
        }, ct);

    /// <summary>
    /// Position information,Maximum leverage depends on your borrowings and margin ratio.
    /// </summary>
    public Task<RestCallResult<List<OkxPublicPositionTier>>> GetPositionTiersAsync(OkxPublicPositionTierRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        if (request.InstrumentType.IsNotIn(OkxInstrumentType.Margin, OkxInstrumentType.Futures, OkxInstrumentType.Option, OkxInstrumentType.Swap))
            throw new ArgumentException("Instrument Type can be only Margin, Futures, Option or Swap.");

        var parameters = new ParameterCollection();
        parameters.AddEnum("instType", request.InstrumentType);
        parameters.AddEnum("tdMode", request.MarginMode);
        parameters.AddOptional("instFamily", request.InstrumentFamily);
        parameters.AddOptional("instId", request.InstrumentId);
        parameters.AddOptional("ccy", request.Currency);
        parameters.AddOptional("tier", request.Tier);

        return ProcessListRequestAsync<OkxPublicPositionTier>(GetUri("api/v5/public/position-tiers"), HttpMethod.Get, ct, queryParameters: parameters);
    }

    /// <summary>
    /// Get margin interest rate
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxPublicInterestRateLoanQuota>> GetInterestRatesAsync(CancellationToken ct = default)
        => GetInterestRateLoanQuotaAsync(ct);

    /// <summary>
    /// Retrieve the public interest-rate and loan-quota snapshot.
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxPublicInterestRateLoanQuota>> GetInterestRateLoanQuotaAsync(CancellationToken ct = default)
    {
        return ProcessOneRequestAsync<OkxPublicInterestRateLoanQuota>(GetUri("api/v5/public/interest-rate-loan-quota"), HttpMethod.Get, ct);
    }

    /// <summary>
    /// Get Underlying
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<string>>> GetUnderlyingAsync(OkxInstrumentType instrumentType, CancellationToken ct = default)
    {
        if (instrumentType.IsNotIn(OkxInstrumentType.Futures, OkxInstrumentType.Option, OkxInstrumentType.Swap))
            throw new ArgumentException("Instrument Type can be only Futures, Option or Swap.");

        var parameters = new ParameterCollection();
        parameters.AddEnum("instType", instrumentType);

        return ProcessOneRequestAsync<List<string>>(GetUri("api/v5/public/underlying"), HttpMethod.Get, ct, queryParameters: parameters);
    }

    /// <summary>
    /// Get insurance fund
    /// Get insurance fund balance information
    /// Rate Limit: 10 requests per 2 seconds
    /// </summary>
    /// <param name="instrumentType"></param>
    /// <param name="type"></param>
    /// <param name="instrumentFamily">Instrument Family</param>
    /// <param name="currency"></param>
    /// <param name="after"></param>
    /// <param name="before"></param>
    /// <param name="limit"></param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    [Obsolete("Use GetInsuranceFundsAsync to avoid narrowing the documented array response to a single item.")]
    public async Task<RestCallResult<OkxPublicInsuranceFund>> GetInsuranceFundAsync(
        OkxInstrumentType instrumentType,
        OkxPublicInsuranceType? type = null,
        string? instrumentFamily = null,
        string? currency = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        var result = await GetInsuranceFundsAsync(new OkxPublicInsuranceFundQueryRequest
        {
            InstrumentType = instrumentType,
            Type = type,
            InstrumentFamily = instrumentFamily,
            Currency = currency,
            After = after,
            Before = before,
            Limit = limit
        }, ct).ConfigureAwait(false);
        if (!result.Success)
            return new RestCallResult<OkxPublicInsuranceFund>(result.Request, result.Response, result.Raw ?? string.Empty, result.Error);

        return new RestCallResult<OkxPublicInsuranceFund>(
            result.Request,
            result.Response,
            result.Data?.FirstOrDefault()!,
            result.Raw ?? string.Empty,
            result.Error);
    }

    /// <summary>
    /// Get security fund records for the last 30 days. Omit type to select all current types.
    /// </summary>
    /// <param name="instrumentType">Instrument type</param>
    /// <param name="type">Security fund entry type filter</param>
    /// <param name="instrumentFamily">Instrument family. Required for FUTURES, SWAP, and OPTION.</param>
    /// <param name="currency">Currency. Only applicable to MARGIN.</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts</param>
    /// <param name="limit">Number of results per request. Maximum 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicInsuranceFund>>> GetInsuranceFundsAsync(
        OkxInstrumentType instrumentType,
        OkxPublicInsuranceType? type = null,
        string? instrumentFamily = null,
        string? currency = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetInsuranceFundsAsync(new OkxPublicInsuranceFundQueryRequest
        {
            InstrumentType = instrumentType,
            Type = type,
            InstrumentFamily = instrumentFamily,
            Currency = currency,
            After = after,
            Before = before,
            Limit = limit
        }, ct);

    /// <summary>
    /// Get security fund records for the last 30 days. Omit type to select all current types.
    /// </summary>
    public Task<RestCallResult<List<OkxPublicInsuranceFund>>> GetInsuranceFundsAsync(OkxPublicInsuranceFundQueryRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        if (request.InstrumentType.IsNotIn(OkxInstrumentType.Margin, OkxInstrumentType.Swap, OkxInstrumentType.Futures, OkxInstrumentType.Option))
            throw new ArgumentException("Instrument Type can be only Margin, Swap, Futures or Option.");
        if (request.Type is not (null or OkxPublicInsuranceType.All or OkxPublicInsuranceType.LiquidationBalanceDeposit
            or OkxPublicInsuranceType.BankruptcyLoss or OkxPublicInsuranceType.Rebalance))
            throw new ArgumentOutOfRangeException(nameof(request.Type), request.Type.Value, "Unsupported security fund type.");
        if (request.InstrumentType == OkxInstrumentType.Margin)
        {
            if (string.IsNullOrWhiteSpace(request.Currency))
                throw new ArgumentException("Currency is required for MARGIN security fund queries.", nameof(request.Currency));
            if (!string.IsNullOrWhiteSpace(request.InstrumentFamily))
                throw new ArgumentException("InstrumentFamily is not supported for MARGIN security fund queries.", nameof(request.InstrumentFamily));
        }
        else
        {
            if (string.IsNullOrWhiteSpace(request.InstrumentFamily))
                throw new ArgumentException("InstrumentFamily is required for FUTURES, SWAP, and OPTION security fund queries.", nameof(request.InstrumentFamily));
            if (!string.IsNullOrWhiteSpace(request.Currency))
                throw new ArgumentException("Currency is only supported for MARGIN security fund queries.", nameof(request.Currency));
        }
        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);

        var parameters = new ParameterCollection();
        parameters.AddEnum("instType", request.InstrumentType);
        if (request.Type != OkxPublicInsuranceType.All)
            parameters.AddOptionalEnum("type", request.Type);
        parameters.AddOptional("instFamily", request.InstrumentFamily);
        parameters.AddOptional("ccy", request.Currency);
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        return ProcessListRequestAsync<OkxPublicInsuranceFund>(GetUri("api/v5/public/insurance-fund"), HttpMethod.Get, ct, queryParameters: parameters);
    }

    /// <summary>
    /// Convert the crypto value to the number of contracts, or vice versa
    /// </summary>
    /// <param name="instrumentId">Instrument ID, only applicable to FUTURES/SWAP/OPTION</param>
    /// <param name="size">Quantity to buy or sell
    /// It is quantity of currency while converting currency to contract;
    /// It is quantity of contract while contract to currency.Quantity of coin needs to be positive integer</param>
    /// <param name="price">Order price
    /// For crypto-margined contracts, it is necessary while converting;
    /// For USDT-margined contracts, it is necessary while converting between usdt and contract, it is optional while converting between coin and contract.
    /// For OPTION, it is optional.</param>
    /// <param name="type">Convert type
    /// 1: Convert currency to contract.It will be rounded up when the value of contract is decimal
    /// 2: Convert contract to currency
    /// The defautl is 1</param>
    /// <param name="unit">The unit of currency. coin usds: usdt or usdc, only applicable to USD?-margined contracts from FUTURES/SWAP</param>
    /// <param name="operationType">Order type
    /// open: round down sz when opening positions
    /// close: round sz to the nearest when closing positions
    /// The default is close
    /// Applicable to FUTURES SWAP</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxPublicUnitConvert>> GetUnitConvertAsync(
        string instrumentId,
        decimal size,
        decimal? price = null,
        OkxPublicConvertType? type = null,
        OkxPublicConvertUnit? unit = null,
        OkxPublicConvertOperation? operationType = null,
        CancellationToken ct = default)
        => GetUnitConvertAsync(new OkxPublicUnitConvertRequest
        {
            InstrumentId = instrumentId,
            Size = size,
            Price = price,
            Type = type,
            Unit = unit,
            OperationType = operationType
        }, ct);

    /// <summary>
    /// Convert the crypto value to the number of contracts, or vice versa
    /// </summary>
    public Task<RestCallResult<OkxPublicUnitConvert>> GetUnitConvertAsync(OkxPublicUnitConvertRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        if (string.IsNullOrWhiteSpace(request.InstrumentId))
            throw new ArgumentException("Instrument ID is required.", nameof(request));

        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("type", request.Type);
        parameters.AddOptional("instId", request.InstrumentId);
        parameters.AddOptional("sz", request.Size.ToOkxString());
        parameters.AddOptional("px", request.Price?.ToOkxString());
        parameters.AddOptionalEnum("unit", request.Unit);
        parameters.AddOptionalEnum("opType", request.OperationType);

        return ProcessOneRequestAsync<OkxPublicUnitConvert>(GetUri("api/v5/public/convert-contract-coin"), HttpMethod.Get, ct, queryParameters: parameters);
    }

    /// <summary>
    /// Get instrument tick bands information for OPTION or EVENTS instruments.
    /// </summary>
    /// <param name="instrumentType">Instrument type. OPTION and EVENTS are supported.</param>
    /// <param name="instrumentFamily">Instrument family. Only applicable to OPTION.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicOptionTickBands>>> GetInstrumentTickBandsAsync(
        OkxInstrumentType instrumentType,
        string? instrumentFamily = null,
        CancellationToken ct = default)
    {
        if (instrumentType.IsNotIn(OkxInstrumentType.Option, OkxInstrumentType.Events))
            throw new ArgumentException("Instrument type must be Option or Events.", nameof(instrumentType));
        if (instrumentType == OkxInstrumentType.Events && !string.IsNullOrWhiteSpace(instrumentFamily))
            throw new ArgumentException("Instrument family is only applicable to Option tick bands.", nameof(instrumentFamily));

        var parameters = new ParameterCollection();
        parameters.AddEnum("instType", instrumentType);
        parameters.AddOptional("instFamily", instrumentFamily);
        return ProcessListRequestAsync<OkxPublicOptionTickBands>(GetUri("api/v5/public/instrument-tick-bands"), HttpMethod.Get, ct, queryParameters: parameters);
    }

    /// <summary>
    /// Get OPTION tick bands information.
    /// </summary>
    public Task<RestCallResult<List<OkxPublicOptionTickBands>>> GetOptionTickBandsAsync(
        string instrumentFamily = "",
        CancellationToken ct = default)
        => GetInstrumentTickBandsAsync(OkxInstrumentType.Option, instrumentFamily, ct);

    /// <summary>
    /// It will return premium data in the past 6 months.
    /// </summary>
    /// <param name="instrumentId">Instrument ID, e.g.</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts(not included)</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts(not included)</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicPremiumHistory>>> GetPremiumHistoryAsync(
        string instrumentId,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        limit.ValidateIntBetween(nameof(limit), 1, 100);
        var parameters = new ParameterCollection
        {
            { "instId", instrumentId },
        };
        parameters.AddOptional("after", after?.ToOkxString());
        parameters.AddOptional("before", before?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxPublicPremiumHistory>(GetUri("api/v5/public/premium-history"), HttpMethod.Get, ct, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve index tickers.
    /// </summary>
    /// <param name="quoteCurrency">Quote currency. Currently there is only an index with USD/USDT/BTC as the quote currency.</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicIndexTicker>>> GetIndexTickersAsync(string? quoteCurrency = null, string? instrumentId = null, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptional("quoteCcy", quoteCurrency);
        parameters.AddOptional("instId", instrumentId);

        return ProcessListRequestAsync<OkxPublicIndexTicker>(GetUri("api/v5/market/index-tickers"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve the candlestick charts of the index. This endpoint can retrieve the latest 1,440 data entries. Charts are returned in groups based on the requested bar.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="period">Bar size, the default is 1m</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicIndexCandlestick>>> GetIndexCandlesticksAsync(string instrumentId, OkxPeriod period, long? after = null, long? before = null, int limit = 100, CancellationToken ct = default)
    {
        return GetIndexCandlesticksAsync(new OkxPublicCandlestickRequest
        {
            InstrumentId = instrumentId,
            Period = MapConverter.GetString(period)!,
            After = after,
            Before = before,
            Limit = limit
        }, ct);
    }

    /// <summary>
    /// Retrieve the candlestick charts of the index. This endpoint can retrieve the latest 1,440 data entries. Charts are returned in groups based on the requested bar.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="period">Bar size, the default is 1m</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<List<OkxPublicIndexCandlestick>>> GetIndexCandlesticksAsync(string instrumentId, string period, long? after = null, long? before = null, int limit = 100, CancellationToken ct = default)
        => await GetIndexCandlesticksAsync(new OkxPublicCandlestickRequest
        {
            InstrumentId = instrumentId,
            Period = period,
            After = after,
            Before = before,
            Limit = limit
        }, ct).ConfigureAwait(false);

    /// <summary>
    /// Retrieve the candlestick charts of the index. This endpoint can retrieve the latest 1,440 data entries. Charts are returned in groups based on the requested bar.
    /// </summary>
    public async Task<RestCallResult<List<OkxPublicIndexCandlestick>>> GetIndexCandlesticksAsync(OkxPublicCandlestickRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        if (string.IsNullOrWhiteSpace(request.InstrumentId))
            throw new ArgumentException("Instrument ID is required.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.Period))
            throw new ArgumentException("Period is required.", nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection
        {
            { "instId", request.InstrumentId! },
            { "bar", request.Period! },
        };
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        var result = await ProcessListRequestAsync<OkxPublicIndexCandlestick>(GetUri("api/v5/market/index-candles"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
        if (!result.Success) return result;

        foreach (var candle in result.Data) candle.InstrumentId = request.InstrumentId!;
        return result;
    }

    /// <summary>
    /// Retrieve the candlestick charts of the index from recent years.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="period">Bar size, the default is 1m</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicIndexCandlestick>>> GetIndexCandlesticksHistoryAsync(string instrumentId, OkxPeriod period, long? after = null, long? before = null, int limit = 100, CancellationToken ct = default)
    {
        return GetIndexCandlesticksHistoryAsync(new OkxPublicCandlestickRequest
        {
            InstrumentId = instrumentId,
            Period = MapConverter.GetString(period)!,
            After = after,
            Before = before,
            Limit = limit
        }, ct);
    }

    /// <summary>
    /// Retrieve the candlestick charts of the index from recent years.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="period">Bar size, the default is 1m</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<List<OkxPublicIndexCandlestick>>> GetIndexCandlesticksHistoryAsync(string instrumentId, string period, long? after = null, long? before = null, int limit = 100, CancellationToken ct = default)
        => await GetIndexCandlesticksHistoryAsync(new OkxPublicCandlestickRequest
        {
            InstrumentId = instrumentId,
            Period = period,
            After = after,
            Before = before,
            Limit = limit
        }, ct).ConfigureAwait(false);

    /// <summary>
    /// Retrieve the candlestick charts of the index from recent years.
    /// </summary>
    public async Task<RestCallResult<List<OkxPublicIndexCandlestick>>> GetIndexCandlesticksHistoryAsync(OkxPublicCandlestickRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        if (string.IsNullOrWhiteSpace(request.InstrumentId))
            throw new ArgumentException("Instrument ID is required.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.Period))
            throw new ArgumentException("Period is required.", nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection
        {
            { "instId", request.InstrumentId! },
            { "bar", request.Period! },
        };
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        var result = await ProcessListRequestAsync<OkxPublicIndexCandlestick>(GetUri("api/v5/market/history-index-candles"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
        if (!result.Success) return result;

        foreach (var candle in result.Data) candle.InstrumentId = request.InstrumentId!;
        return result;
    }

    /// <summary>
    /// Retrieve the candlestick charts of mark price. This endpoint can retrieve the latest 1,440 data entries. Charts are returned in groups based on the requested bar.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="period">Bar size, the default is 1m</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicMarkCandlestick>>> GetMarkPriceCandlesticksAsync(string instrumentId, OkxPeriod period, long? after = null, long? before = null, int limit = 100, CancellationToken ct = default)
    {
        return GetMarkPriceCandlesticksAsync(new OkxPublicCandlestickRequest
        {
            InstrumentId = instrumentId,
            Period = MapConverter.GetString(period)!,
            After = after,
            Before = before,
            Limit = limit
        }, ct);
    }

    /// <summary>
    /// Retrieve the candlestick charts of mark price. This endpoint can retrieve the latest 1,440 data entries. Charts are returned in groups based on the requested bar.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="period">Bar size, the default is 1m</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<List<OkxPublicMarkCandlestick>>> GetMarkPriceCandlesticksAsync(string instrumentId, string period, long? after = null, long? before = null, int limit = 100, CancellationToken ct = default)
        => await GetMarkPriceCandlesticksAsync(new OkxPublicCandlestickRequest
        {
            InstrumentId = instrumentId,
            Period = period,
            After = after,
            Before = before,
            Limit = limit
        }, ct).ConfigureAwait(false);

    /// <summary>
    /// Retrieve the candlestick charts of mark price. This endpoint can retrieve the latest 1,440 data entries. Charts are returned in groups based on the requested bar.
    /// </summary>
    public async Task<RestCallResult<List<OkxPublicMarkCandlestick>>> GetMarkPriceCandlesticksAsync(OkxPublicCandlestickRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        if (string.IsNullOrWhiteSpace(request.InstrumentId))
            throw new ArgumentException("Instrument ID is required.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.Period))
            throw new ArgumentException("Period is required.", nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection
        {
            { "instId", request.InstrumentId! },
            { "bar", request.Period! },
        };
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        var result = await ProcessListRequestAsync<OkxPublicMarkCandlestick>(GetUri("api/v5/market/mark-price-candles"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
        if (!result.Success) return result;

        foreach (var candle in result.Data) candle.InstrumentId = request.InstrumentId!;
        return result;
    }

    /// <summary>
    /// Retrieve the candlestick charts of mark price from recent years.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="period">Bar size, the default is 1m</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicMarkCandlestick>>> GetMarkPriceCandlesticksHistoryAsync(string instrumentId, OkxPeriod period, long? after = null, long? before = null, int limit = 100, CancellationToken ct = default)
    {
        return GetMarkPriceCandlesticksHistoryAsync(new OkxPublicCandlestickRequest
        {
            InstrumentId = instrumentId,
            Period = MapConverter.GetString(period)!,
            After = after,
            Before = before,
            Limit = limit
        }, ct);
    }

    /// <summary>
    /// Retrieve the candlestick charts of mark price from recent years.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="period">Bar size, the default is 1m</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<List<OkxPublicMarkCandlestick>>> GetMarkPriceCandlesticksHistoryAsync(string instrumentId, string period, long? after = null, long? before = null, int limit = 100, CancellationToken ct = default)
        => await GetMarkPriceCandlesticksHistoryAsync(new OkxPublicCandlestickRequest
        {
            InstrumentId = instrumentId,
            Period = period,
            After = after,
            Before = before,
            Limit = limit
        }, ct).ConfigureAwait(false);

    /// <summary>
    /// Retrieve the candlestick charts of mark price from recent years.
    /// </summary>
    public async Task<RestCallResult<List<OkxPublicMarkCandlestick>>> GetMarkPriceCandlesticksHistoryAsync(OkxPublicCandlestickRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        if (string.IsNullOrWhiteSpace(request.InstrumentId))
            throw new ArgumentException("Instrument ID is required.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.Period))
            throw new ArgumentException("Period is required.", nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection
        {
            { "instId", request.InstrumentId! },
            { "bar", request.Period! },
        };
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        var result = await ProcessListRequestAsync<OkxPublicMarkCandlestick>(GetUri("api/v5/market/history-mark-price-candles"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
        if (!result.Success) return result;

        foreach (var candle in result.Data) candle.InstrumentId = request.InstrumentId!;
        return result;
    }

    /// <summary>
    /// This interface provides the average exchange rate data for 2 weeks
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<decimal>> GetExchangeRateAsync(CancellationToken ct = default)
    {
        var result = await ProcessOneRequestAsync<OkxPublicExchangeRateContainer>(GetUri("api/v5/market/exchange-rate"), HttpMethod.Get, ct);
        if (!result) return new RestCallResult<decimal>(result.Request, result.Response, result.Raw ?? "", result.Error);
        return new RestCallResult<decimal>(result.Request, result.Response, result.Data.Payload, result.Raw ?? "", result.Error);
    }

    /// <summary>
    /// Get the index component information data on the market
    /// </summary>
    /// <param name="index"></param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxPublicIndexComponents>> GetIndexComponentsAsync(string index, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "index", index },
        };

        return ProcessModelRequestAsync<OkxPublicIndexComponents>(GetUri("api/v5/market/index-components"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// Get the macro-economic calendar data within 3 months.
    /// Authentication is required by OKX for this public-data endpoint, and the endpoint is only supported in production.
    /// Historical data from 3 months ago is only available to users with trading fee tier VIP1 and above.
    /// </summary>
    /// <param name="region">Country, region or entity</param>
    /// <param name="importance">Level of importance</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts based on the date parameter. Unix timestamp format in milliseconds. The default is the timestamp of the request moment.</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts based on the date parameter. Unix timestamp format in milliseconds.</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicEconomicCalendarEvent>>> GetEconomicCalendarDataAsync(
        string? region = null,
        OkxPublicEventImportance? importance = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetEconomicCalendarDataAsync(new OkxPublicEconomicCalendarRequest
        {
            Region = region,
            Importance = importance,
            After = after,
            Before = before,
            Limit = limit
        }, ct);

    /// <summary>
    /// Get the macro-economic calendar data within 3 months.
    /// </summary>
    public Task<RestCallResult<List<OkxPublicEconomicCalendarEvent>>> GetEconomicCalendarDataAsync(OkxPublicEconomicCalendarRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("importance", request.Importance);
        parameters.AddOptional("region", request.Region);
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        return ProcessListRequestAsync<OkxPublicEconomicCalendarEvent>(GetUri("api/v5/public/economic-calendar"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Get historical market data
    /// Data availability: historical backfill is in progress and coverage varies by module, instrument, and period.
    /// Modules 1, 2, 3, and 11 are typically available on T+2; order-book modules are typically available on T+3.
    /// Legacy module 1 files may temporarily contain Chinese and English column headers.
    /// Retrieve historical market data for OKX.
    /// </summary>
    /// <param name="module">Data module type</param>
    /// <param name="instrumentType">Instrument type</param>
    /// <param name="dateAggregationType">Date aggregation type. Daily funding-rate queries require instFamilyList=ANY. Monthly is not supported for module 6.</param>
    /// <param name="instrumentIdList">List of instrument IDs, e.g. BTC-USDT, or ANY for all instruments (ANY is only supported for module = 1, 2, 3, 11 &amp; dateAggrType = daily). Multiple instrument IDs should be separated by commas, e.g.BTC-USDT,ETH-USDT. Maximum length = 10. Only applicable when instType = SPOT </param>
    /// <param name="instrumentFamilyList">List of instrument families, e.g. BTC-USDT, or ANY for all instruments (ANY is only supported for module = 1, 2, 3, 11 &amp; dateAggrType = daily)
    /// Multiple instrument families should be separated by commas, e.g.BTC-USDT,ETH-USDT
    /// Maximum length = 10 (= 1when module = 6 &amp; instType = OPTION)
    /// Only applicable when instType is not SPOT.</param>
    /// <param name="begin">Required begin timestamp in Unix milliseconds (inclusive). Maximum range: 10 inclusive days for daily, 10 inclusive months for monthly.</param>
    /// <param name="end">Required end timestamp in Unix milliseconds (inclusive). When module = 6 and instType = OPTION, only the day specified by end is returned.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicMarketDataHistory>>> GetMarketDataHistoryAsync(
        OkxPublicMarketDataHistoryModule module,
        OkxInstrumentType instrumentType,
        OkxPublicDateAggregationType dateAggregationType,
        string? instrumentIdList = null,
        string? instrumentFamilyList = null,
        long? begin = null,
        long? end = null,
        CancellationToken ct = default)
        => GetMarketDataHistoryAsync(new OkxPublicMarketDataHistoryQueryRequest
        {
            Module = module,
            InstrumentType = instrumentType,
            DateAggregationType = dateAggregationType,
            InstrumentIdList = instrumentIdList,
            InstrumentFamilyList = instrumentFamilyList,
            Begin = begin,
            End = end
        }, ct);

    /// <summary>
    /// Retrieve historical market data for OKX.
    /// </summary>
    public Task<RestCallResult<List<OkxPublicMarketDataHistory>>> GetMarketDataHistoryAsync(OkxPublicMarketDataHistoryQueryRequest request, CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        request.Validate();
        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("module", request.Module);
        parameters.AddOptionalEnum("instType", request.InstrumentType);
        parameters.AddOptionalEnum("dateAggrType", request.DateAggregationType);
        parameters.AddOptional("instIdList", request.InstrumentIdList);
        parameters.AddOptional("instFamilyList", request.InstrumentFamilyList);
        parameters.AddOptional("begin", request.Begin);
        parameters.AddOptional("end", request.End);

        return ProcessListRequestAsync<OkxPublicMarketDataHistory>(GetUri("api/v5/public/market-data-history"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }
    #endregion

    #region System Status Methods
    /// <summary>
    /// Get event status of system upgrade.
    /// Planned system maintenance that may result in short interruption (lasting less than 5 seconds) or websocket disconnection (users can immediately reconnect) will not be announced. 
    /// The maintenance will only be performed during times of low market volatility.
    /// </summary>
    /// <param name="state">System maintenance status</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicMaintenance>>> GetSystemUpgradeStatusAsync(
        OkxPublicMaintenanceState? state = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("state", state);

        return ProcessListRequestAsync<OkxPublicMaintenance>(GetUri("api/v5/system/status"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }
    #endregion

    #region Announcement Methods
    /// <summary>
    /// Authentication is required for this private endpoint.
    /// Get announcements, the response is sorted by pTime with the most recent first. The sort will not be affected if the announcement is updated. Every page has 20 records
    /// </summary>
    /// <param name="type">Announcement type. Delivering the annType from "GET / Announcement types"
    /// Returning all when it is not posted</param>
    /// <param name="page">Page for pagination. The default is 1</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxPublicAnnouncements>> GetAnnouncementsAsync(string? type = null, int? page = null, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptional("annType", type);
        parameters.AddOptional("page", page?.ToOkxString());

        return ProcessOneRequestAsync<OkxPublicAnnouncements>(GetUri("api/v5/support/announcements"), HttpMethod.Get, ct, signed: false, queryParameters: parameters);
    }

    /// <summary>
    /// Authentication is not required for this public endpoint. Get announcements types
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicAnnouncementType>>> GetAnnouncementTypesAsync(CancellationToken ct = default)
    {
        return ProcessListRequestAsync<OkxPublicAnnouncementType>(GetUri("api/v5/support/announcement-types"), HttpMethod.Get, ct, signed: false);
    }
    #endregion

    private static void ValidateInstrumentQuery(
        OkxInstrumentType instrumentType,
        string? instrumentFamily,
        string? seriesId)
    {
        if (instrumentType.IsNotIn(
            OkxInstrumentType.Spot,
            OkxInstrumentType.Margin,
            OkxInstrumentType.Swap,
            OkxInstrumentType.Futures,
            OkxInstrumentType.Option,
            OkxInstrumentType.Events))
            throw new ArgumentException("Unsupported instrument type.", nameof(instrumentType));

        if (instrumentType == OkxInstrumentType.Events && string.IsNullOrWhiteSpace(seriesId))
            throw new ArgumentException("Series ID is required for Events instruments.", nameof(seriesId));

        if (instrumentType == OkxInstrumentType.Option && string.IsNullOrWhiteSpace(instrumentFamily))
            throw new ArgumentException("Instrument family is required for Option instruments.", nameof(instrumentFamily));

        if (!string.IsNullOrWhiteSpace(instrumentFamily) &&
            instrumentType.IsNotIn(OkxInstrumentType.Swap, OkxInstrumentType.Futures, OkxInstrumentType.Option))
            throw new ArgumentException("Instrument family is only applicable to Swap, Futures, or Option instruments.", nameof(instrumentFamily));
    }

    private static void ValidateEventContractState(OkxInstrumentState? state, string parameterName)
    {
        if (state.HasValue && state.Value.IsNotIn(
            OkxInstrumentState.PreOpen,
            OkxInstrumentState.Live,
            OkxInstrumentState.Settling,
            OkxInstrumentState.Expired))
            throw new ArgumentException("Event contract state must be PreOpen, Live, Settling, or Expired.", parameterName);
    }

}


