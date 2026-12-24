using System.Net;
using System.Text.RegularExpressions;

namespace OKX.Api.Account;

/// <summary>
/// OKX Trading Account Rest Api Client
/// </summary>
public partial class OkxAccountRestClient(OkxRestApiClient root) : OkxBaseRestClient(root)
{
    private static readonly IReadOnlyDictionary<string, decimal> DemoBalanceIncreaseLimits =
        new Dictionary<string, decimal>(StringComparer.Ordinal)
        {
            ["BTC"] = 1m,
            ["ETH"] = 1m,
            ["USDT"] = 5000m,
            ["OKB"] = 100m,
        };

    /// <summary>
    /// Explicitly activate an account feature. Call for USDC trading only after order placement returns 54109.
    /// Activation affects the master account and all its sub-accounts; no order is retried by this method.
    /// Error 51773 means this activation feature is unsupported, not that Crypto-USDC trading is impossible.
    /// </summary>
    /// <param name="feature">Feature to activate</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns>A dataless result: the official success response contains an empty data array.</returns>
    public async Task<RestCallResult> ActivateFeatureAsync(OkxAccountFeature feature, CancellationToken ct = default)
    {
        if (feature != OkxAccountFeature.UsdcOrderBookTrading)
            throw new ArgumentOutOfRangeException(nameof(feature));

        var parameters = new ParameterCollection();
        parameters.AddEnum("feature", feature);

        var result = await ProcessListRequestAsync<object>(
            GetUri("api/v5/account/activate-feature"), HttpMethod.Post, ct,
            signed: true, bodyParameters: parameters).ConfigureAwait(false);
        return result.AsDataless();
    }

    /// <summary>
    /// Legacy daily and month-to-date GLP snapshot, deprecated by OKX. See GetGlpV2OverviewAsync for current programs.
    /// Only enrolled GLP accounts can use this endpoint. A sub-account resolves to its master account.
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountGlpPerformance>> GetGlpTodayPerformanceAsync(CancellationToken ct = default)
        => ProcessOneRequestAsync<OkxAccountGlpPerformance>(
            GetUri("api/v5/users/glp/today-performance"),
            HttpMethod.Get,
            ct,
            signed: true);

