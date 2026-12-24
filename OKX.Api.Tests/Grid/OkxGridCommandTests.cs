using Newtonsoft.Json.Linq;
using OKX.Api.Account;
using OKX.Api.Grid;
using OKX.Api.Tests.TestInfrastructure;

namespace OKX.Api.Tests.Grid;

public class OkxGridCommandTests
{
    private const OkxGridAlgoOrderType Spot = OkxGridAlgoOrderType.SpotGrid;
    private const OkxGridAlgoOrderType Contract = OkxGridAlgoOrderType.ContractGrid;
    private const OkxGridSpotAlgoStopType Keep = OkxGridSpotAlgoStopType.KeepBaseCurrency;
    private const string Stop = "stop-order-algo";
    private const string Basic = "amend-algo-basic-param";
    private const string Close = "close-position";
    private const string Ack = """{"code":"0","data":[{"algoId":"42","algoClOrdId":"Bot1","sCode":"0","tag":"abc"}]}""";
    private const string Id = """{"code":"0","data":[{"algoId":"42"}]}""";

    private static LocalOkxRestServer Server(string path, string reply) =>
        new(new() { ["POST /api/v5/tradingBot/grid/" + path] = reply });

    private static OkxGridRestClient Client(LocalOkxRestServer server, bool raw = false) =>
        new OkxRestApiClient(new OkxRestApiOptions(new OkxApiCredentials("key", "secret", "pass"))
        {
            BaseAddress = server.BaseAddress, AutoTimestamp = false, RawResponse = raw
        }).Grid;

    private static JToken Body(LocalOkxRestServer server) => JToken.Parse(Assert.Single(server.Requests).Body);

    private static async Task<bool> Success(OkxGridRestClient api, string path) => path switch
    {
        "order-algo" => (await api.PlaceOrderAsync("BTC-USDT", Spot, 200, 100, 5, quoteSize: 10, algoClientOrderId: "Bot1")).Success,
        "copy-order-algo" => (await api.CopyOrderAsync("BTC-USDT", Spot, 99, quoteSize: 10, algoClientOrderId: "Bot1")).Success,
        "amend-order-algo" => (await api.AmendOrderAsync(42, "BTC-USDT", stopLossTriggerPrice: 90)).Success,
        Stop => (await api.StopOrderAsync(42, "BTC-USDT", Spot, Keep)).Success,
        Basic => (await api.AmendBasicParametersAsync(42, 100, 200, 5)).Success,
        Close => (await api.ClosePositionAsync(42, false, 2, 150)).Success,
        "cancel-close-order" => (await api.CancelClosePositionAsync(42, 73)).Success,
        "order-instant-trigger" => (await api.TriggerOrderAsync(42)).Success,
        "withdraw-income" => (await api.WithdrawIncomeAsync(42)).Success,
        "margin-balance" => (await api.AdjustMarginBalanceAsync(42, OkxAccountMarginAddReduce.Add, quantity: 5)).Success,
        "adjust-investment" => (await api.AddInvestmentAsync(42, 5, false)).Success,
        _ => throw new ArgumentOutOfRangeException(nameof(path))
    };

    [Theory]
    [InlineData("order-algo")]
    [InlineData("copy-order-algo")]
    [InlineData("amend-order-algo")]
    [InlineData(Stop)]
    [InlineData(Basic)]
    [InlineData(Close)]
    [InlineData("cancel-close-order")]
    [InlineData("order-instant-trigger")]
    [InlineData("withdraw-income")]
    [InlineData("margin-balance")]
    [InlineData("adjust-investment")]
    public async Task Commands_RequireOneMatchingOutcomeAndNeverReplay(string path)
    {
        const string fields = """
            "algoId":"42","algoClOrdId":"Bot1","ordId":"73","profit":"0"
            """;
        var requiresStatus = path is "order-algo" or "copy-order-algo" or "amend-order-algo" or Stop;
        var row = "{" + fields + (requiresStatus ? ",\"sCode\":\"0\"" : "") + "}";
        var wrong = path is "order-algo" or "copy-order-algo" ? row.Replace("Bot1", "bot1") : row.Replace("42", "43");
        foreach (var data in new[] { "", "null", "{}", wrong, row + "," + row, row.Replace("\"42\"", "42") })
        {
            using var bad = Server(path, "{\"code\":\"0\",\"data\":[" + data + "]}");
            Assert.False(await Success(Client(bad), path));
            Assert.Single(bad.Requests);
        }
        using var rejected = Server(path, Ack.Replace("\"sCode\":\"0\"", "\"sCode\":\"51000\""));
        Assert.False(await Success(Client(rejected), path));
        using var valid = Server(path, "{\"code\":\"0\",\"data\":[" + row + "]}");
        Assert.True(await Success(Client(valid), path));
    }

