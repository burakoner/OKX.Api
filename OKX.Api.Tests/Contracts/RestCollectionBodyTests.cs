using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using OKX.Api.Account;
using OKX.Api.Algo;
using OKX.Api.Block;
using OKX.Api.Dca;
using OKX.Api.Financial;
using OKX.Api.Grid;
using OKX.Api.RecurringBuy;
using OKX.Api.SignalBot;
using OKX.Api.Tests.TestInfrastructure;
using OKX.Api.Trade;

namespace OKX.Api.Tests.Contracts;

public class RestCollectionBodyTests
{
    private const string Btc = "BTC-USDT-SWAP", Eth = "ETH-USDT-SWAP";

    private static IEnumerable<T> Once<T>(params T[] items)
    {
        var queue = new Queue<T>(items);
        return Drain();
        IEnumerable<T> Drain()
        {
            while (queue.TryDequeue(out var item)) yield return item;
        }
    }

    private static OkxRestApiClient Client(LocalOkxRestServer server)
        => new(new OkxRestApiOptions(new OkxApiCredentials("key", "secret", "pass"))
        {
            BaseAddress = server.BaseAddress, AutoTimestamp = false
        });

    private static JToken SignedBody(LocalOkxRestServer server, string path)
    {
        var request = Assert.Single(server.Requests);
        Assert.Equal("POST", request.Method);
        Assert.Equal("/api/v5/" + path, request.Path);
        var text = request.Headers["OK-ACCESS-TIMESTAMP"] + request.Method + request.Path + request.Query + request.Body;
        var signature = HMACSHA256.HashData("secret"u8, Encoding.UTF8.GetBytes(text));
        Assert.Equal(Convert.ToBase64String(signature), request.Headers["OK-ACCESS-SIGN"]);
        return JToken.Parse(request.Body);
    }

    [Theory]
    [InlineData("trade/easy-convert", "fromCcy")]
    [InlineData("trade/one-click-repay", "debtCcy")]
    [InlineData("trade/one-click-repay-v2", "repayCcyList")]
    [InlineData("account/set-collateral-assets", "ccyList")]
    public async Task CurrencyArrays_KeepPriority(string path, string field)
    {
        using var server = new LocalOkxRestServer(new());
        var api = Client(server);
        var currencies = Once("ETH", "BTC");
        switch (field)
        {
            case "fromCcy": await api.Trade.PlaceEasyConvertOrderAsync(currencies, "USDT"); break;
            case "debtCcy": await api.Trade.PlaceOneClickRepayOrderAsync(currencies, "USDT"); break;
            case "repayCcyList": await api.Trade.PlaceOneClickRepayOrderV2Async("USDT", currencies); break;
            default: await api.Account.SetCollateralAssetsAsync(OkxAccountCollateralAssetsMode.Custom, true, currencies); break;
        }
        Assert.Equal(new[] { "ETH", "BTC" }, SignedBody(server, path)[field]!.Values<string>());
    }

