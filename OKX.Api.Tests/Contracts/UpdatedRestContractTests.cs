using ApiSharp.Throttling;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json.Linq;
using OKX.Api.Account;
using OKX.Api.Common;
using OKX.Api.Trade;
using OKX.Api.Funding;
using OKX.Api.Public;
using OKX.Api.Tests.TestInfrastructure;

namespace OKX.Api.Tests.Contracts;

public class UpdatedRestContractTests
{
    private static OkxRestApiClient Client(LocalOkxRestServer server) =>
        new(new OkxRestApiOptions(new OkxApiCredentials("key", "secret", "pass"))
        {
            BaseAddress = server.BaseAddress,
            AutoTimestamp = false,
            RateLimitingBehavior = RateLimitingBehavior.Fail,
        });

    private sealed class LogCapture(bool throwOnWrite = false) : ILogger
    {
        internal List<string> Entries { get; } = [];
        public bool IsEnabled(LogLevel logLevel) => true;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var fields = state is IEnumerable<KeyValuePair<string, object?>> values
                ? string.Join(" ", values) : state?.ToString();
            Entries.Add($"{level}: {formatter(state, exception)} {fields} {exception}");
            if (throwOnWrite) throw new InvalidOperationException("Log provider unavailable");
        }
    }

    [Fact]
    public async Task RestLogging_ProtectsSignedHeadersQueryBodyAndResponses()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/trade/order"] = """{"code":"0","data":[{"clOrdId":"privateResponse"}]}""",
            ["POST /api/v5/trade/cancel-order"] = """{"code":"50011","msg":"privateError","data":[]}"""
        });
        var logger = new LogCapture();
        var client = new OkxRestApiClient(logger, new OkxRestApiOptions(new OkxApiCredentials("privateKey", "privateSecret", "privatePass"))
        {
            BaseAddress = server.BaseAddress, AutoTimestamp = false, RawResponse = true
        });

        var order = await client.Trade.GetOrderAsync("BTC-USDT", clientOrderId: "privateQuery");
        var cancel = await client.Trade.CancelOrderAsync("BTC-USDT", clientOrderId: "privateBody");

        Assert.Equal("privateResponse", order.Data.ClientOrderId);
        Assert.Contains("privateResponse", order.Raw);
        Assert.Equal("privateError", cancel.Error?.Message);
        Assert.Equal(50011, cancel.Error?.Code);
        Assert.Equal(2, server.Requests.Count);
        Assert.Contains("privateQuery", server.Requests[0].Query);
        Assert.Contains("privateBody", server.Requests[1].Body);
        var logs = string.Join("\n", logger.Entries);
        Assert.DoesNotContain("private", logs);
        Assert.DoesNotContain("OK-ACCESS-", logs);
        Assert.DoesNotContain(server.BaseAddress, logs);
        foreach (var request in server.Requests)
        {
            Assert.Equal("privatePass", request.Headers["OK-ACCESS-PASSPHRASE"]);
            Assert.DoesNotContain(request.Headers["OK-ACCESS-SIGN"], logs);
        }
        Assert.Contains(logger.Entries, entry => entry.Contains("GET") && entry.Contains("200"));
        Assert.Contains(logger.Entries, entry => entry.Contains("POST") && entry.Contains("50011"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RestLogging_ProtectsPublicCallsEvenWhenSigned(bool sign)
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/public/time"] = """{"code":"0","msg":"privateMessage","data":[{"ts":"1700000000000"}]}"""
        });
        var logger = new LogCapture();
        var options = Client(server).Options;
        options.SignPublicRequests = sign;
        var result = await new OkxRestApiClient(logger, options).Public.GetServerTimeAsync();
        Assert.True(result.Success);
        Assert.Equal(sign, Assert.Single(server.Requests).Headers.ContainsKey("OK-ACCESS-SIGN"));
        var logs = string.Join("\n", logger.Entries);
        Assert.DoesNotContain("OK-ACCESS-", logs);
        Assert.DoesNotContain("privateMessage", logs);
        Assert.Contains("GET", logs);
    }

    [Theory]
    [InlineData(200, "invalid-private-payload")]
    [InlineData(200, """{"code":"0","data":{"uid":"private-payload"}}""")]
    [InlineData(403, """{"code":"50101","msg":"private-payload"}""")]
    public async Task RestLogging_ProtectsMalformedAndFailedResponses(int status, string payload)
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/account/config"] = payload
        }, (System.Net.HttpStatusCode)status);
        var logger = new LogCapture();
        var result = await new OkxRestApiClient(logger, Client(server).Options).Account.GetConfigurationAsync();
        Assert.False(result.Success);
        Assert.Single(server.Requests);
        var logs = string.Join("\n", logger.Entries);
        Assert.DoesNotContain("private-payload", logs);
        Assert.DoesNotContain("OK-ACCESS-", logs);
        Assert.Contains($"HTTP {status}", logs);
    }

    [Fact]
    public async Task RestLogging_ProviderFailureDoesNotLoseOrReplayAnAcknowledgement()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/trade/cancel-order"] = """{"code":"0","data":[{"ordId":"45","sCode":"0","sMsg":""}]}"""
        });
        var logger = new LogCapture(throwOnWrite: true);
        var result = await new OkxRestApiClient(logger, Client(server).Options).Trade.CancelOrderAsync("BTC-USDT", 45);
        Assert.True(result.Success);
        Assert.Equal(45, result.Data.OrderId);
        Assert.Single(logger.Entries);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task RestLogging_DoesNotForwardExceptionsDuringRequestConstruction()
    {
        using var server = new LocalOkxRestServer(new());
        var logger = new LogCapture();
        var trade = new OkxRestApiClient(logger, Client(server).Options).Trade;
        var error = new InvalidOperationException("private-exception");
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            trade.ProcessOneRequestAsync<OkxTradeOrderCancel>(trade.GetUri("api/v5/trade/cancel-order"),
                HttpMethod.Post, default, signed: true, bodyParameters: new() { ["clOrdId"] = new Func<object>(() => throw error) }));
        Assert.Same(error, thrown);
        Assert.Empty(logger.Entries);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task PrivateRequests_SignTheExactHttpQueryAndJsonBodyWithUtcMilliseconds()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/account/config"] = """{"code":"0","data":[{}]}""",
            ["GET /api/v5/trade/order"] = """{"code":"0","data":[{}]}""",
            ["GET /api/v5/trade/orders-pending"] = """{"code":"0","data":[]}""",
            ["POST /api/v5/asset/travel-rule/unlock"] = """{"code":"0","data":[{"result":true}]}"""
        });
        var client = Client(server);
        await client.Trade.GetOpenOrdersAsync(new OkxTradeOpenOrdersRequest
        {
            OrderTypes = [OkxTradeOrderType.LimitOrder, OkxTradeOrderType.RetailPriceImprovementOrder]
        });
        await client.Funding.UnlockTravelRuleDepositAsync("123", new()
        {
            PersonType = "2", WalletType = "private", OriginatorCompanyName = "Örnek"
        });
        await client.Account.GetConfigurationAsync();
        await Task.WhenAll(Enumerable.Range(1, 8).Select(id =>
            Task.Run(() => client.Trade.GetOrderAsync("BTC-USDT", id))));
        Assert.Equal(11, server.Requests.Count);
        Assert.Empty(server.Requests.Single(x => x.Path == "/api/v5/account/config").Query);
        foreach (var request in server.Requests)
        {
            var timestamp = request.Headers["OK-ACCESS-TIMESTAMP"];
            Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z$", timestamp);
            var payload = timestamp + request.Method + request.Path + request.Query + request.Body;
            var signature = System.Security.Cryptography.HMACSHA256.HashData("secret"u8, System.Text.Encoding.UTF8.GetBytes(payload));
            Assert.Equal(Convert.ToBase64String(signature), request.Headers["OK-ACCESS-SIGN"]);
        }
    }

    [Fact]
    public async Task TravelRule_SuppressesSensitiveRequestAndResponseLoggingOnlyForThisCall()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/asset/travel-rule/get-locked"] = """{"code":"0","data":[{"addr":"private-address"}]}""",
            ["POST /api/v5/asset/travel-rule/unlock"] = """{"code":"58388","msg":"sensitive-error","data":[]}""",
            ["GET /api/v5/asset/currencies"] = """{"code":"0","data":[]}"""
        });
        var logger = new LogCapture();
        var funding = new OkxRestApiClient(logger, Client(server).Options).Funding;
        logger.Entries.Clear();
        Assert.True((await funding.GetLockedTravelRuleDepositsAsync()).Success);
        var result = await funding.UnlockTravelRuleDepositAsync("12", new()
        {
            PersonType = "2", WalletType = "private", OriginatorCompanyName = "private-company"
        });
        Assert.Equal(58388, result.Error?.Code);
        Assert.Empty(logger.Entries);
        Assert.True((await funding.GetCurrenciesAsync()).Success);
        Assert.NotEmpty(logger.Entries);
    }

    [Theory]
    [InlineData("relist")]
    [InlineData("cancel_only")]
    [InlineData("future_mode")]
    public async Task Configuration_PreservesMultiplePermissionsAndCorporateActionMode(string mode)
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/account/config"] = """{"code":"0","msg":"","data":[{"acctLv":"2","acctStpMode":"cancel_maker","autoLoan":false,"caOrdMode":"relist","ctIsoMode":"automatic","enableSpotBorrow":false,"greeksType":"PA","feeType":"0","ip":"","type":"0","kycLv":"3","label":"v5 test","level":"Lv1","levelTmp":"","liquidationGear":"-1","mainUid":"44705892343619584","mgnIsoMode":"automatic","opAuth":"1","perm":"read_only,withdraw,trade","posMode":"long_short_mode","roleType":"0","spotBorrowAutoRepay":false,"spotOffsetType":"","spotRoleType":"0","spotTraderInsts":[],"stgyType":"0","traderInsts":[],"uid":"44705892343619584","settleCcy":"USDC","settleCcyList":["USD","USDC","USDG"]}]}""".Replace("relist", mode),
        });
        var result = await Client(server).Account.GetConfigurationAsync();
        Assert.True(result.Success, result.Error?.ToString());
        Assert.Equal(mode, result.Data.CorporateActionOrderMode);
        Assert.Equal("read_only,withdraw,trade", result.Data.Permissions);
        Assert.Equal(default, result.Data.ApiKeyPermission);
        Assert.True(result.Data.OptionTrading);
        Assert.Equal(3, result.Data.SettleCurrencyList.Count);
    }

    [Fact]
    public async Task DirectionalEstimates_PreserveAsymmetricResults()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/account/max-size"] = """{"code":"0","msg":"","data":[{"maxBuy":"10","maxSell":"2"}]}""",
            ["GET /api/v5/account/max-avail-size"] = """{"code":"0","msg":"","data":[{"availBuy":"1.2","availSell":"4.5"}]}""",
            ["GET /api/v5/account/adjust-leverage-info"] = """{"code":"0","msg":"","data":[{"estMaxAmt":"11.4","estLiqPx":""}]}""",
        });
        var account = Client(server).Account;
        const string id = "BTC-USDT-SWAP";
        var quantity = Assert.Single((await account.GetMaximumOrderQuantityAsync(id, OkxTradeMode.Cross)).Data);
        Assert.Equal(10m, quantity.MaximumBuy);
        Assert.Equal(2m, quantity.MaximumSell);
        var balance = Assert.Single((await account.GetMaximumAvailableAmountAsync(id, OkxTradeMode.Cross)).Data);
        Assert.Equal(1.2m, balance.AvailableBuy);
        Assert.Equal(4.5m, balance.AvailableSell);
        var estimate = await account.GetLeverageEstimatedInformationAsync(OkxInstrumentType.Swap, OkxAccountMarginMode.Cross, 5, id, positionSide: OkxTradePositionSide.Short);
        Assert.Equal(11.4m, Assert.Single(estimate.Data).EstimatedMaximumBaseLoan);
        Assert.Contains("posSide=short", server.Requests[2].Query);
        await Assert.ThrowsAsync<ArgumentException>(() => account.GetMaximumOrderQuantityAsync("1,2,3,4,5,6", OkxTradeMode.Cross));
        await Assert.ThrowsAsync<ArgumentException>(() => account.GetMaximumAvailableAmountAsync("1,,2", OkxTradeMode.Cross));
        Assert.Equal(3, server.Requests.Count);
    }

    [Fact]
    public async Task EarnAndBudget_DoNotConfuseUnlimitedWithZero()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/account/auto-earn-info"] = """{"code":"0","msg":"","data":[{"ccy":"USDG","earnType":"1","earnApr":"0.023","earnQuota":""}]}""",
            ["GET /api/v5/account/liquidity-booster-budget"] = """{"code":"0","msg":"","data":[{"programId":"tradfi","budgetTotal":"500000","budgetRemaining":"0","uTime":"1796054400000"}]}""",
        });
        var account = Client(server).Account;
        var earn = Assert.Single((await account.GetAutoEarnInfoAsync("USDG", OkxAccountAutoEarnType.UsdgEarn)).Data);
        Assert.Equal(0.023m, earn.AnnualPercentageRate);
        Assert.Null(earn.Quota);
        Assert.Contains("earnType=1", server.Requests[0].Query);
        var budget = Assert.Single((await account.GetLiquidityBoosterBudgetAsync()).Data);
        Assert.Equal(0m, budget.BudgetRemaining);
        Assert.Equal(1796054400000, budget.UpdateTimestamp);
        Assert.Empty(server.Requests[1].Query);
        Assert.All(server.Requests, r => Assert.Contains("OK-ACCESS-SIGN", r.Headers.Keys));
    }

    [Fact]
    public async Task CorporateActions_ReportsStalenessCursorAndRelatedInstruments()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/public/corporate-actions"] = """{"code":"0","msg":"","data":[{"dataStatus":"PARTIAL_DATA","dataAsOf":"2026-12-02T04:14:46.984Z","nextAfter":"00ab","events":[{"caEventId":"id","eventVersion":2,"ratioFrom":"1","ratioTo":"2","actionType":"STOCK_SPLIT","plannedCutoverAt":"2026-12-03T01:00:00Z","instruments":[{"instId":"ZM-USDT-SWAP","state":"rebase"},{"instId":"XZM-USDT","state":"live"}]}]}]}""",
        });
        var client = Client(server).Public;
        await Assert.ThrowsAsync<ArgumentException>(() => client.GetCorporateActionsAsync("ZM", "ZM-USDT-SWAP"));
        var result = await client.GetCorporateActionsAsync(instrumentId: "ZM-USDT-SWAP", before: "012a", limit: 100);
        Assert.True(result.Success, result.Error?.ToString());
        Assert.Equal("PARTIAL_DATA", result.Data.DataStatus);
        Assert.Equal(984, result.Data.DataAsOf?.Millisecond);
        Assert.Equal("00ab", result.Data.NextAfter);
        Assert.Equal(2, Assert.Single(result.Data.Events).Instruments.Count);
        Assert.False((await client.GetCorporateActionsAsync()).Success);
        var request = Assert.Single(server.Requests);
        Assert.DoesNotContain("OK-ACCESS-SIGN", request.Headers.Keys);
        Assert.Contains("before=012a", request.Query);
        Assert.Contains("instId=ZM-USDT-SWAP", request.Query);
    }

    [Fact]
    public async Task SecurityFund_PreservesNegativeRebalanceAndRejectsRetiredFilters()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/public/insurance-fund"] = """{"code":"0","msg":"","data":[{"details":[{"amt":"-4.5","type":"rebalance"}]}]}""",
        });
        var client = Client(server).Public;
        var response = await client.GetInsuranceFundsAsync(OkxInstrumentType.Swap, OkxPublicInsuranceType.Rebalance, "BTC-USD");
        var row = Assert.Single(Assert.Single(response.Data).Details);
        Assert.Equal(-4.5m, row.Amount);
        Assert.Equal(OkxPublicInsuranceFundDetailType.Rebalance, row.Type);
#pragma warning disable CS0618
        foreach (var type in new[] { OkxPublicInsuranceType.Adl, OkxPublicInsuranceType.PlatformRevenue })
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.GetInsuranceFundsAsync(OkxInstrumentType.Swap, type, "BTC-USD"));
#pragma warning restore CS0618
        Assert.Contains("type=rebalance", Assert.Single(server.Requests).Query);
    }

    [Fact]
    public async Task TravelRule_ExchangeLookupIsPublicAndLimitedSeparately()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/asset/exchange-list"] = """{"code":"0","data":[{"exchId":"did:ethr:0xabc","exchName":"Example"}]}"""
        });
        var funding = Client(server).Funding;
        for (var i = 0; i < 6; i++)
            Assert.Equal("did:ethr:0xabc", Assert.Single((await funding.GetExchangesAsync()).Data).ExchangeId);
        Assert.False((await funding.GetExchangesAsync()).Success);
        Assert.Equal(6, server.Requests.Count);
        Assert.All(server.Requests, request => Assert.DoesNotContain("OK-ACCESS-SIGN", request.Headers.Keys));
    }

    [Fact]
    public async Task TravelRule_SignedRequestsPreserveIdsAndOmitUnusedOriginatorFields()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/asset/travel-rule/get-locked"] = """{"code":"0","msg":"","data":[{"depId":"0012","txId":"0xabc","addr":"0xdef","ccy":"","chain":"","amt":"100.00000001","ts":"1714564800000"}]}""",
            ["POST /api/v5/asset/travel-rule/unlock"] = """{"code":"0","msg":"","data":[{"result":true}]}""",
        });
        var funding = Client(server).Funding;
        var deposit = Assert.Single((await funding.GetLockedTravelRuleDepositsAsync()).Data);
        Assert.Equal(100.00000001m, deposit.Amount);
        var answer = new OkxFundingTravelRuleQuestionnaire
        {
            PersonType = "2", WalletType = "exchange", ExchangeId = "0", ExchangeName = "Example",
            OriginatorCompanyName = "Example Company", OriginatorCountry = "SG", OriginatorCompanyType = "1"
        };
        var result = await funding.UnlockTravelRuleDepositAsync(deposit.DepositId, answer);
        Assert.True(result.Success, result.Error?.ToString());
        Assert.True(result.Data.Result);
        var body = JObject.Parse(server.Requests[1].Body);
        Assert.Equal("0012", (string?)body["depId"]);
        Assert.Equal("Example Company", (string?)body["questionnaire"]!["origCompanyName"]);
        Assert.Null(body["questionnaire"]!["origFirstName"]);
        Assert.All(server.Requests, r =>
        {
            Assert.Empty(r.Query);
            Assert.Contains("OK-ACCESS-SIGN", r.Headers.Keys);
        });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(58385)]
    [InlineData(58386)]
    [InlineData(58387)]
    [InlineData(58388)]
    [InlineData(58389)]
    public async Task TravelRule_EmptyDataOrErrorNeverConfirmsRelease(int code)
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/asset/travel-rule/unlock"] = """{"code":"CODE","msg":"example","data":[]}""".Replace("CODE", code.ToString())
        });
        var funding = Client(server).Funding;
        var answer = new OkxFundingTravelRuleQuestionnaire { PersonType = "1", WalletType = "exchange", ExchangeId = "0" };
        await Assert.ThrowsAsync<ArgumentException>(() => funding.UnlockTravelRuleDepositAsync("1", answer));
        answer.WalletType = "private";
        answer.ExchangeId = null;
        var result = await funding.UnlockTravelRuleDepositAsync("1", answer);
        Assert.False(result.Success);
        if (code != 0) Assert.Equal(code, result.Error?.Code);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task Rebase_SeparatesOrdersAndPreservesSignedFillIds()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/trade/order"] = """{"code":"0","msg":"","data":[{"ordId":"123","category":"rebase","state":"filled","tradeId":"","execType":"","source":"","clOrdId":""}]}""",
            ["GET /api/v5/trade/orders-history"] = """{"code":"0","msg":"","data":[{"ordId":"123","category":"rebase","state":"filled","tradeId":"","execType":"","source":"","clOrdId":""}]}""",
            ["GET /api/v5/trade/orders-history-archive"] = """{"code":"0","msg":"","data":[{"ordId":"123","category":"rebase","state":"filled","tradeId":"","execType":"","source":"","clOrdId":""}]}""",
            ["GET /api/v5/trade/fills"] = """{"code":"0","msg":"","data":[{"ordId":"123","tradeId":"-42","billId":"12","tag":"abc","execType":""}]}""",
            ["GET /api/v5/trade/fills-history"] = """{"code":"0","msg":"","data":[{"ordId":"123","tradeId":"-42","billId":"12","tag":"abc","execType":""}]}""",
        });
        var trade = Client(server).Trade;
        var detail = await trade.GetOrderAsync("ZM-USDT-SWAP", 123);
        Assert.Equal(OkxOrderCategory.Rebase, detail.Data.Category);
        Assert.Null(detail.Data.TradeId);
        var filter = new OkxTradeOrderQueryRequest
        {
            InstrumentType = OkxInstrumentType.Swap, OrderTypes = [OkxTradeOrderType.LimitOrder, OkxTradeOrderType.RetailPriceImprovementOrder]
        };
        var history = await trade.GetOrderHistoryAsync(filter);
        var archive = await trade.GetOrderArchiveAsync(filter);
        Assert.Equal(OkxOrderCategory.Rebase, Assert.Single(history.Data).Category);
        Assert.Equal(OkxOrderCategory.Rebase, Assert.Single(archive.Data).Category);
        Assert.Contains("ordType=limit,rpi", Uri.UnescapeDataString(server.Requests[1].Query));
        var recent = await trade.GetTradesAsync();
        var older = await trade.GetTradesHistoryAsync(OkxInstrumentType.Swap);
        foreach (var response in new[] { recent, older })
        {
            Assert.True(response.Success, response.Error?.ToString());
            var tradeFill = Assert.Single(response.Data);
            Assert.Equal(-42, tradeFill.TradeId);
            Assert.Equal(123, tradeFill.OrderId);
            Assert.Equal(12, tradeFill.BillId);
            Assert.Equal("abc", tradeFill.Tag);
            Assert.Null(tradeFill.ExecutionType);
        }
        await Assert.ThrowsAsync<ArgumentException>(() => trade.GetOrderArchiveAsync(filter with { Category = OkxOrderCategory.Rebase }));
        await Assert.ThrowsAsync<ArgumentException>(() => trade.GetOrderHistoryAsync(filter with { OrderType = OkxTradeOrderType.LimitOrder }));
        Assert.Equal(5, server.Requests.Count);
    }
}