    [Theory]
    [InlineData("order-algo")]
    [InlineData("amend-order-algo")]
    [InlineData("copy-order-algo")]
    [InlineData(Stop)]
    public async Task OrderCommands_RequireItemStatus(string path)
    {
        using var server = Server(path, Ack.Replace(",\"sCode\":\"0\"", ""));
        Assert.False(await Success(Client(server), path));
    }

    [Theory]
    [InlineData(55124)]
    [InlineData(55186)]
    public async Task BasicAmend_PreservesMatchingFundingLimitsOnFailure(int code)
    {
        var reply = $$"""
            {"code":"{{code}}","msg":"funding","data":[{"algoId":"42","maxTopupAmount":"10","requiredTopupAmount":"1.25"}]}
            """;
        using var server = Server(Basic, reply);
        var result = await Client(server, raw: true).AmendBasicParametersAsync(42, 100, 200, 5, 3);
        Assert.False(result.Success);
        Assert.Equal(code, result.Error!.Code);
        Assert.Equal(10, result.Data.MaximumTopupAmount);
        Assert.Equal(1.25m, result.Data.RequiredTopupAmount);
        Assert.Equal(reply, result.Raw);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task Investment_SendsStringFlagAndDoesNotThrowOnEmptyReply()
    {
        using var server = Server("adjust-investment", """{"code":"0","data":[]}""");
        var result = await Client(server).AddInvestmentAsync(42, 2, false);
        Assert.False(result.Success);
        Assert.Null(result.Data);
        Assert.Empty(result.Raw!);
        Assert.Contains("Reconcile", result.Error!.Message);
        Assert.Equal("false", Assert.IsType<string>(((JValue)Body(server)["allowReinvestProfit"]!).Value));
    }

    [Fact]
    public async Task SingleStop_SendsArrayWithExplicitStopType()
    {
        using var server = Server(Stop, Ack);
        Assert.True(await Success(Client(server), Stop));
        var order = Assert.Single(Assert.IsType<JArray>(Body(server)));
        Assert.Equal("42", (string?)order["algoId"]);
        Assert.Equal("BTC-USDT", (string?)order["instId"]);
        Assert.Equal("grid", (string?)order["algoOrdType"]);
        Assert.Equal("2", (string?)order["stopType"]);
    }

    [Fact]
    public async Task MarketClose_RequiresExplicitEmptyOrderIdAndNoSizeOrPrice()
    {
        using var server = Server(Close, """{"code":"0","data":[{"algoId":"42","ordId":"","tag":"abc"}]}""");
        var result = await Client(server).ClosePositionAsync(42, true);
        Assert.True(result.Success, result.Error?.Message);
        Assert.Null(result.Data.OrderId);
        Assert.Equal("abc", result.Data.Tag);
        Assert.True(JToken.DeepEquals(JObject.Parse("""{"algoId":"42","mktClose":true}"""), Body(server)));
    }

    [Theory]
    [InlineData(true, """{"algoId":"42"}""")]
    [InlineData(true, """{"algoId":"42","ordId":null}""")]
    [InlineData(true, """{"algoId":"42","ordId":"73"}""")]
    [InlineData(false, """{"algoId":"42","ordId":""}""")]
    [InlineData(false, """{"algoId":"42","ordId":"1e2"}""")]
    [InlineData(false, """{"algoId":"42","ordId":"0"}""")]
    [InlineData(false, """{"algoId":"42","ordId":73}""")]
    public async Task Close_DoesNotInferOrderId(bool market, string row)
    {
        using var server = Server(Close, $$"""{"code":"0","data":[{{row}}]}""");
        var result = await Client(server).ClosePositionAsync(42, market, market ? null : 2, market ? null : 100);
        Assert.False(result.Success);
        Assert.Contains("Reconcile", result.Error!.Message);
    }

    [Fact]
    public async Task CancelClose_ChecksBothIds()
    {
        using var server = Server("cancel-close-order", """{"code":"0","data":[{"algoId":"42","ordId":"74"}]}""");
        Assert.False(await Success(Client(server), "cancel-close-order"));
        Assert.Equal("73", (string?)Body(server)["ordId"]);
    }

    [Theory]
    [InlineData("""{"algoId":"42"}""")]
    [InlineData("""{"algoId":"42","profit":null}""")]
    [InlineData("""{"algoId":"42","profit":""}""")]
    [InlineData("""{"algoId":"42","profit":"1,3"}""")]
    [InlineData("""{"algoId":"42","profit":"0.00000000000000000000000000001"}""")]
    [InlineData("""{"algoId":"42","profit":true}""")]
    public async Task Withdraw_RequiresProfit(string row)
    {
        using var server = Server("withdraw-income", $$"""{"code":"0","data":[{{row}}]}""");
        Assert.False(await Success(Client(server), "withdraw-income"));
    }

    [Theory]
    [InlineData("""{"data":[{"algoId":"42"}]}""")]
    [InlineData("""{"code":false,"data":[{"algoId":"42"}]}""")]
    [InlineData("""{"code":"0","data":[{"algoId":"42","sCode":false}]}""")]
    [InlineData("""{"code":"0","data":[{"algoId":"42","sCode":null}]}""")]
    [InlineData("""{"code":"1","data":[{"algoId":"42","sCode":"0"}]}""")]
    [InlineData("""{"code":"2","data":[{"algoId":"42"}]}""")]
    public async Task Investment_InvalidStatusIsUnconfirmed(string reply)
    {
        using var server = Server("adjust-investment", reply);
        var result = await Client(server).AddInvestmentAsync(42, 1);
        Assert.False(result.Success);
        Assert.Null(result.Data);
        Assert.Contains("Reconcile", result.Error!.Message);
        Assert.Null(Body(server)["allowReinvestProfit"]);
    }

    [Fact]
    public async Task Trigger_RejectionPreservesSubCodeAndNoRaw()
    {
        using var server = Server("order-instant-trigger",
            """{"code":"1","data":[{"algoId":"","sCode":"51000","subCode":"detail","algoClOrdId":"private"}]}""");
        var result = await Client(server).TriggerOrderAsync(42, default);
        Assert.False(result.Success);
        Assert.Equal(51000, result.Error!.Code);
        Assert.Equal("detail", result.Error.Data);
        Assert.DoesNotContain("private", result.Error.Message);
        Assert.Empty(result.Raw!);
        Assert.Null(Body(server)["topUpAmt"]);
    }

    [Fact]
    public async Task SpotAmendAndTrigger_UseTopUpAmtAndOnlyClearExplicitFields()
    {
        using var amend = Server("amend-order-algo", Ack);
        var result = await Client(amend).AmendOrderAsync(new OkxGridOrderAmendRequest
        {
            AlgoOrderId = 42, InstrumentId = "BTC-USDT", TopUpAmount = 3.25m,
            StopLossTriggerPrice = 1200m, ClearTakeProfitTriggerPrice = true
        });
        Assert.True(result.Success, result.Error?.Message);
        Assert.Equal("abc", result.Data.Tag);
        var body = Body(amend);
        Assert.Equal("3.25", (string?)body["topUpAmt"]);
        Assert.Equal("", (string?)body["tpTriggerPx"]);
        Assert.Equal("1200", (string?)body["slTriggerPx"]);
        Assert.Null(body["tpRatio"]);
        Assert.Null(body["slRatio"]);
        using var trigger = Server("order-instant-trigger", Id);
        Assert.True((await Client(trigger).TriggerOrderWithTopUpAsync(42, topUpAmount: 3.25m)).Success);
        Assert.Equal("3.25", (string?)Body(trigger)["topUpAmt"]);
    }

    [Fact]
    public async Task ContractAmend_AllowsExplicitRatioAndStopLossCancellation()
    {
        using var server = Server("amend-order-algo", Ack);
        var result = await Client(server).AmendOrderAsync(new OkxGridOrderAmendRequest
        {
            AlgoOrderId = 42, InstrumentId = "BTC-USDT-SWAP", ClearStopLossTriggerPrice = true,
            ClearStopLossRatio = true, ClearTakeProfitRatio = true
        });
        Assert.True(result.Success);
        var body = Body(server);
        Assert.Equal("", (string?)body["slTriggerPx"]);
        Assert.Equal("", (string?)body["slRatio"]);
        Assert.Equal("", (string?)body["tpRatio"]);
        Assert.Null(body["tpTriggerPx"]);
        Assert.Null(body["topUpAmt"]);
    }

    [Fact]
    public async Task ContractPlace_SendsRsiAndNoImplicitStopType()
    {
        using var server = Server("order-algo", Ack);
        var result = await Client(server).PlaceOrderAsync(new OkxGridPlaceOrderRequest
        {
            InstrumentId = "BTC-USDT-SWAP", AlgoOrderType = Contract, MinimumPrice = 400,
            MaximumPrice = 5000, GridNumber = 10.0m, Size = 200, Leverage = 2,
            ContractGridDirection = OkxGridContractDirection.Long, BasePosition = false,
            TakeProfitRatio = 0.1m, StopLossRatio = 0.2m,
            TriggerParameters = [new()
            {
                TriggerAction = OkxGridAlgoTriggerAction.Start, TriggerStrategy = OkxGridTriggerStrategy.RSI,
                TimeFrame = OkxGridAlgoTimeFrame.ThirtyMinutes, Threshold = "10",
                TriggerCondition = OkxGridAlgoTriggerCondition.Cross, TimePeriod = "14"
            }]
        });
        Assert.True(result.Success, result.Error?.Message);
        var body = Body(server);
        Assert.Equal("10", (string?)body["gridNum"]);
        Assert.Equal("0.1", (string?)body["tpRatio"]);
        Assert.Equal("0.2", (string?)body["slRatio"]);
        Assert.Equal(JTokenType.Boolean, body["basePos"]!.Type);
        Assert.Null(body["algoClOrdId"]);
        Assert.True(JToken.DeepEquals(JObject.Parse("""
            {"triggerAction":"start","triggerStrategy":"rsi","timeframe":"30m","thold":"10","triggerCond":"cross","timePeriod":"14"}
            """), body["triggerParams"]![0]));
    }

    private static OkxGridOrderStopRequest SpotStop(long id) => new()
    {
        AlgoOrderId = id, InstrumentId = "BTC-USDT", AlgoOrderType = Spot, SpotAlgoStopType = Keep
    };

    [Fact]
    public async Task StopBatch_CapturesEachRowBeforeAdvancingAndMatchesById()
    {
        var reads = 0;
        IEnumerable<OkxGridOrderStopRequest> Orders()
        {
            Assert.Equal(1, ++reads);
            var order = SpotStop(42);
            yield return order;
            order.AlgoOrderId = 43;
            order.InstrumentId = "BTC-USDT-SWAP";
            order.AlgoOrderType = Contract;
            order.SpotAlgoStopType = null;
            order.ContractAlgoStopType = OkxGridContractAlgoStopType.MarketCloseAllPositions;
            yield return order;
        }
        using var server = Server(Stop,
            """{"code":"0","data":[{"algoId":"43","sCode":"0","tag":"abc"},{"algoId":"42","sCode":"0"}]}""");
        var result = await Client(server).StopOrdersAsync(Orders());
        Assert.True(result.Success, result.Error?.Message);
        Assert.Equal("43", result.Data[0].AlgoOrderId);
        Assert.Equal("abc", result.Data[0].Tag);
        Assert.Equal(1, reads);
        Assert.True(JToken.DeepEquals(JArray.Parse("""
            [{"algoId":"42","instId":"BTC-USDT","algoOrdType":"grid","stopType":"2"},
             {"algoId":"43","instId":"BTC-USDT-SWAP","algoOrdType":"contract_grid","stopType":"1"}]
            """), Body(server)));
    }

    [Theory]
    [InlineData("2", "43", "51000", 2)]
    [InlineData("0", "43", "51000", 51000)]
    [InlineData("0", "42", "0", null)]
    [InlineData("0", "44", "0", null)]
    [InlineData("1", "43", "0", 1)]
    public async Task StopBatch_PreservesPartialAndConflictingOutcomes(string code, string second, string status, int? error)
    {
        using var server = Server(Stop, $$"""
            {"code":"{{code}}","data":[{"algoId":"42","sCode":"0"},{"algoId":"{{second}}","sCode":"{{status}}"}]}
            """);
        var result = await Client(server).StopOrdersAsync([SpotStop(42), SpotStop(43)]);
        Assert.False(result.Success);
        if (error.HasValue) Assert.Equal(error.Value, result.Error!.Code);
        else Assert.Contains("Reconcile", result.Error!.Message);
        Assert.Equal(2, result.Data.Count);
        Assert.Equal(status, result.Data[1].ErrorCode);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task Stops_RejectDuplicatesMissingOrMixedModesAndRespectCancellation()
    {
        using var server = Server(Stop, Ack);
        var api = Client(server);
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.StopOrderAsync(42, "BTC-USDT", Spot));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.StopOrderAsync(42, "BTC-USDT", Spot, Keep,
            OkxGridContractAlgoStopType.KeepPositions));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.StopOrderAsync(42, "BTC-USDT-SWAP", Contract, Keep));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.StopOrderAsync(42, "BTC-USDT", Spot, (OkxGridSpotAlgoStopType)9));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.StopOrdersAsync([]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.StopOrdersAsync([SpotStop(42), SpotStop(42)]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.StopOrdersAsync([SpotStop(0)]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.StopOrdersAsync([SpotStop(42), null!]));
        var reads = 0;
        var many = Enumerable.Range(1, 100).Select(i => SpotStop(++reads));
        Assert.False((await api.StopOrdersAsync(many, new CancellationToken(true))).Success);
        Assert.Equal(0, reads);
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.StopOrdersAsync(many));
        Assert.Equal(11, reads);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task InvalidCommands_DoNotDispatch()
    {
        using var server = Server(Stop, Ack);
        var api = Client(server);
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.ClosePositionAsync(42, true, 1, 100));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.ClosePositionAsync(42, false, 1));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.ClosePositionAsync(42, false, 0, 100));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CancelClosePositionAsync(42, 0));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.WithdrawIncomeAsync(-1));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AdjustMarginBalanceAsync(42, OkxAccountMarginAddReduce.Add));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AdjustMarginBalanceAsync(42, OkxAccountMarginAddReduce.Add, 1, 2));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AddInvestmentAsync(42, 0));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.TriggerOrderWithTopUpAsync(42, topUpAmount: -1));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AmendBasicParametersAsync(42, 2, 1, 10));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AmendOrderAsync(42, "BTC-USDT"));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AmendOrderAsync(new OkxGridOrderAmendRequest
        {
            AlgoOrderId = 42, InstrumentId = "BTC-USDT", ClearTakeProfitRatio = true, TakeProfitRatio = 0.2m
        }));
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task InvalidPlacementAndCopy_DoNotDispatch()
    {
        using var server = Server("order-algo", Ack);
        var api = Client(server);
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.PlaceOrderAsync("BTC-USDT", Spot, 2, 1, 5));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.PlaceOrderAsync("BTC-USDT", Spot, 2, 1, 1.5m, quoteSize: 1));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.PlaceOrderAsync("BTC-USDT", Spot, 2, 1, 5, baseSize: 1, leverage: 2));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.PlaceOrderAsync("BTC-USDT", Spot, 2, 1, 5, baseSize: 1, profitSharingRatio: 0.25m));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.PlaceOrderAsync("BTC-USDT", Spot, 2, 1, 5, baseSize: 1, algoClientOrderId: "A!"));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.PlaceOrderAsync("BTC-USDT-SWAP", Contract, 2, 1, 5, size: 2));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.PlaceOrderAsync("BTC-USDT-SWAP", Contract, 2, 1, 5,
            size: 2, leverage: 2, contractGridDirection: OkxGridContractDirection.Neutral, basePosition: false));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CopyOrderAsync("BTC-USDT-SWAP", Contract, 42, autoReserve: true));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CopyOrderAsync("BTC-USDT-SWAP", Contract, 42, autoReserve: false));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CopyOrderAsync("BTC-USDT", Spot, 42, autoReserve: true, size: 2));
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task EmptyOpenOrders_RemainsSuccessful()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/tradingBot/grid/orders-algo-pending"] = """{"code":"0","data":[]}"""
        });
        var result = await Client(server).GetOpenOrdersAsync(Spot);
        Assert.True(result.Success);
        Assert.Empty(result.Data);
    }

    [Fact]
    public async Task BasicAmend_DoesNotAttributeAnotherStrategysFundingLimits()
    {
        using var server = Server(Basic, """
            {"code":"55186","data":[{"algoId":"43","maxTopupAmount":"10","requiredTopupAmount":"1.25"}]}
            """);
        var result = await Client(server).AmendBasicParametersAsync(42, 100, 200, 5);
        Assert.False(result.Success);
        Assert.Equal(55186, result.Error!.Code);
        Assert.Contains("Reconcile", result.Error.Message);
        Assert.Null(result.Data);
        Assert.Null(Body(server)["topupAmount"]);
    }

    [Fact]
    public async Task Investment_ReturnsMatchingIdWithoutRounding()
    {
        const long id = 9007199254740993;
        using var server = Server("adjust-investment", """{"code":"0","data":[{"algoId":"9007199254740993"}]}""");
        var result = await Client(server).AddInvestmentAsync(id, 1.25m, true);
        Assert.True(result.Success);
        Assert.Equal(id, result.Data);
        var body = Body(server);
        Assert.Equal("1.25", (string?)body["amt"]);
        Assert.Equal("true", (string?)body["allowReinvestProfit"]);
    }

    [Fact]
    public async Task InvalidTriggersAndEmptyAmendment_NeverDispatch()
    {
        using var server = Server("amend-order-algo", Ack);
        var api = Client(server);
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AmendOrderAsync(new OkxGridOrderAmendRequest
        {
            AlgoOrderId = 42, InstrumentId = "BTC-USDT"
        }));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AmendOrderAsync(42, "BTC-USDT",
            triggerParameters: [new()
            {
                TriggerAction = OkxGridAlgoTriggerAction.Start, TriggerStrategy = OkxGridTriggerStrategy.Instant,
                SpotAlgoStopType = Keep
            }]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.PlaceOrderAsync("BTC-USDT", Spot, 2, 1, 5, quoteSize: 10,
            triggerParameters: [new()
            {
                TriggerAction = OkxGridAlgoTriggerAction.Stop, TriggerStrategy = OkxGridTriggerStrategy.RSI, Threshold = "101"
            }]));
        Assert.Empty(server.Requests);
    }
}