    // The producer is free to reuse or clear its row as soon as the consumer advances.
    private static IEnumerable<T> MutateAfterYield<T>(T row, Action<T> mutate)
    {
        yield return row;
        mutate(row);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Algo_AttachedStopKeepsYieldedPrice(bool amend)
    {
        using var server = new LocalOkxRestServer(new());
        var algo = Client(server).Algo;
        if (amend)
            await algo.AmendOrderAsync(Btc, 101, newTriggerPrice: 101, attachedAlgoOrders: MutateAfterYield(
                new OkxAlgoAttachedAlgoAmendRequest { NewStopLossTriggerPrice = "90", NewStopLossOrderPrice = "-1" },
                leg => leg.NewStopLossTriggerPrice = "60"));
        else
            await algo.PlaceOrderAsync(Btc, OkxTradeMode.Cross, OkxTradeOrderSide.Buy, OkxAlgoOrderType.Trigger,
                size: 2, triggerPrice: 100, orderPrice: -1, attachedAlgoOrders: MutateAfterYield(
                    new OkxAlgoAttachedAlgoPlaceRequest { StopLossTriggerPrice = "90", StopLossOrderPrice = "-1" },
                    leg => leg.StopLossTriggerPrice = "60"));

        var body = SignedBody(server, amend ? "trade/amend-algos" : "trade/order-algo");
        var stop = Assert.Single(body["attachAlgoOrds"]!);
        Assert.Equal("90", (string?)stop[amend ? "newSlTriggerPx" : "slTriggerPx"]);
        Assert.Equal("-1", (string?)stop[amend ? "newSlOrdPx" : "slOrdPx"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Algo_TriggerChaseKeepsYieldedDistance(bool amend)
    {
        using var server = new LocalOkxRestServer(new());
        var algo = Client(server).Algo;
        if (amend)
            await algo.AmendOrderAsync(Btc, 101, advancedChaseParameters: MutateAfterYield(
                new OkxAlgoAdvancedChaseAmendParameters { NewChaseValue = 2.5m }, row => row.NewChaseValue = 10));
        else
            await algo.PlaceOrderAsync(Btc, OkxTradeMode.Cross, OkxTradeOrderSide.Buy, OkxAlgoOrderType.Trigger,
                size: 2, triggerPrice: 100, triggerOrderType: OkxAlgoTriggerOrderType.Chase,
                advancedChaseParameters: MutateAfterYield(
                    new OkxAlgoAdvancedChaseParameters { ChaseType = OkxAlgoChaseType.Distance, ChaseValue = 2.5m },
                    row => row.ChaseValue = 10));

        var body = SignedBody(server, amend ? "trade/amend-algos" : "trade/order-algo");
        var chase = Assert.Single(body["advChaseParams"]!);
        Assert.Equal("2.5", (string?)chase[amend ? "newChaseVal" : "chaseVal"]);
    }

    [Fact]
    public async Task Algo_OneShotProtectionKeepsDistinctRowsWhenProducerReusesOneObject()
    {
        using var server = new LocalOkxRestServer(new());
        var reads = 0;
        IEnumerable<OkxAlgoAttachedAlgoPlaceRequest> Protection()
        {
            Assert.Equal(1, ++reads);
            var row = new OkxAlgoAttachedAlgoPlaceRequest { TakeProfitTriggerPrice = "110", TakeProfitOrderPrice = "-1" };
            yield return row;
            row.TakeProfitTriggerPrice = row.TakeProfitOrderPrice = null;
            row.StopLossTriggerPrice = "90";
            row.StopLossOrderPrice = "-1";
            yield return row;
        }

        await Client(server).Algo.PlaceOrderAsync(Btc, OkxTradeMode.Cross, OkxTradeOrderSide.Buy,
            OkxAlgoOrderType.Trigger, size: 2, triggerPrice: 100, orderPrice: -1, attachedAlgoOrders: Protection());
        var legs = Assert.IsType<JArray>(SignedBody(server, "trade/order-algo")["attachAlgoOrds"]);
        Assert.Equal(2, legs.Count);
        Assert.Equal("110", (string?)legs[0]["tpTriggerPx"]);
        Assert.Null(legs[0]["slTriggerPx"]);
        Assert.Equal("90", (string?)legs[1]["slTriggerPx"]);
        Assert.Null(legs[1]["tpTriggerPx"]);
    }

    [Fact]
    public async Task Algo_RejectsNullAttachmentsAndInvalidYieldedValuesBeforeSending()
    {
        using var server = new LocalOkxRestServer(new());
        var algo = Client(server).Algo;
        await Assert.ThrowsAsync<ArgumentException>(() => algo.PlaceOrderAsync(Btc, OkxTradeMode.Cross,
            OkxTradeOrderSide.Buy, OkxAlgoOrderType.Trigger, size: 2, triggerPrice: 100, orderPrice: -1,
            attachedAlgoOrders: [null!]));
        await Assert.ThrowsAsync<ArgumentException>(() => algo.AmendOrderAsync(Btc, 101, attachedAlgoOrders: [null!]));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => algo.AmendOrderAsync(Btc, 101,
            advancedChaseParameters: MutateAfterYield(
                new OkxAlgoAdvancedChaseAmendParameters { NewChaseValue = -1 }, row => row.NewChaseValue = 2)));
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task Algo_SmartIcebergKeepsYieldedTrigger()
    {
        using var server = new LocalOkxRestServer(new());
        var trigger = new OkxAlgoSmartIcebergTriggerParameters
        {
            TriggerAction = OkxAlgoSmartIcebergTriggerAction.Start,
            TriggerStrategy = OkxAlgoSmartIcebergTriggerStrategy.Price,
            TriggerPrice = 100
        };
        await Client(server).Algo.PlaceOrderAsync(Btc, OkxTradeMode.Cross, OkxTradeOrderSide.Buy, OkxAlgoOrderType.SmartIceberg,
            size: 100, sizeLimit: 5, limitOrderNumber: 20, aggressiveness: OkxAlgoSmartIcebergAggressiveness.Mid,
            smartIcebergTriggerParameters: MutateAfterYield(trigger, row => row.TriggerPrice = 80));

        var item = Assert.Single(SignedBody(server, "trade/order-algo")["triggerParams"]!);
        Assert.Equal("100", (string?)item["triggerPx"]);
    }

    [Theory]
    [InlineData("grid/order-algo")]
    [InlineData("grid/amend-order-algo")]
    [InlineData("dca/create")]
    [InlineData("dca/amend-order-algo")]
    public async Task GridAndDca_PreserveTriggers(string path)
    {
        using var server = new LocalOkxRestServer(new());
        var api = Client(server);
        var dca = Once(new OkxDcaTriggerParametersRequest
        {
            TriggerAction = OkxDcaTriggerAction.Start, TriggerStrategy = OkxDcaTriggerStrategy.Instant
        });
        switch (path)
        {
            case "grid/order-algo":
                await api.Grid.PlaceOrderAsync("BTC-USDT", OkxGridAlgoOrderType.SpotGrid, 110, 80, 5, quoteSize: 100,
                    triggerParameters: Once(new OkxGridTriggerParametersRequest
                    {
                        TriggerAction = OkxGridAlgoTriggerAction.Stop, TriggerStrategy = OkxGridTriggerStrategy.Price,
                        TriggerPrice = "70", SpotAlgoStopType = OkxGridSpotAlgoStopType.KeepBaseCurrency
                    }));
                break;
            case "grid/amend-order-algo":
                await api.Grid.AmendOrderAsync(11, "BTC-USDT", triggerParameters: Once(new OkxGridOrderAmendRequestTriggerParameters
                {
                    TriggerAction = OkxGridAlgoTriggerAction.Stop, TriggerStrategy = OkxGridTriggerStrategy.Price,
                    TriggerPrice = "70", SpotAlgoStopType = OkxGridSpotAlgoStopType.KeepBaseCurrency
                }));
                break;
            case "dca/create":
                await api.DCA.PlaceOrderAsync("BTC-USDT", OkxDcaAlgoOrderType.SpotDca, 100, 1, 0.1m, dca);
                break;
            default:
                await api.DCA.AmendOrderAsync(11, 0.1m, 1, 1, 0.1m, 0.2m, 100, 50, 1, false, dca);
                break;
        }
        var trigger = Assert.Single(SignedBody(server, "tradingBot/" + path)["triggerParams"]!);
        var grid = path.StartsWith("grid/", StringComparison.Ordinal);
        Assert.Equal(grid ? "stop" : "start", (string?)trigger["triggerAction"]);
        Assert.Equal(grid ? "70" : null, (string?)trigger["triggerPx"]);
        Assert.Equal(grid ? "price" : "instant", (string?)trigger["triggerStrategy"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PositionBuilder_SendsBothSimulationLists(bool graph)
    {
        using var server = new LocalOkxRestServer(new());
        var account = Client(server).Account;
        var positions = Once(new OkxAccountSimulatedPositionRequest
        {
            InstrumentId = Btc, Quantity = 2, AveragePrice = 100.5m, Leverage = graph ? 3 : null
        });
        var assets = Once(new OkxAccountSimulatedAssetRequest { Currency = "USDT", Amount = "500" });
        if (graph)
            await account.PositionBuilderAsync(false, positions, assets, new OkxAccountSimulatedMmrRequest { Leverage = "1" });
        else
            await account.PositionBuilderAsync(accountLevel: null, importExisting: false, simulatedPositions: positions, simulatedAssets: assets);
        var body = SignedBody(server, graph ? "account/position-builder-graph" : "account/position-builder");
        var position = Assert.Single(body["simPos"]!);
        Assert.Equal(Btc, (string?)position["instId"]);
        Assert.Equal("2", position["pos"]!.ToObject<object>());
        Assert.Equal("100.5", position["avgPx"]!.ToObject<object>());
        if (graph) Assert.Equal("3", position["lever"]!.ToObject<object>());
        else Assert.Null(position["lever"]);
        Assert.Equal("500", (string?)Assert.Single(body["simAsset"]!)["amt"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecurringBuy_KeepsAllocationsAndRanges(bool amend)
    {
        using var server = new LocalOkxRestServer(new());
        var api = Client(server).RecurringBuy;
        if (amend)
            await api.AmendPriceRangeAsync(11, Once(new OkxRecurringBuyPriceRange { Currency = "BTC", MinimumPrice = "100" }));
        else
            await api.PlaceOrderAsync("test", Once(new OkxRecurringBuyItem { Currency = "BTC", Ratio = "1" }),
                OkxRecurringBuyPeriod.Daily, null, null, 1, "0", 20, "USDT", OkxTradeMode.Cash);
        var path = "tradingBot/recurring/" + (amend ? "amend-price-range" : "order-algo");
        var row = Assert.Single(SignedBody(server, path)["recurringList"]!);
        Assert.Equal("BTC", (string?)row["ccy"]);
        Assert.Equal(amend ? "100" : "1", (string?)row[amend ? "minPx" : "ratio"]);
    }

    [Fact]
    public async Task Earn_KeepsInvestmentAmount()
    {
        using var server = new LocalOkxRestServer(new());
        await Client(server).Financial.OnChainEarn.PurchaseAsync("101",
            Once(new OkxFinancialOnChainEarnInvestData { Currency = "DOT", Amount = "2" }));
        var row = Assert.Single(SignedBody(server, "finance/staking-defi/purchase")["investData"]!);
        Assert.Equal("DOT", (string?)row["ccy"]);
        Assert.Equal("2", (string?)row["amt"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SignalBot_KeepsInstruments(bool change)
    {
        using var server = new LocalOkxRestServer(new());
        var api = Client(server).SignalBot;
        if (change) await api.SetInstrumentsAsync(11, Once(Btc, Eth), false);
        else await api.CreateSignalBotAsync(22, 2, 100, OkxSignalBotOrderType.MarketOrder, instrumentIds: Once(Btc, Eth));
        var path = "tradingBot/signal/" + (change ? "set-instruments" : "order-algo");
        Assert.Equal(new[] { Btc, Eth }, SignedBody(server, path)["instIds"]!.Values<string>());
    }

    [Fact]
    public async Task Grid_StopSignsTheEntireTenItemArray()
    {
        const string path = "tradingBot/grid/stop-order-algo";
        var orders = Enumerable.Range(1, 10).Select(i => new OkxGridOrderStopRequest
        {
            AlgoOrderId = i, InstrumentId = "BTC-USDT", AlgoOrderType = OkxGridAlgoOrderType.SpotGrid,
            SpotAlgoStopType = OkxGridSpotAlgoStopType.KeepBaseCurrency
        }).ToArray();
        var rows = new JArray(orders.Select(order => new JObject
        {
            ["algoId"] = order.AlgoOrderId.ToString(), ["sCode"] = "0"
        }));
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/" + path] = new JObject { ["code"] = "0", ["data"] = rows }.ToString()
        });
        var result = await Client(server).Grid.StopOrdersAsync(Once(orders));
        Assert.True(result.Success, result.Error?.Message);
        Assert.Equal(10, result.Data.Count);
        var sent = Assert.IsType<JArray>(SignedBody(server, path));
        Assert.Equal(orders.Select(o => o.AlgoOrderId.ToString()), sent.Select(o => (string?)o["algoId"]));
    }

    [Fact]
    public async Task SignalBot_StopUsesRootArrayOfStringIds()
    {
        const string path = "tradingBot/signal/stop-order-algo";
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/" + path] = """{"code":"0","data":[{"algoId":"22","sCode":"0"},{"algoId":"11","sCode":"0"}]}"""
        });
        var result = await Client(server).SignalBot.CancelSignalBotsAsync(Once(11L, 22L));
        var rows = Assert.IsType<JArray>(SignedBody(server, path));
        Assert.Equal(new[] { "11", "22" }, rows.Select(x => (string?)x["algoId"]));
        Assert.All(rows, row => Assert.Equal(JTokenType.String, row["algoId"]!.Type));
        Assert.True(result.Success);
        Assert.Equal(new long[] { 22, 11 }, result.Data);
    }

    [Theory]
    [InlineData("cancel-batch-rfqs", "rfqIds")]
    [InlineData("cancel-batch-rfqs", "clRfqIds")]
    [InlineData("cancel-batch-quotes", "quoteIds")]
    [InlineData("cancel-batch-quotes", "clQuoteIds")]
    public async Task Block_CancelPreservesTheChosenIds(string path, string field)
    {
        using var server = new LocalOkxRestServer(new());
        var block = Client(server).Block;
        var ids = Once("11", "22");
        switch (field)
        {
            case "rfqIds": await block.CancelRfqsAsync(ids); break;
            case "clRfqIds": await block.CancelRfqsAsync(clientRfqIds: ids); break;
            case "quoteIds": await block.CancelQuotesAsync(ids); break;
            default: await block.CancelQuotesAsync(clientQuoteIds: ids); break;
        }
        var body = SignedBody(server, "rfq/" + path);
        Assert.Single(body);
        Assert.Equal(new[] { "11", "22" }, body[field]!.Values<string>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Block_PreservesQuoteAndExecutionLegs(bool create)
    {
        using var server = new LocalOkxRestServer(new());
        var block = Client(server).Block;
        if (create)
            await block.CreateQuoteAsync("11", OkxTradeOrderSide.Buy, Once(new OkxBlockLegQuote
            {
                InstrumentId = Btc, Price = "42000", Size = "3", Side = OkxTradeOrderSide.Buy
            }));
        else
            await block.ExecuteQuoteAsync("11", "22", Once(new OkxBlockLegSize { InstrumentId = Btc, Size = "3" }));
        var row = Assert.Single(SignedBody(server, create ? "rfq/create-quote" : "rfq/execute-quote")["legs"]!);
        Assert.Equal(Btc, (string?)row["instId"]);
        Assert.Equal("3", (string?)row["sz"]);
    }

    [Fact]
    public async Task Block_RfqPreservesCounterpartiesLegsAndNestedAllocations()
    {
        using var server = new LocalOkxRestServer(new());
        var shared = Once(new OkxBlockAllocationLegRequest { InstrumentId = Btc, Size = "2" });
        var first = new OkxBlockAllocationRequest { Account = "sub1", Legs = shared };
        await Client(server).Block.CreateRfqAsync(Once("maker1", "maker2"),
            Once(new OkxBlockLegRequest { InstrumentId = Btc, Size = "4", Side = OkxTradeOrderSide.Buy }),
            accountAllocations: Once(first, first with { Account = "sub2" }));
        var body = SignedBody(server, "rfq/create-rfq");
        Assert.Equal(new[] { "maker1", "maker2" }, body["counterparties"]!.Values<string>());
        Assert.Equal("4", (string?)Assert.Single(body["legs"]!)["sz"]);
        Assert.Equal(new[] { "sub1", "sub2" }, body["acctAlloc"]!.Select(x => (string?)x["acct"]));
        Assert.All(body["acctAlloc"]!, x => Assert.Equal("2", (string?)Assert.Single(x["legs"]!)["sz"]));
        Assert.Same(shared, first.Legs);
    }

    [Fact]
    public async Task EasyConvert_ReadsCurrencyCodeSeparatelyFromFilledAmount()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/trade/easy-convert"] = """
                {"code":"0","data":[{"status":"running","fromCcy":"ADA","toCcy":"OKB",
                 "fillFromSz":"6.5807127","fillToSz":"0.17171580105126","uTime":"1661419684687"}]}
                """
        });
        var result = await Client(server).Trade.PlaceEasyConvertOrderAsync(Once("ADA"), "OKB");
        Assert.True(result.Success);
        var row = Assert.Single(result.Data);
        Assert.Equal("OKB", row.ToCurrencyCode);
        Assert.Equal(0.17171580105126m, row.ToFilledAmount);
    }

    [Fact]
    public async Task RecurringBuy_SignsBothOneShotCollectionsAndImmediateTrigger()
    {
        using var server = new LocalOkxRestServer(new());
        await Client(server).RecurringBuy.PlaceOrderAsync(new OkxRecurringBuyPlaceOrderRequest
        {
            StrategyName = "test",
            RecurringList = Once(new OkxRecurringBuyItem { Currency = "BTC", Ratio = "1", MaximumPrice = "" }),
            Amount = 10, InvestmentCurrency = "USDC", TradeQuoteCurrency = "USDC", TradeMode = OkxTradeMode.Cross,
            Period = OkxRecurringBuyPeriod.Hourly, RecurringHour = 8, RecurringTime = 23, TimeZone = "-12",
            SourceCodes = Once("2", "1", "3"), RecurringTimeType = OkxRecurringBuyTimeType.Immediate
        });
        var body = SignedBody(server, "tradingBot/recurring/order-algo");
        Assert.Equal(new[] { "2", "1", "3" }, body["source"]!.Values<string>());
        Assert.All(body["source"]!, item => Assert.Equal(JTokenType.String, item.Type));
        Assert.Equal("2", (string?)body["recurringTimeType"]);
        Assert.Equal("8", (string?)body["recurringHour"]);
        Assert.Equal("23", (string?)body["recurringTime"]);
        Assert.Equal("-12", (string?)body["timeZone"]);
        Assert.Equal("USDC", (string?)body["tradeQuoteCcy"]);
        var currency = Assert.Single(body["recurringList"]!);
        Assert.Equal("BTC", (string?)currency["ccy"]);
        Assert.Equal("", (string?)currency["maxPx"]);
        Assert.Null(currency["minPx"]);
    }

    [Fact]
    public async Task RecurringBuy_FreezesEachReusedItemIncludingPriceLimits()
    {
        static IEnumerable<OkxRecurringBuyItem> Items()
        {
            var row = new OkxRecurringBuyItem { Currency = "BTC", Ratio = "0.5", MinimumPrice = "100", MaximumPrice = "" };
            yield return row;
            row.Currency = "ETH";
            row.MinimumPrice = row.MaximumPrice = null;
            yield return row;
        }

        using var server = new LocalOkxRestServer(new());
        await Client(server).RecurringBuy.PlaceOrderAsync("test", Items(), OkxRecurringBuyPeriod.Daily,
            null, null, 1, "0", 20, "USDT", OkxTradeMode.Cash);
        var rows = SignedBody(server, "tradingBot/recurring/order-algo")["recurringList"]!;
        Assert.Equal(new[] { "BTC", "ETH" }, rows.Select(row => (string?)row["ccy"]));
        Assert.Equal("100", (string?)rows[0]!["minPx"]);
        Assert.Equal("", (string?)rows[0]!["maxPx"]);
        Assert.Null(rows[1]!["minPx"]);
        Assert.Null(rows[1]!["maxPx"]);
    }

    [Theory]
    [InlineData("0", 51000, "rejected")]
    [InlineData("2", 2, "partial")]
    public async Task SignalBot_StopKeepsOnlyConfirmedTargets(string code, int expectedCode, string message)
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/tradingBot/signal/stop-order-algo"] = $$"""
                {"code":"{{code}}","msg":"partial","data":[
                 {"algoId":"22","sCode":"51000","sMsg":"rejected"},{"algoId":"11","sCode":"0"}]}
                """
        });
        var result = await Client(server).SignalBot.CancelSignalBotsAsync(Once(11L, 22L));
        Assert.False(result.Success);
        Assert.Equal(expectedCode, result.Error!.Code);
        Assert.Contains(message, result.Error.Message);
        Assert.Equal(11L, Assert.Single(result.Data));
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("""[{"algoId":"11","sCode":"0"}]""", true)]
    [InlineData("""[{"algoId":"11","sCode":"0"},{"algoId":"33","sCode":"0"}]""", true)]
    [InlineData("""[{"algoId":"11","sCode":"0"},{"algoId":"11","sCode":"0"}]""", false)]
    [InlineData("""[{"algoId":"11","sCode":"0"},{"algoId":"22"}]""", true)]
    [InlineData("[]", false)]
    public async Task SignalBot_StopRejectsAmbiguousOutcomes(string rows, bool hasConfirmed)
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/tradingBot/signal/stop-order-algo"] = """{"code":"0","data":""" + rows + "}"
        });
        var result = await Client(server).SignalBot.CancelSignalBotsAsync(Once(11L, 22L));
        Assert.False(result.Success);
        if (hasConfirmed) Assert.Equal(11L, Assert.Single(result.Data));
        else Assert.Empty(result.Data);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task SignalBot_StopRejectsInvalidTargetsWithoutSending()
    {
        using var server = new LocalOkxRestServer(new());
        var bot = Client(server).SignalBot;
        foreach (long[] ids in new long[][] { [], [0], [-1], [11, 11], [1,2,3,4,5,6,7,8,9,10,11] })
            await Assert.ThrowsAsync<ArgumentException>(() => bot.CancelSignalBotsAsync(ids));
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task BrokenIterator_NeverSendsAPartialRepayment()
    {
        static IEnumerable<string> Broken()
        {
            yield return "ETH";
            throw new InvalidOperationException("source unavailable");
        }

        using var server = new LocalOkxRestServer(new());
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Client(server).Trade.PlaceOneClickRepayOrderV2Async("USDT", Broken()));
        Assert.Empty(server.Requests);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConvertAndOriginalRepay_RejectEmptyOversizedOrOverlappingCurrencies(bool convert)
    {
        using var server = new LocalOkxRestServer(new());
        var trade = Client(server).Trade;
        Task Send(IEnumerable<string> source) => convert
            ? trade.PlaceEasyConvertOrderAsync(source, "USDT")
            : trade.PlaceOneClickRepayOrderAsync(source, "USDT");

        await Assert.ThrowsAsync<ArgumentException>(() => Send([]));
        await Assert.ThrowsAsync<ArgumentException>(() => Send(Once("BTC", "USDT")));
        await Assert.ThrowsAsync<ArgumentException>(() => Send(Once("A", "B", "C", "D", "E", "F")));
        Assert.Empty(server.Requests);
        await Send(Once("ADA", "ETH", "BTC", "DOT", "SOL"));
        var body = SignedBody(server, convert ? "trade/easy-convert" : "trade/one-click-repay");
        Assert.Equal(5, body[convert ? "fromCcy" : "debtCcy"]!.Count());
    }

    [Fact]
    public async Task RepayV2_DoesNotApplyOriginalCurrencyRestrictions()
    {
        using var server = new LocalOkxRestServer(new());
        await Client(server).Trade.PlaceOneClickRepayOrderV2Async("USDC", Once("USDC", "BTC"));
        var body = SignedBody(server, "trade/one-click-repay-v2");
        Assert.Equal(new[] { "USDC", "BTC" }, body["repayCcyList"]!.Values<string>());
    }

    [Fact]
    public async Task CustomCollateral_RequiresCurrencies()
    {
        using var server = new LocalOkxRestServer(new());
        var account = Client(server).Account;
        await Assert.ThrowsAsync<ArgumentNullException>(() => account.SetCollateralAssetsAsync(OkxAccountCollateralAssetsMode.Custom, false));
        await Assert.ThrowsAsync<ArgumentException>(() => account.SetCollateralAssetsAsync(OkxAccountCollateralAssetsMode.Custom, false, []));
        Assert.Empty(server.Requests);
        await account.SetCollateralAssetsAsync(OkxAccountCollateralAssetsMode.All, true);
        Assert.Null(SignedBody(server, "account/set-collateral-assets")["ccyList"]);
    }

    [Fact]
    public async Task Block_CancelEnforcesLimitAndReadsSharedIdsOnce()
    {
        using var server = new LocalOkxRestServer(new());
        var block = Client(server).Block;
        var ids = Enumerable.Range(1, 101).Select(id => id.ToString()).ToArray();
        await Assert.ThrowsAsync<ArgumentException>(() => block.CancelQuotesAsync());
        await Assert.ThrowsAsync<ArgumentException>(() => block.CancelQuotesAsync(ids));
        await Assert.ThrowsAsync<ArgumentException>(() => block.CancelRfqsAsync(clientRfqIds: ids));
        Assert.Empty(server.Requests);
        var shared = Once(ids[..100]);
        await block.CancelRfqsAsync(shared, shared);
        var body = SignedBody(server, "rfq/cancel-batch-rfqs");
        Assert.Equal(ids[..100], body["rfqIds"]!.Values<string>());
        Assert.True(JToken.DeepEquals(body["rfqIds"], body["clRfqIds"]));
    }

    [Fact]
    public async Task Block_RfqRejectsSixteenthLegInsteadOfTruncating()
    {
        using var server = new LocalOkxRestServer(new());
        var block = Client(server).Block;
        var legs = Enumerable.Range(1, 16).Select(i => new OkxBlockLegRequest
        {
            InstrumentId = $"TEST{i}-USDT", Side = OkxTradeOrderSide.Buy, Size = "1"
        });
        await Assert.ThrowsAsync<ArgumentException>(() => block.CreateRfqAsync(["maker"], legs));
        Assert.Empty(server.Requests);
        await block.CreateRfqAsync(["maker"], legs.Take(15));
        Assert.Equal(15, SignedBody(server, "rfq/create-rfq")["legs"]!.Count());
    }

    [Fact]
    public async Task Grid_OptionalTriggersDistinguishOmittedFromEmpty()
    {
        foreach (var omit in new[] { true, false })
        {
            using var server = new LocalOkxRestServer(new());
            await Client(server).Grid.AmendOrderAsync(11, "BTC-USDT", stopLossTriggerPrice: 70, triggerParameters: omit ? null : []);
            var triggers = SignedBody(server, "tradingBot/grid/amend-order-algo")["triggerParams"];
            if (omit) Assert.Null(triggers);
            else Assert.Empty(Assert.IsType<JArray>(triggers));
        }
    }

    [Fact]
    public async Task SignalBot_MalformedPartialResponsePreservesReadableSibling()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/tradingBot/signal/stop-order-algo"] = """
                {"code":"2","msg":"partial","data":[{"algoId":"22"},{"algoId":"11","sCode":"0"}]}
                """
        });
        var result = await Client(server).SignalBot.CancelSignalBotsAsync(Once(11L, 22L));
        Assert.False(result.Success);
        Assert.Equal(2, result.Error!.Code);
        Assert.Equal(11L, Assert.Single(result.Data));
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task SignalBot_CancellationDoesNotConsumePreCanceledInputAndAllowsTenTargets()
    {
        using var server = new LocalOkxRestServer(new());
        var bot = Client(server).SignalBot;
        var ids = Once(Enumerable.Range(1, 10).Select(i => (long)i).ToArray());
        var canceled = await bot.CancelSignalBotsAsync(ids, new CancellationToken(true));
        Assert.False(canceled.Success);
        Assert.Empty(server.Requests);
        await bot.CancelSignalBotsAsync(ids);
        Assert.Equal(10, SignedBody(server, "tradingBot/signal/stop-order-algo").Count());
    }

    [Theory]
    [InlineData("""{"code":"0","data":[{"algoId":"","sCode":"51000","sMsg":"invalid"}]}""", 51000)]
    [InlineData("""{"code":"50011","data":[{"algoId":"11","sCode":"0"}]}""", 50011)]
    [InlineData("""{"data":[{"algoId":"11","sCode":"0"}]}""", null)]
    public async Task SignalBot_StopRequiresValidEnvelopeAndKeepsRejectionCode(string reply, int? expectedCode)
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/tradingBot/signal/stop-order-algo"] = reply
        });
        var result = await Client(server).SignalBot.CancelSignalBotsAsync(Once(11L));
        Assert.False(result.Success);
        Assert.Equal(expectedCode, result.Error!.Code);
        Assert.True(result.Data is null or { Count: 0 });
        Assert.Single(server.Requests);
    }
}