    /// <summary>
    /// Legacy daily GLP performance, deprecated by OKX. GetGlpV2PerformanceHistoryAsync provides weekly assessments.
    /// Only enrolled GLP accounts can use this endpoint. A sub-account resolves to its master account.
    /// </summary>
    /// <param name="program">GLP business line</param>
    /// <param name="begin">Inclusive begin date as a Unix timestamp in milliseconds. Defaults server-side to the first day of the current month in UTC+8.</param>
    /// <param name="end">Inclusive end date as a Unix timestamp in milliseconds. Defaults server-side to today in UTC+8.</param>
    /// <param name="limit">Maximum number of records. Default 31, maximum 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountGlpHistoricalPerformance>>> GetGlpHistoricalPerformanceAsync(
        OkxAccountGlpProgram program,
        long? begin = null,
        long? end = null,
        int limit = 31,
        CancellationToken ct = default)
    {
        if (program.IsNotIn(
            OkxAccountGlpProgram.Spot,
            OkxAccountGlpProgram.Perpetual,
            OkxAccountGlpProgram.ExpiryAndNitro))
            throw new ArgumentOutOfRangeException(nameof(program));
        if (begin.HasValue && end.HasValue && begin.Value > end.Value)
            throw new ArgumentException("Begin timestamp must be less than or equal to end timestamp.", nameof(begin));
        limit.ValidateIntBetween(nameof(limit), 1, 100);

        var parameters = new ParameterCollection();
        parameters.AddEnum("program", program);
        parameters.AddOptional("begin", begin?.ToOkxString());
        parameters.AddOptional("end", end?.ToOkxString());
        parameters.AddOptional("limit", limit.ToOkxString());

        return ProcessListRequestAsync<OkxAccountGlpHistoricalPerformance>(
            GetUri("api/v5/users/glp/historical-performance"),
            HttpMethod.Get,
            ct,
            signed: true,
            queryParameters: parameters);
    }

    /// <summary>
    /// Get all bill types, and the mapping of bill type and sub-type.
    /// </summary>
    /// <param name="billTypes">Optional bill type filter. Multiple values are supported.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountBillTypeInfo>>> GetBillTypesAsync(IEnumerable<OkxAccountBillType>? billTypes = null, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptional("type", FormatBillTypes(billTypes));

        return ProcessListRequestAsync<OkxAccountBillTypeInfo>(GetUri("api/v5/account/subtypes"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve available instruments info of current account.
    /// For SPOT, use tradeQuoteCcyList to select an account-supported trading quote currency.
    /// </summary>
    /// <param name="instrumentType">Instrument type</param>
    /// <param name="instrumentFamily">Instrument family</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="seriesId">Series ID. Required when instType is EVENTS.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxPublicInstrument>>> GetInstrumentsAsync(
       OkxInstrumentType instrumentType,
       string? instrumentFamily = null,
       string? instrumentId = null,
       string? seriesId = null,
       CancellationToken ct = default)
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

        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("instType", instrumentType);
        parameters.AddOptional("instFamily", instrumentFamily);
        parameters.AddOptional("instId", instrumentId);
        parameters.AddOptional("seriesId", seriesId);

        return ProcessListRequestAsync<OkxPublicInstrument>(GetUri("api/v5/account/instruments"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve a list of assets (with non-zero balance), remaining balance, and available amount in the account.
    /// </summary>
    /// <param name="currencies">Currencies</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountBalance>> GetBalancesAsync(IEnumerable<string>? currencies = null, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        if (currencies is not null && currencies.Any())
            parameters.AddOptional("ccy", string.Join(",", currencies));

        return ProcessOneRequestAsync<OkxAccountBalance>(GetUri("api/v5/account/balance"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve information on your positions. When the account is in net mode, net positions will be displayed, and when the account is in long/short mode, long or short positions will be displayed.
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="positionId">Position ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountPosition>>> GetPositionsAsync(
        OkxInstrumentType? instrumentType = null,
        string? instrumentId = null,
        string? positionId = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("instType", instrumentType);
        parameters.AddOptional("instId", instrumentId);
        parameters.AddOptional("posId", positionId);

        return ProcessListRequestAsync<OkxAccountPosition>(GetUri("api/v5/account/positions"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve the updated position data for the last 3 months. Return in reverse chronological order using utime.
    /// </summary>
    /// <param name="instrumentType">Instrument type</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="marginMode">Margin mode</param>
    /// <param name="type">The type of closing position. It is the latest type if there are several types for the same position.</param>
    /// <param name="positionId">Position ID</param>
    /// <param name="after">Pagination of data to return records earlier than the requested uTime, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records earlier than the requested uTime, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountPositionHistory>>> GetPositionsHistoryAsync(
        OkxInstrumentType? instrumentType = null,
        string? instrumentId = null,
        OkxAccountMarginMode? marginMode = null,
        OkxClosingPositionType? type = null,
        string? positionId = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetPositionsHistoryAsync(new OkxAccountPositionsHistoryRequest
        {
            InstrumentType = instrumentType,
            InstrumentId = instrumentId,
            MarginMode = marginMode,
            Type = type,
            PositionId = positionId,
            After = after,
            Before = before,
            Limit = limit
        }, ct);

    /// <summary>
    /// Retrieve positions history using a request model.
    /// </summary>
    /// <param name="request">Positions history request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountPositionHistory>>> GetPositionsHistoryAsync(OkxAccountPositionsHistoryRequest request, CancellationToken ct = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));

        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("instType", request.InstrumentType);
        parameters.AddOptionalEnum("mgnMode", request.MarginMode);
        parameters.AddOptionalEnum("type", request.Type);
        parameters.AddOptional("instId", request.InstrumentId);
        parameters.AddOptional("posId", request.PositionId);
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        return ProcessListRequestAsync<OkxAccountPositionHistory>(GetUri("api/v5/account/positions-history"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Get account and position risk
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountPositionRisk>>> GetPositionRiskAsync(OkxInstrumentType? instrumentType = null, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("instType", instrumentType);

        return ProcessListRequestAsync<OkxAccountPositionRisk>(GetUri("api/v5/account/account-position-risk"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve the bills of the account. The bill refers to all transaction records that result in changing the balance of an account. Pagination is supported, and the response is sorted with the most recent first. This endpoint can retrieve data from the last 7 days.
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT</param>
    /// <param name="currency">Currency</param>
    /// <param name="marginMode">Margin Mode</param>
    /// <param name="contractType">Contract Type</param>
    /// <param name="billType">Bill Type</param>
    /// <param name="billSubType">Bill Sub Type</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="begin">Filter with a begin timestamp. Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="end">Filter with an end timestamp. Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountBill>>> GetBillHistoryAsync(
        OkxInstrumentType? instrumentType = null,
        string? instrumentId = null,
        string? currency = null,
        OkxAccountMarginMode? marginMode = null,
        OkxContractType? contractType = null,
        OkxAccountBillType? billType = null,
        OkxAccountBillSubType? billSubType = null,
        long? after = null,
        long? before = null,
        long? begin = null,
        long? end = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetBillHistoryAsync(new OkxAccountBillQueryRequest
        {
            InstrumentType = instrumentType,
            InstrumentId = instrumentId,
            Currency = currency,
            MarginMode = marginMode,
            ContractType = contractType,
            BillType = billType,
            BillSubType = billSubType,
            After = after,
            Before = before,
            Begin = begin,
            End = end,
            Limit = limit
        }, ct);

    /// <summary>
    /// Retrieve bill history using a request model.
    /// </summary>
    /// <param name="request">Bill history request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountBill>>> GetBillHistoryAsync(OkxAccountBillQueryRequest request, CancellationToken ct = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("instType", request.InstrumentType);
        parameters.AddOptionalEnum("mgnMode", request.MarginMode);
        parameters.AddOptionalEnum("ctType", request.ContractType);
        parameters.AddOptionalEnum("type", request.BillType);
        parameters.AddOptionalEnum("subType", request.BillSubType);
        parameters.AddOptional("instId", request.InstrumentId);
        parameters.AddOptional("ccy", request.Currency);
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("begin", request.Begin?.ToOkxString());
        parameters.AddOptional("end", request.End?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        return ProcessListRequestAsync<OkxAccountBill>(GetUri("api/v5/account/bills"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve the account’s bills. The bill refers to all transaction records that result in changing the balance of an account. Pagination is supported, and the response is sorted with most recent first. This endpoint can retrieve data from the last 3 months.
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentId">Instrument ID, e.g. BTC-USDT</param>
    /// <param name="currency">Currency</param>
    /// <param name="marginMode">Margin Mode</param>
    /// <param name="contractType">Contract Type</param>
    /// <param name="billType">Bill Type</param>
    /// <param name="billSubType">Bill Sub Type</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="begin">Filter with a begin timestamp. Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="end">Filter with an end timestamp. Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountBill>>> GetBillArchiveAsync(
        OkxInstrumentType? instrumentType = null,
        string? instrumentId = null,
        string? currency = null,
        OkxAccountMarginMode? marginMode = null,
        OkxContractType? contractType = null,
        OkxAccountBillType? billType = null,
        OkxAccountBillSubType? billSubType = null,
        long? after = null,
        long? before = null,
        long? begin = null,
        long? end = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetBillArchiveAsync(new OkxAccountBillQueryRequest
        {
            InstrumentType = instrumentType,
            InstrumentId = instrumentId,
            Currency = currency,
            MarginMode = marginMode,
            ContractType = contractType,
            BillType = billType,
            BillSubType = billSubType,
            After = after,
            Before = before,
            Begin = begin,
            End = end,
            Limit = limit
        }, ct);

    /// <summary>
    /// Retrieve archived bills using a request model.
    /// </summary>
    /// <param name="request">Bill archive request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountBill>>> GetBillArchiveAsync(OkxAccountBillQueryRequest request, CancellationToken ct = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("instType", request.InstrumentType);
        parameters.AddOptionalEnum("mgnMode", request.MarginMode);
        parameters.AddOptionalEnum("ctType", request.ContractType);
        parameters.AddOptionalEnum("type", request.BillType);
        parameters.AddOptionalEnum("subType", request.BillSubType);
        parameters.AddOptional("instId", request.InstrumentId);
        parameters.AddOptional("ccy", request.Currency);
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("begin", request.Begin?.ToOkxString());
        parameters.AddOptional("end", request.End?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        return ProcessListRequestAsync<OkxAccountBill>(GetUri("api/v5/account/bills-archive"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Apply for bill data since 1 February, 2021 except for the current quarter.
    /// </summary>
    /// <param name="year">4 digits year</param>
    /// <param name="quarter">Quarter, valid value is Q1, Q2, Q3, Q4</param>
    /// <param name="billTypes">Optional bill type filter. Multiple values are supported.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxDownloadApplication>> ApplyBillDataAsync(int year, OkxQuarter quarter, IEnumerable<OkxAccountBillType>? billTypes = null, CancellationToken ct = default)
    {
        ValidateBillDataRequest(year, quarter);

        var parameters = new ParameterCollection
        {
            { "year", year.ToOkxString() }
        };
        parameters.AddEnum("quarter", quarter);
        parameters.AddOptional("type", FormatBillTypes(billTypes));

        return ProcessBooleanRequestAsync<OkxDownloadApplication>(GetUri("api/v5/account/bills-history-archive"), HttpMethod.Post, ct, bodyParameters: parameters);
    }

    /// <summary>
    /// Get bill data since 1 February, 2021 except for the current quarter.
    /// </summary>
    /// <param name="year">4 digits year</param>
    /// <param name="quarter">Quarter, valid value is Q1, Q2, Q3, Q4</param>
    /// <param name="billTypes">Optional bill type filter. Multiple values are supported.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxDownloadLink>> GetBillDataAsync(int year, OkxQuarter quarter, IEnumerable<OkxAccountBillType>? billTypes = null, CancellationToken ct = default)
    {
        ValidateBillDataRequest(year, quarter);

        var parameters = new ParameterCollection
        {
            { "year", year.ToOkxString() }
        };
        parameters.AddEnum("quarter", quarter);
        parameters.AddOptional("type", FormatBillTypes(billTypes));

        return ProcessOneRequestAsync<OkxDownloadLink>(GetUri("api/v5/account/bills-history-archive"), HttpMethod.Get, ct, true, queryParameters: parameters);
    }

    /// <summary>Current auto earn APR and shared quota, including currencies for which auto earn is off.</summary>
    public Task<RestCallResult<List<OkxAccountAutoEarnInfo>>> GetAutoEarnInfoAsync(
        string? currency = null, OkxAccountAutoEarnType? earnType = null, CancellationToken ct = default)
    {
        if (currency != null && string.IsNullOrWhiteSpace(currency)) throw new ArgumentException("Invalid currency.", nameof(currency));
        if (earnType.HasValue && !Enum.IsDefined(typeof(OkxAccountAutoEarnType), earnType.Value))
            throw new ArgumentOutOfRangeException(nameof(earnType));
        var query = new ParameterCollection();
        query.AddOptional("ccy", currency);
        query.AddOptionalEnum("earnType", earnType);
        return ProcessListRequestAsync<OkxAccountAutoEarnInfo>(GetUri("api/v5/account/auto-earn-info"), HttpMethod.Get, ct,
            signed: true, queryParameters: query);
    }

    /// <summary>Master key only. Shared Liquidity Booster program budgets for the current UTC+8 month, updated hourly.</summary>
    public Task<RestCallResult<List<OkxAccountLiquidityBoosterBudget>>> GetLiquidityBoosterBudgetAsync(CancellationToken ct = default)
        => ProcessListRequestAsync<OkxAccountLiquidityBoosterBudget>(GetUri("api/v5/account/liquidity-booster-budget"), HttpMethod.Get, ct, signed: true);

    /// <summary>
    /// Retrieve current account configuration.
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountConfiguration>> GetConfigurationAsync(CancellationToken ct = default)
    {
        return ProcessOneRequestAsync<OkxAccountConfiguration>(GetUri("api/v5/account/config"), HttpMethod.Get, ct, true);
    }

    private static string? FormatBillTypes(IEnumerable<OkxAccountBillType>? billTypes)
    {
        if (billTypes is null)
            return null;

        var values = billTypes
            .Select(x => MapConverter.GetString(x) ?? Convert.ToInt32(x, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct()
            .ToArray();

        return values.Length == 0 ? null : string.Join(",", values);
    }

    private static void ValidateBillDataRequest(int year, OkxQuarter quarter)
    {
        year.ValidateIntBetween(nameof(year), 1000, 9999);

        if (!Enum.IsDefined(typeof(OkxQuarter), quarter))
            throw new ArgumentOutOfRangeException(nameof(quarter), quarter, "Unknown quarter");
    }

    /// <summary>
    /// FUTURES and SWAP support both long/short mode and net mode. In net mode, users can only have positions in one direction; In long/short mode, users can hold positions in long and short directions.
    /// </summary>
    /// <param name="positionMode"></param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<OkxTradePositionMode?>> SetPositionModeAsync(OkxTradePositionMode positionMode, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddEnum("posMode", positionMode);

        var result = await ProcessOneRequestAsync<OkxAccountPositionModeContainer>(GetUri("api/v5/account/set-position-mode"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
        if (!result) return new RestCallResult<OkxTradePositionMode?>(result.Request, result.Response, result.Raw ?? "", result.Error);
        return new RestCallResult<OkxTradePositionMode?>(result.Request, result.Response, result.Data.Payload, result.Raw ?? "", result.Error);
    }

    /// <summary>
    /// There are 10 different scenarios for leverage setting:
    /// 1. Set leverage for MARGIN instruments under isolated-margin trade mode at pairs level.
    /// 2. Set leverage for MARGIN instruments under cross-margin trade mode and Single-currency margin account mode at pairs level.
    /// 3. Set leverage for MARGIN instruments under cross-margin trade mode and Multi-currency margin at currency level.
    /// 4. Set leverage for MARGIN instruments under cross-margin trade mode and Portfolio margin at currency level.
    /// 5. Set leverage for FUTURES instruments under cross-margin trade mode at underlying level.
    /// 6. Set leverage for FUTURES instruments under isolated-margin trade mode and buy/sell position mode at contract level.
    /// 7. Set leverage for FUTURES instruments under isolated-margin trade mode and long/short position mode at contract and position side level.
    /// 8. Set leverage for SWAP instruments under cross-margin trade at contract level.
    /// 9. Set leverage for SWAP instruments under isolated-margin trade mode and buy/sell position mode at contract level.
    /// 10. Set leverage for SWAP instruments under isolated-margin trade mode and long/short position mode at contract and position side level.
    /// 
    /// Note that the request parameter posSide is only required when margin mode is isolated in long/short position mode for FUTURES/SWAP instruments (see scenario 7 and 10 above).
    /// Please refer to the request examples on the right for each case.
    /// </summary>
    /// <param name="leverage">Leverage</param>
    /// <param name="currency">Currency</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="marginMode">Margin Mode</param>
    /// <param name="positionSide">Position Side</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountLeverage>>> SetLeverageAsync(
        decimal leverage,
        string? currency = null,
        string? instrumentId = null,
        OkxAccountMarginMode? marginMode = null,
        OkxTradePositionSide? positionSide = null,
        CancellationToken ct = default)
        => SetLeverageAsync(new OkxAccountSetLeverageRequest
        {
            Leverage = leverage,
            Currency = currency,
            InstrumentId = instrumentId,
            MarginMode = marginMode,
            PositionSide = positionSide
        }, ct);

    /// <summary>
    /// Set leverage using a request model.
    /// </summary>
    /// <param name="request">Set leverage request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountLeverage>>> SetLeverageAsync(OkxAccountSetLeverageRequest request, CancellationToken ct = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        if (!request.Leverage.HasValue || request.Leverage.Value < 1)
            throw new ArgumentException("Invalid Leverage", nameof(request));

        if (string.IsNullOrEmpty(request.Currency) && string.IsNullOrEmpty(request.InstrumentId))
            throw new ArgumentException("Either instId or ccy is required; if both are passed, instId will be used by default.", nameof(request));

        if (!request.MarginMode.HasValue)
            throw new ArgumentException("marginMode is required", nameof(request));

        var parameters = new ParameterCollection
        {
            { "lever", request.Leverage.Value.ToOkxString() }
        };
        parameters.AddEnum("mgnMode", request.MarginMode.Value);
        parameters.AddOptional("ccy", request.Currency);
        parameters.AddOptional("instId", request.InstrumentId);
        parameters.AddOptionalEnum("posSide", request.PositionSide);

        return ProcessListRequestAsync<OkxAccountLeverage>(GetUri("api/v5/account/set-leverage"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    private static void ValidateSizeInstruments(string instrumentId)
    {
        var ids = instrumentId?.Split(',');
        if (ids is null || ids.Length > 5 || ids.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Supply one to five comma-separated instrument IDs.", nameof(instrumentId));
    }

    /// <summary>
    /// Maximum placement size. FUTURES/SWAP long/short mode uses distinct long and short limits. Cross derivatives in Portfolio Margin are unsupported.
    /// </summary>
    /// <param name="instrumentId">One to five comma-separated instruments of the same type.</param>
    /// <param name="tradeMode">Trade Mode</param>
    /// <param name="currency">Currency</param>
    /// <param name="price">Price</param>
    /// <param name="leverage">Leverage for instrument</param>
    /// <param name="tradeQuoteCurrency">The quote currency used for trading. Only applicable to SPOT. The default value is the quote currency of the instId, for example: for BTC-USD, the default is USD.</param>
    /// <param name="outcome">Event contract outcome side. Only applicable to EVENTS; defaults to yes on OKX when omitted.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountMaximumOrderQuantity>>> GetMaximumOrderQuantityAsync(
        string instrumentId,
        OkxTradeMode tradeMode,
        string? currency = null,
        decimal? price = null,
        decimal? leverage = null,
        string? tradeQuoteCurrency = null,
        OkxTradeEventOutcome? outcome = null,
        CancellationToken ct = default)
    {
        ValidateSizeInstruments(instrumentId);
        var parameters = new ParameterCollection
        {
            { "instId", instrumentId }
        };
        parameters.AddEnum("tdMode", tradeMode);
        parameters.AddOptional("ccy", currency);
        parameters.AddOptional("px", price?.ToOkxString());
        parameters.AddOptional("leverage", leverage?.ToOkxString());
        parameters.AddOptional("tradeQuoteCcy", tradeQuoteCurrency);
        parameters.AddOptionalEnum("outcome", outcome);

        return ProcessListRequestAsync<OkxAccountMaximumOrderQuantity>(GetUri("api/v5/account/max-size"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Get Maximum Available Tradable Amount
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="tradeMode">Trade Mode</param>
    /// <param name="currency">Currency</param>
    /// <param name="price">The available amount corresponds to price of close position. Only applicable to reduceOnly MARGIN.</param>
    /// <param name="reduceOnly">Reduce Only</param>
    /// <param name="tradeQuoteCurrency">The quote currency used for trading. Only applicable to SPOT. The default value is the quote currency of the instId, for example: for BTC-USD, the default is USD.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountMaximumAvailableAmount>>> GetMaximumAvailableAmountAsync(
        string instrumentId,
        OkxTradeMode tradeMode,
        string? currency = null,
        decimal? price = null,
        bool? reduceOnly = null,
        string? tradeQuoteCurrency = null,
        CancellationToken ct = default)
    {
        ValidateSizeInstruments(instrumentId);
        var parameters = new ParameterCollection
        {
            { "instId", instrumentId }
        };
        parameters.AddOptional("ccy", currency);
        parameters.AddEnum("tdMode", tradeMode);
        parameters.AddOptional("reduceOnly", reduceOnly);
        parameters.AddOptional("px", price?.ToOkxString());
        parameters.AddOptional("tradeQuoteCcy", tradeQuoteCurrency);

        return ProcessListRequestAsync<OkxAccountMaximumAvailableAmount>(GetUri("api/v5/account/max-avail-size"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Increase or decrease the margin of the isolated position.
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="positionSide">Position Side</param>
    /// <param name="type">Type</param>
    /// <param name="amount">Amount</param>
    /// <param name="currency">Currency, only applicable to MARGIN（Manual transfers and Quick Margin Mode</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountMarginBalance>>> SetMarginBalanceAsync(
        string instrumentId,
        OkxTradePositionSide positionSide,
        OkxAccountMarginAddReduce type,
        decimal amount,
        string? currency = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "instId", instrumentId },
            { "amt", amount.ToOkxString() }
        };
        parameters.AddEnum("posSide", positionSide);
        parameters.AddEnum("type", type);
        parameters.AddOptional("ccy", currency);

        return ProcessListRequestAsync<OkxAccountMarginBalance>(GetUri("api/v5/account/position/margin-balance"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Get Leverage
    /// </summary>
    /// <param name="instrumentIds">Single instrument ID or multiple instrument IDs (no more than 20) separated with comma</param>
    /// <param name="marginMode">Margin Mode</param>
    /// <param name="currencies">Currency，used for getting leverage of currency level. Applicable to cross MARGIN of Spot mode/Multi-currency margin/Portfolio margin. Supported single currency or multiple currencies (no more than 20) separated with comma.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountLeverage>>> GetLeverageAsync(
        string instrumentIds,
        OkxAccountMarginMode marginMode,
        string? currencies = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "instId", instrumentIds }
        };
        parameters.AddEnum("mgnMode", marginMode);
        parameters.AddOptional("ccy", currencies);

        return ProcessListRequestAsync<OkxAccountLeverage>(GetUri("api/v5/account/leverage-info"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Get leverage estimated info
    /// </summary>
    /// <param name="instrumentType">Instrument type</param>
    /// <param name="marginMode">Margin mode</param>
    /// <param name="leverage">Leverage</param>
    /// <param name="instrumentId">Instrument ID，e.g. BTC-USDT</param>
    /// <param name="currency">Currency used for margin, e.g. BTC</param>
    /// <param name="positionSide">For long/short mode, specify Long or Short for the corresponding position tier.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountLeverageEstimatedInformation>>> GetLeverageEstimatedInformationAsync(
        OkxInstrumentType instrumentType,
        OkxAccountMarginMode marginMode,
        decimal leverage,
        string? instrumentId = null,
        string? currency = null,
        OkxTradePositionSide? positionSide = null,
        CancellationToken ct = default)
    {
        if (instrumentType is not (OkxInstrumentType.Margin or OkxInstrumentType.Swap or OkxInstrumentType.Futures))
            throw new ArgumentOutOfRangeException(nameof(instrumentType));
        if (marginMode is not (OkxAccountMarginMode.Cross or OkxAccountMarginMode.Isolated))
            throw new ArgumentOutOfRangeException(nameof(marginMode));
        if ((instrumentType != OkxInstrumentType.Margin || marginMode == OkxAccountMarginMode.Isolated) && string.IsNullOrWhiteSpace(instrumentId))
            throw new ArgumentException("Instrument ID is required.", nameof(instrumentId));
        var parameters = new ParameterCollection
        {
            { "lever", leverage.ToOkxString() }
        };
        parameters.AddEnum("instType", instrumentType);
        parameters.AddEnum("mgnMode", marginMode);
        parameters.AddOptional("instId", instrumentId);
        parameters.AddOptional("ccy", currency);
        parameters.AddOptionalEnum("posSide", positionSide);

        return ProcessListRequestAsync<OkxAccountLeverageEstimatedInformation>(GetUri("api/v5/account/adjust-leverage-info"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Get the maximum loan of instrument
    /// </summary>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="marginMode">Margin Mode</param>
    /// <param name="currency">Margin Currency</param>
    /// <param name="marginCurrency">Margin Currency</param>
    /// <param name="tradeQuoteCurrency">The quote currency for trading. Only applicable to SPOT. The default value is the quote currency of instId, e.g.USD for BTC-USD.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountMaximumLoanAmount>>> GetMaximumLoanAmountAsync(
        OkxAccountMarginMode marginMode,
        string? instrumentId = null,
        string? currency = null,
        string? marginCurrency = null,
        string? tradeQuoteCurrency = null,
        CancellationToken ct = default)
        => GetMaximumLoanAmountAsync(new OkxAccountMaximumLoanAmountRequest
        {
            MarginMode = marginMode,
            InstrumentId = instrumentId,
            Currency = currency,
            MarginCurrency = marginCurrency,
            TradeQuoteCurrency = tradeQuoteCurrency
        }, ct);

    /// <summary>
    /// Get maximum loan amount using a request model.
    /// </summary>
    /// <param name="request">Maximum loan amount request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountMaximumLoanAmount>>> GetMaximumLoanAmountAsync(OkxAccountMaximumLoanAmountRequest request, CancellationToken ct = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        if (!request.MarginMode.HasValue) throw new ArgumentException("MarginMode is required.", nameof(request));

        var parameters = new ParameterCollection();
        parameters.AddEnum("mgnMode", request.MarginMode.Value);
        parameters.AddOptional("instId", request.InstrumentId);
        parameters.AddOptional("ccy", request.Currency);
        parameters.AddOptional("mgnCcy", request.MarginCurrency);
        parameters.AddOptional("tradeQuoteCcy", request.TradeQuoteCurrency);

        return ProcessListRequestAsync<OkxAccountMaximumLoanAmount>(GetUri("api/v5/account/max-loan"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Get Fee Rates
    /// </summary>
    /// <param name="instrumentType">Instrument Type</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="instrumentFamily">Instrument family</param>
    /// <param name="groupId">Instrument trading fee group ID. 
    /// Only one of groupId and instId/instFamily can be passed in
    /// Users can use instruments endpoint to fetch the mapping of an instrument ID and its trading fee group ID</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountFeeRate>> GetFeeRatesAsync(
        OkxInstrumentType instrumentType,
        string? instrumentId = null,
        string? instrumentFamily = null,
        string? groupId = null,
        CancellationToken ct = default)
    {
        if (instrumentType.IsNotIn(
            OkxInstrumentType.Spot,
            OkxInstrumentType.Margin,
            OkxInstrumentType.Swap,
            OkxInstrumentType.Futures,
            OkxInstrumentType.Option,
            OkxInstrumentType.Events))
            throw new ArgumentException("Unsupported instrument type.", nameof(instrumentType));

        if (!string.IsNullOrWhiteSpace(instrumentId) &&
            instrumentType.IsNotIn(OkxInstrumentType.Spot, OkxInstrumentType.Margin))
            throw new ArgumentException("Instrument ID is only applicable to Spot or Margin fee rates.", nameof(instrumentId));

        if (!string.IsNullOrWhiteSpace(instrumentFamily) &&
            instrumentType.IsNotIn(OkxInstrumentType.Futures, OkxInstrumentType.Swap, OkxInstrumentType.Option))
            throw new ArgumentException("Instrument family is only applicable to Futures, Swap, or Option fee rates.", nameof(instrumentFamily));

        if (!string.IsNullOrWhiteSpace(groupId) &&
            (!string.IsNullOrWhiteSpace(instrumentId) || !string.IsNullOrWhiteSpace(instrumentFamily)))
            throw new ArgumentException("Group ID cannot be combined with instrument ID or instrument family.", nameof(groupId));

        var parameters = new ParameterCollection();
        parameters.AddEnum("instType", instrumentType);
        parameters.AddOptional("instId", instrumentId);
        parameters.AddOptional("instFamily", instrumentFamily);
        parameters.AddOptional("groupId", groupId);

        return ProcessOneRequestAsync<OkxAccountFeeRate>(GetUri("api/v5/account/trade-fee"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Get interest-accrued
    /// </summary>
    /// <param name="type">Loan type</param>
    /// <param name="instrumentId">Instrument ID</param>
    /// <param name="currency">Currency</param>
    /// <param name="marginMode">Margin Mode</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts, Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100; the default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountInterestAccrued>>> GetInterestAccruedAsync(
        OkxAccountLoanType? type = null,
        string? currency = null,
        string? instrumentId = null,
        OkxAccountMarginMode? marginMode = null,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetInterestAccruedAsync(new OkxAccountInterestAccruedRequest
        {
            Type = type,
            Currency = currency,
            InstrumentId = instrumentId,
            MarginMode = marginMode,
            After = after,
            Before = before,
            Limit = limit
        }, ct);

    /// <summary>
    /// Get interest accrued using a request model.
    /// </summary>
    /// <param name="request">Interest accrued request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountInterestAccrued>>> GetInterestAccruedAsync(OkxAccountInterestAccruedRequest request, CancellationToken ct = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));

        request.Limit.ValidateIntBetween(nameof(request.Limit), 1, 100);
        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("type", request.Type);
        parameters.AddOptional("ccy", request.Currency);
        parameters.AddOptional("instId", request.InstrumentId);
        parameters.AddOptionalEnum("mgnMode", request.MarginMode);
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        return ProcessListRequestAsync<OkxAccountInterestAccrued>(GetUri("api/v5/account/interest-accrued"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Get the user's current leveraged currency borrowing interest rate
    /// </summary>
    /// <param name="currency">Currency</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountInterestRate>>> GetInterestRateAsync(
        string? currency = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptional("ccy", currency);

        return ProcessListRequestAsync<OkxAccountInterestRate>(GetUri("api/v5/account/interest-rate"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Set the fee type.
    /// </summary>
    /// <param name="feeType">Fee type</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<OkxAccountFeeType?>> SetFeeTypeAsync(OkxAccountFeeType feeType, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddEnum("feeType", feeType);

        var result = await ProcessOneRequestAsync<OkxAccountFeeTypeContainer>(GetUri("api/v5/account/set-fee-type"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
        if (!result) return new RestCallResult<OkxAccountFeeType?>(result.Request, result.Response, result.Raw ?? "", result.Error);
        return new RestCallResult<OkxAccountFeeType?>(result.Request, result.Response, result.Data.Payload, result.Raw ?? "", result.Error);
    }

    /// <summary>
    /// Set the display type of Greeks.
    /// </summary>
    /// <param name="greeksType">Display type of Greeks.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<OkxAccountGreeksType?>> SetGreeksAsync(OkxAccountGreeksType greeksType, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddEnum("greeksType", greeksType);

        var result = await ProcessOneRequestAsync<OkxAccountGreeksTypeContainer>(GetUri("api/v5/account/set-greeks"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
        if (!result) return new RestCallResult<OkxAccountGreeksType?>(result.Request, result.Response, result.Raw ?? "", result.Error);
        return new RestCallResult<OkxAccountGreeksType?>(result.Request, result.Response, result.Data.Payload, result.Raw ?? "", result.Error);
    }

    /// <summary>
    /// You can set the currency margin and futures/perpetual Isolated margin trading mode
    /// </summary>
    /// <param name="instrumentType">Instrument type</param>
    /// <param name="marginMode">Isolated margin trading settings</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    /// <exception cref="ArgumentException"></exception>
    public async Task<RestCallResult<OkxAccountIsolatedMarginMode?>> SetIsolatedMarginModeAsync(OkxInstrumentType instrumentType, OkxAccountIsolatedMarginMode marginMode, CancellationToken ct = default)
    {
        if (!instrumentType.IsIn(OkxInstrumentType.Margin, OkxInstrumentType.Contracts)) throw new ArgumentException("Only Margin and Contracts allowed", nameof(instrumentType));
        var parameters = new ParameterCollection();
        parameters.AddEnum("isoMode", marginMode);
        parameters.AddEnum("type", instrumentType);

        var result = await ProcessOneRequestAsync<OkxAccountIsolatedMarginModeContainer>(GetUri("api/v5/account/set-isolated-mode"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
        if (!result) return new RestCallResult<OkxAccountIsolatedMarginMode?>(result.Request, result.Response, result.Raw ?? "", result.Error);
        return new RestCallResult<OkxAccountIsolatedMarginMode?>(result.Request, result.Response, result.Data.Payload, result.Raw ?? "", result.Error);
    }

    /// <summary>
    /// Retrieve the maximum transferable amount.
    /// </summary>
    /// <param name="currency">Currency</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountWithdrawalAmount>>> GetMaximumWithdrawalsAsync(
        string? currency = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptional("ccy", currency);

        return ProcessListRequestAsync<OkxAccountWithdrawalAmount>(GetUri("api/v5/account/max-withdrawal"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Get account risk state
    /// Only applicable to Portfolio margin account
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountRiskState>> GetRiskStateAsync(CancellationToken ct = default)
    {
        return ProcessOneRequestAsync<OkxAccountRiskState>(GetUri("api/v5/account/risk-state"), HttpMethod.Get, ct, signed: true);
    }

    /// <summary>
    /// Get borrow interest and limit
    /// </summary>
    /// <param name="type">Loan type</param>
    /// <param name="currency">Loan currency, e.g. BTC</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountInterestLimits>>> GetInterestLimitsAsync(
    OkxAccountLoanType? type = null,
    string? currency = null,
    CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("type", type);
        parameters.AddOptional("ccy", currency);

        return ProcessListRequestAsync<OkxAccountInterestLimits>(GetUri("api/v5/account/interest-limits"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Only applicable to Spot mode (enabled borrowing)
    /// </summary>
    /// <param name="side">Side</param>
    /// <param name="currency">Currency, e.g. BTC</param>
    /// <param name="amount">Amount</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountBorrowRepay>> ManualBorrowRepayAsync(string side, string currency, decimal amount, CancellationToken ct = default)
    {
        if (side == "borrow") return ManualBorrowAsync(currency, amount, ct);
        if (side == "repay") return ManualRepayAsync(currency, amount, ct);

        throw new ArgumentException("Invalid side", nameof(side));
    }

    /// <summary>
    /// Only applicable to Spot mode (enabled borrowing)
    /// </summary>
    /// <param name="currency">Currency, e.g. BTC</param>
    /// <param name="amount">Amount</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountBorrowRepay>> ManualBorrowAsync(string currency, decimal amount, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "ccy", currency },
            { "side", "borrow" },
            { "amt", amount.ToOkxString() }
        };

        return ProcessOneRequestAsync<OkxAccountBorrowRepay>(GetUri("api/v5/account/spot-manual-borrow-repay"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Only applicable to Spot mode (enabled borrowing)
    /// </summary>
    /// <param name="currency">Currency, e.g. BTC</param>
    /// <param name="amount">Amount</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountBorrowRepay>> ManualRepayAsync(string currency, decimal amount, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "ccy", currency },
            { "side", "repay" },
            { "amt", amount.ToOkxString() }
        };

        return ProcessOneRequestAsync<OkxAccountBorrowRepay>(GetUri("api/v5/account/spot-manual-borrow-repay"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Only applicable to Spot mode (enabled borrowing)
    /// </summary>
    /// <param name="autoRepay">Whether auto repay is allowed or not under Spot mode</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<bool?>> SetAutoRepayAsync(bool autoRepay, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "autoRepay", autoRepay }
        };

        var result = await ProcessBooleanRequestAsync<OkxAccountAutoRepayContainer>(GetUri("api/v5/account/set-auto-repay"), HttpMethod.Post, ct, bodyParameters: parameters, requested: autoRepay).ConfigureAwait(false);
        return result.As(result.Data?.Payload);
    }

    /// <summary>
    /// Retrieve the borrow/repay history under Spot mode
    /// </summary>
    /// <param name="currency">Currency, e.g. BTC</param>
    /// <param name="type">Event type
    /// auto_borrow
    /// auto_repay
    /// manual_borrow
    /// manual_repay</param>
    /// <param name="after">Pagination of data to return records earlier than the requested ts (included), Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="before">Pagination of data to return records newer than the requested ts(included), Unix timestamp format in milliseconds, e.g. 1597026383085</param>
    /// <param name="limit">Number of results per request. The maximum is 100. The default is 100.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountBorrowRepayHistory>>> GetBorrowRepayHistoryAsync(
        string currency,
        string type,
        long? after = null,
        long? before = null,
        int limit = 100,
        CancellationToken ct = default)
        => GetBorrowRepayHistoryAsync(new OkxAccountBorrowRepayHistoryRequest
        {
            Currency = currency,
            Type = type,
            After = after,
            Before = before,
            Limit = limit
        }, ct);

    /// <summary>
    /// Retrieve borrow/repay history using a request model.
    /// </summary>
    /// <param name="request">Borrow/repay history request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountBorrowRepayHistory>>> GetBorrowRepayHistoryAsync(OkxAccountBorrowRepayHistoryRequest request, CancellationToken ct = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        if (string.IsNullOrWhiteSpace(request.Currency)) throw new ArgumentException("Currency is required.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.Type)) throw new ArgumentException("Type is required.", nameof(request));

        var parameters = new ParameterCollection();
        parameters.AddOptional("ccy", request.Currency);
        parameters.AddOptional("type", request.Type);
        parameters.AddOptional("after", request.After?.ToOkxString());
        parameters.AddOptional("before", request.Before?.ToOkxString());
        parameters.AddOptional("limit", request.Limit.ToOkxString());

        return ProcessListRequestAsync<OkxAccountBorrowRepayHistory>(GetUri("api/v5/account/spot-borrow-repay-history"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Calculates portfolio margin information for virtual position/assets or current position of the user.
    /// You can add up to 200 virtual positions and 200 virtual assets in one request.
    /// </summary>
    /// <param name="accountLevel">Switch to account mode</param>
    /// <param name="importExisting">Whether import existing positions and assets. The default is true</param>
    /// <param name="leverage">Cross margin leverage in Multi-currency margin mode, the default is 1. If the allowed leverage is exceeded, set according to the maximum leverage. Only applicable to Multi-currency margin</param>
    /// <param name="simulatedPositions">List of simulated positions</param>
    /// <param name="simulatedAssets">List of simulated assets</param>
    /// <param name="greeksType">Greeks type</param>
    /// <param name="volatilityPercentage">Price volatility percentage, indicating what this price change means towards each of the values. In decimal form, range -0.99 ~ 1, in 0.01 increment. Default 0</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountPositionBuilder>>> PositionBuilderAsync(
        OkxAccountMode? accountLevel = null,
        bool importExisting = true,
        decimal? leverage = null,
        IEnumerable<OkxAccountSimulatedPositionRequest>? simulatedPositions = null,
        IEnumerable<OkxAccountSimulatedAssetRequest>? simulatedAssets = null,
        OkxAccountGreeksType? greeksType = OkxAccountGreeksType.BlackScholesGreeksInDollars,
        decimal? volatilityPercentage = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("acctLv", accountLevel);
        parameters.AddOptional("inclRealPosAndEq", importExisting);
        parameters.AddOptional("lever", leverage?.ToOkxString());
        if (simulatedPositions != null) parameters.Add("simPos", BodyArray(simulatedPositions, item => item with { }));
        if (simulatedAssets != null) parameters.Add("simAsset", BodyArray(simulatedAssets, item => item with { }));
        parameters.AddOptionalEnum("greeksType", greeksType);
        parameters.AddOptional("idxVol", volatilityPercentage?.ToOkxString());

        return ProcessListRequestAsync<OkxAccountPositionBuilder>(GetUri("api/v5/account/position-builder"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Position builder trend graph
    /// </summary>
    /// <param name="importExisting">Whether to import existing positions and assets. The default is true</param>
    /// <param name="simulatedPositions">List of simulated positions</param>
    /// <param name="simulatedAssets">	List of simulated assets. When inclRealPosAndEq is true, only real assets are considered and virtual assets are ignored</param>
    /// <param name="simulatedMmr">MMR configuration</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountPositionBuilderGraph>>> PositionBuilderAsync(
        bool? importExisting = null,
        IEnumerable<OkxAccountSimulatedPositionRequest>? simulatedPositions = null,
        IEnumerable<OkxAccountSimulatedAssetRequest>? simulatedAssets = null,
        OkxAccountSimulatedMmrRequest? simulatedMmr = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptional("inclRealPosAndEq", importExisting);
        if (simulatedPositions != null) parameters.Add("simPos", BodyArray(simulatedPositions, item => item with { }));
        if (simulatedAssets != null) parameters.Add("simAsset", BodyArray(simulatedAssets, item => item with { }));
        parameters.AddOptional("type", "mmr");
        parameters.AddOptional("mmrConfig", simulatedMmr);

        return ProcessListRequestAsync<OkxAccountPositionBuilderGraph>(GetUri("api/v5/account/position-builder-graph"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Set risk offset amount. This does not represent the actual spot risk offset amount. Only applicable to Portfolio Margin Mode.
    /// </summary>
    /// <param name="currency">Currency</param>
    /// <param name="spotRiskOffsetAmount">Spot risk offset amount defined by users</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountRiskOffsetAmount>> SetRiskOffsetAmountAsync(
        string currency,
        decimal spotRiskOffsetAmount,
    CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "ccy", currency },
            { "clSpotInUseAmt", spotRiskOffsetAmount.ToOkxString() }
        };

        return ProcessOneRequestAsync<OkxAccountRiskOffsetAmount>(GetUri("api/v5/account/set-riskOffset-amt"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Retrieve a greeks list of all assets in the account.
    /// </summary>
    /// <param name="currency">Single currency, e.g. BTC.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountGreeks>>> GetGreeksAsync(
    string? currency = null,
    CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptional("ccy", currency);

        return ProcessListRequestAsync<OkxAccountGreeks>(GetUri("api/v5/account/greeks"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Retrieve cross position limitation of SWAP/FUTURES/OPTION under Portfolio margin mode.
    /// </summary>
    /// <param name="instrumentType">Instrument type</param>
    /// <param name="instrumentFamily">Single instrument family or instrument families (no more than 5) separated with comma. Either uly or instFamily is required. If both are passed, instFamily will be used.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountPositionTiers>>> GetPositionTiersAsync(
    OkxInstrumentType instrumentType,
    string? instrumentFamily = null,
    CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("instType", instrumentType);
        parameters.AddOptional("instFamily", instrumentFamily);

        return ProcessListRequestAsync<OkxAccountPositionTiers>(GetUri("api/v5/account/position-tiers"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Activate option
    /// </summary>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxTimestamp>> ActivateOptionAsync(CancellationToken ct = default)
    {
        return ProcessOneRequestAsync<OkxTimestamp>(GetUri("api/v5/account/activate-option"), HttpMethod.Post, ct, signed: true);
    }

    /// <summary>
    /// Set auto loan
    /// Only applicable to Multi-currency margin and Portfolio margin
    /// </summary>
    /// <param name="autoLoan">Whether to automatically make loans. Valid values are true, false. The default is true</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<bool?>> SetAutoLoanAsync(bool autoLoan, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "autoLoan", autoLoan }
        };

        var result = await ProcessBooleanRequestAsync<OkxAccountAutoLoanContainer>(GetUri("api/v5/account/set-auto-loan"), HttpMethod.Post, ct, bodyParameters: parameters, requested: autoLoan).ConfigureAwait(false);
        return result.As(result.Data?.Payload);
    }

    /// <summary>
    /// Pre-set the required information for account mode switching. When switching from Portfolio margin mode back to Spot and futures mode / Multi-currency margin mode, and if there are existing cross-margin contract positions, it is mandatory to pre-set leverage.
    /// If the user does not follow the required settings, they will receive an error message during the pre-check or when setting the account mode.
    /// </summary>
    /// <param name="accountMode">Account mode</param>
    /// <param name="leverage"></param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountPresetMode>> SwitchPresetAccountModeAsync(
        OkxAccountMode accountMode,
        decimal? leverage = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddEnum("acctLv", accountMode);
        parameters.AddOptional("lever", leverage);

        return ProcessOneRequestAsync<OkxAccountPresetMode>(GetUri("api/v5/account/account-level-switch-preset"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Retrieve precheck information for account mode switching.
    /// </summary>
    /// <param name="accountMode">Account mode</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountPrecheckMode>> PrecheckAccountModeSwitchAsync(
    OkxAccountMode accountMode,
    CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddEnum("acctLv", accountMode);

        return ProcessOneRequestAsync<OkxAccountPrecheckMode>(GetUri("api/v5/account/set-account-switch-precheck"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Set account mode
    /// You need to set on the Web/App for the first set of every account mode.
    /// </summary>
    /// <param name="accountLevel">Account mode</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<OkxAccountMode?>> SetLevelAsync(OkxAccountMode accountLevel, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptionalEnum("acctLv", accountLevel);

        var result = await ProcessOneRequestAsync<OkxAccountModeContainer>(GetUri("api/v5/account/set-account-level"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
        if (!result) return new RestCallResult<OkxAccountMode?>(result.Request, result.Response, result.Raw ?? "", result.Error);
        return new RestCallResult<OkxAccountMode?>(result.Request, result.Response, result.Data.Payload, result.Raw ?? "", result.Error);
    }

    /// <summary>
    /// Set collateral assets
    /// </summary>
    /// <param name="type">Type</param>
    /// <param name="collateralEnabled">Whether or not set the assets to be collateral</param>
    /// <param name="currencies">Currency list, e.g. ["BTC","ETH"]. If type = custom, the parameter is required.</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountCollateralAssets>> SetCollateralAssetsAsync(
        OkxAccountCollateralAssetsMode type,
        bool collateralEnabled,
        IEnumerable<string>? currencies = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddEnum("type", type);
        parameters.Add("collateralEnabled", collateralEnabled);
        if (type == OkxAccountCollateralAssetsMode.Custom)
            parameters.Add("ccyList", BodyArray(currencies ?? throw new ArgumentNullException(nameof(currencies)), requiredField: nameof(currencies)));
        else if (currencies != null) parameters.Add("ccyList", BodyArray(currencies));

        return ProcessOneRequestAsync<OkxAccountCollateralAssets>(GetUri("api/v5/account/set-collateral-assets"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Retrieve collateral assets
    /// </summary>
    /// <param name="currency">Single currency or multiple currencies (no more than 20) separated with comma, e.g. "BTC" or "BTC,ETH".</param>
    /// <param name="collateralEnabled">Whether or not to be a collateral asset</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountCollateralAsset>>> GetCollateralAssetsAsync(
        string? currency = null,
        bool? collateralEnabled = null,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptional("ccy", currency);
        parameters.AddOptional("collateralEnabled", collateralEnabled);

        return ProcessListRequestAsync<OkxAccountCollateralAsset>(GetUri("api/v5/account/collateral-assets"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Reset MMP Status
    /// You can unfreeze by this endpoint once MMP is triggered.
    /// Only applicable to Option in Portfolio Margin mode, and MMP privilege is required.
    /// </summary>
    /// <param name="instrumentFamily">Instrument family</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public async Task<RestCallResult<bool?>> ResetMmpAsync(string instrumentFamily, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(instrumentFamily))
            throw new ArgumentException("Instrument family is required.", nameof(instrumentFamily));
        var parameters = new ParameterCollection
        {
            { "instType", "OPTION" },
            { "instFamily", instrumentFamily }
        };

        var result = await ProcessBooleanRequestAsync<OkxBooleanResponse>(GetUri("api/v5/account/mmp-reset"), HttpMethod.Post, ct, bodyParameters: parameters).ConfigureAwait(false);
        return result.As(result.Data?.Result);
    }

    /// <summary>
    /// Set MMP
    /// This endpoint is used to set MMP configure
    /// Only applicable to Option in Portfolio Margin mode, and MMP privilege is required.
    /// 
    /// What is MMP?
    /// Market Maker Protection (MMP) is an automated mechanism for market makers to pull their quotes when their executions exceed a certain threshold(`qtyLimit`) within a certain time frame(`timeInterval`). Once mmp is triggered, any pre-existing mmp pending orders(`mmp` and `mmp_and_post_only` orders) will be automatically canceled, and new orders tagged as MMP will be rejected for a specific duration(`frozenInterval`), or until manual reset by makers.
    /// 
    /// How to enable MMP?
    /// Please send an email to institutional@okx.com or contact your business development (BD) manager to apply for MMP. The initial threshold will be upon your request.
    /// </summary>
    /// <param name="instrumentFamily">Instrument family</param>
    /// <param name="timeInterval">Time window (ms). MMP interval where monitoring is done. "0" means disable MMP</param>
    /// <param name="frozenInterval">Frozen period (ms). "0" means the trade will remain frozen until you request "Reset MMP Status" to unfrozen</param>
    /// <param name="quantityLimit">Trade qty limit in number of contracts. Must be > 0</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountMmpConfiguration>> SetMmpAsync(string instrumentFamily, int timeInterval, int frozenInterval, int quantityLimit, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "instFamily", instrumentFamily },
            { "timeInterval", timeInterval.ToOkxString() },
            { "frozenInterval", frozenInterval.ToOkxString() },
            { "qtyLimit", quantityLimit.ToOkxString() },
        };

        return ProcessOneRequestAsync<OkxAccountMmpConfiguration>(GetUri("api/v5/account/mmp-config"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// GET MMP Config
    /// This endpoint is used to get MMP configure information
    /// Only applicable to Option in Portfolio Margin mode, and MMP privilege is required.
    /// </summary>
    /// <param name="instrumentFamily">Instrument Family</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountMmpConfigurationData>> GetMmpAsync(string instrumentFamily, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "instFamily", instrumentFamily },
        };

        return ProcessOneRequestAsync<OkxAccountMmpConfigurationData>(GetUri("api/v5/account/mmp-config"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Only applicable to users with a trading level greater than or equal to VIP6, and can only be called through the API Key of the master account.
    /// Moves positions between different accounts under the same master account. Margin trading positions are not supported. TradeFi positions, including equity perpetuals/XPerp, are supported.
    /// Success requires a matching filled transfer and both sides of every leg. Inspect any returned data
    /// and reconcile uncertain outcomes with OKX before attempting another transfer.
    /// </summary>
    /// <param name="request">Move Position Request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountMovePosition>> MovePositionsAsync(OkxAccountMovePositionRequest request, CancellationToken ct = default)
    {
        if (request == null)
            throw new ArgumentNullException(nameof(request));
        if (ct.IsCancellationRequested)
            return Task.FromResult(new RestCallResult<OkxAccountMovePosition>(new CancellationRequestedError()));

        // The iterator can also mutate the original account names or client ID.
        request = request with { };
        if (string.IsNullOrWhiteSpace(request.FromAccount))
            throw new ArgumentException("Source account is required.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.ToAccount))
            throw new ArgumentException("Destination account is required.", nameof(request));
        if (string.Equals(request.FromAccount, request.ToAccount, StringComparison.Ordinal))
            throw new ArgumentException("Source and destination accounts must be different.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.ClientOrderId) ||
            !Regex.IsMatch(request.ClientOrderId, @"\A[A-Za-z0-9]{1,32}\z", RegexOptions.CultureInvariant))
            throw new ArgumentException("Client ID must contain 1 to 32 alphanumeric characters.", nameof(request));

        var legs = new List<OkxAccountMovePositionLegRequest>();
        foreach (var leg in request.Legs ?? [])
        {
            if (legs.Count == 30)
                throw new ArgumentException("Move positions supports at most 30 legs.", nameof(request));
            if (leg?.From is null || leg.To is null || string.IsNullOrWhiteSpace(leg.From.PositionId) ||
                string.IsNullOrEmpty(leg.From.Quantity))
                throw new ArgumentException("Each leg requires source position details and destination settings.", nameof(request));

            var from = leg.From with { };
            var to = leg.To with { };
            OkxOrderInput.ValidateQuantity(from.Quantity, nameof(from.Quantity));
            if (from.Side is not (OkxTradeOrderSide.Buy or OkxTradeOrderSide.Sell))
                throw new ArgumentException("Specify the source trade side: buy or sell.", nameof(request));
            if (to.TradeMode is not (null or OkxTradeMode.Cross or OkxTradeMode.Isolated) ||
                to.PositionSide is not (null or OkxTradePositionSide.Net or OkxTradePositionSide.Long or OkxTradePositionSide.Short))
                throw new ArgumentException("Invalid destination trade mode or position side.", nameof(request));
            legs.Add(new() { From = from, To = to });
        }
        if (legs.Count == 0) throw new ArgumentException("Supply at least one position.", nameof(request));
        request.Legs = legs;
        return SendMovePositionsAsync(request, ct);
    }

    /// <summary>
    /// Retrieve pending or filled moves from the last three days using a VIP6 or higher master-account key.
    /// A missing record does not establish failure.
    /// </summary>
    /// <param name="blockTradeId">BlockTdId generated by the system</param>
    /// <param name="clientOrderId">Client-supplied ID. A combination of case-sensitive alphanumerics, all numbers, or all letters of up to 32 characters.</param>
    /// <param name="state">Positions transfer state, filled pending</param>
    /// <param name="begin">Filter with a begin timestamp. Unix timestamp format in milliseconds (inclusive)</param>
    /// <param name="end">Filter with an end timestamp. Unix timestamp format in milliseconds (inclusive)</param>
    /// <param name="limit">Number of results per request. The maximum and default are both 100</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<List<OkxAccountMovePosition>>> GetMovePositionsHistoryAsync(
        long? blockTradeId = null,
        string? clientOrderId = null,
        OkxAccountMovePositionState? state = null,
        long? begin = null,
        long? end = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddOptional("blockTdId", blockTradeId);
        parameters.AddOptional("clientId", clientOrderId);
        parameters.AddOptionalEnum("state", state);
        parameters.AddOptional("beginTs", begin);
        parameters.AddOptional("endTs", end);
        parameters.AddOptional("limit", limit);

        return ProcessListRequestAsync<OkxAccountMovePosition>(GetUri("api/v5/account/move-positions-history"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Turn on/off auto earn.
    /// </summary>
    /// <param name="currency">Currency</param>
    /// <param name="action">Auto earn operation action</param>
    /// <param name="type">Auto earn type</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountAutoEarn>> SetAutoEarnAsync(string currency, OkxAccountAutoEarnAction action, OkxAccountAutoEarnType? type = null, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "ccy", currency },
        };
        parameters.AddEnum("action", action);
        parameters.AddOptionalEnum("earnType", type);

        return ProcessOneRequestAsync<OkxAccountAutoEarn>(GetUri("api/v5/account/set-auto-earn"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Only applicable to USD-margined contract.
    /// </summary>
    /// <param name="currency">USD-margined contract settle currency</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountSettleCurrency>> SetSettleCurrencyAsync(string currency, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "settleCcy", currency },
        };

        return ProcessOneRequestAsync<OkxAccountSettleCurrency>(GetUri("api/v5/account/set-settle-currency"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Set trading config
    /// </summary>
    /// <param name="strategyType">Strategy type</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountTradingConfig>> SetTradingConfigAsync(OkxAccountStrategyType strategyType, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection
        {
            { "type", "stgyType" }
        };
        parameters.AddEnum("stgyType", strategyType);

        return ProcessOneRequestAsync<OkxAccountTradingConfig>(GetUri("api/v5/account/set-trading-config"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }

    /// <summary>
    /// Retrieve precheck information for setting delta neutral strategy.
    /// </summary>
    /// <param name="strategyType">Strategy type</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns></returns>
    public Task<RestCallResult<OkxAccountPrecheckSetDeltaNeutral>> PrecheckSetDeltaNeutralAsync(OkxAccountStrategyType strategyType, CancellationToken ct = default)
    {
        var parameters = new ParameterCollection();
        parameters.AddEnum("stgyType", strategyType);

        return ProcessOneRequestAsync<OkxAccountPrecheckSetDeltaNeutral>(GetUri("api/v5/account/precheck-set-delta-neutral"), HttpMethod.Get, ct, signed: true, queryParameters: parameters);
    }

    /// <summary>
    /// Increase or reduce balances for supported currencies in a demo account.
    /// The request is atomic: if any adjustment fails server-side validation, no balances are changed.
    /// This endpoint is only available when <see cref="OkxRestApiOptions.DemoTradingService"/> is enabled.
    /// Increase requests are limited to three per user per UTC day; reduce requests have no request-count limit.
    /// Per-request increase limits are 1 BTC, 1 ETH, 5,000 USDT, and 100 OKB.
    /// Currency precision and available balance constraints are validated by OKX.
    /// </summary>
    /// <param name="request">Demo account balance adjustment request</param>
    /// <param name="ct">Cancellation Token</param>
    /// <returns>Adjustment result and remaining daily increase quota</returns>
    public Task<RestCallResult<OkxAccountDemoBalanceAdjustment>> AdjustDemoAccountBalanceAsync(
        OkxAccountDemoBalanceAdjustmentRequest request,
        CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));
        if (!Options.DemoTradingService)
            throw new InvalidOperationException("AdjustDemoAccountBalanceAsync is only available when DemoTradingService is enabled.");
        if (!Enum.IsDefined(typeof(OkxAccountDemoBalanceAdjustmentType), request.Type))
            throw new ArgumentOutOfRangeException(nameof(request), request.Type, "Unsupported demo balance adjustment type.");

        var adjustments = request.Adjustments?.ToList()
            ?? throw new ArgumentException("Adjustments are required.", nameof(request));
        if (adjustments.Count == 0)
            throw new ArgumentException("At least one demo balance adjustment is required.", nameof(request));

        var currencies = new HashSet<string>(StringComparer.Ordinal);
        foreach (var adjustment in adjustments)
        {
            if (adjustment is null)
                throw new ArgumentException("Demo balance adjustments cannot contain null items.", nameof(request));
            if (!DemoBalanceIncreaseLimits.TryGetValue(adjustment.Currency, out var increaseLimit))
                throw new ArgumentException("Demo balance adjustments only support BTC, ETH, USDT, and OKB.", nameof(request));
            if (!currencies.Add(adjustment.Currency))
                throw new ArgumentException($"Duplicate demo balance adjustment currency: {adjustment.Currency}.", nameof(request));
            if (adjustment.Amount < 0m)
                throw new ArgumentOutOfRangeException(nameof(request), adjustment.Amount, "Demo balance adjustment amounts must be non-negative.");
            if (request.Type == OkxAccountDemoBalanceAdjustmentType.Increase && adjustment.Amount > increaseLimit)
                throw new ArgumentOutOfRangeException(nameof(request), adjustment.Amount, $"The maximum demo balance increase for {adjustment.Currency} is {increaseLimit.ToOkxString()} per request.");
        }

        var parameters = new ParameterCollection();
        parameters.AddEnum("type", request.Type);
        parameters.Add("adjustments", adjustments);

        return ProcessOneRequestAsync<OkxAccountDemoBalanceAdjustment>(GetUri("api/v5/account/demo-adjust-balance"), HttpMethod.Post, ct, signed: true, bodyParameters: parameters);
    }
}
