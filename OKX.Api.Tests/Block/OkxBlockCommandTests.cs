using ApiSharp.Models;
using ApiSharp.Throttling;
using Newtonsoft.Json.Linq;
using OKX.Api.Block;
using OKX.Api.Common;
using OKX.Api.Tests.TestInfrastructure;
using OKX.Api.Trade;

namespace OKX.Api.Tests.Block;

public class OkxBlockCommandTests
{
    private const string Empty = """{"code":"0","data":[]}""";
    private const string Instrument = "BTC-USDT";
    private const OkxTradeOrderSide Buy = OkxTradeOrderSide.Buy;
    private const string Rfq = "create-rfq";
    private const string Quote = "create-quote";
    private const string Execute = "execute-quote";
    private const string Mmp = "mmp-config";
    private const string Countdown = "cancel-all-after";
    private const string Products = "maker-instrument-settings";
    private const string Cancel = "cancel-quote";
    private const string Batch = "cancel-batch-quotes";

    private static OkxBlockLegRequest Leg(string size = "2") =>
        new() { InstrumentId = Instrument, Size = size, Side = Buy };

    private static OkxBlockLegQuote Bid() =>
        new() { InstrumentId = Instrument, Size = "2", Price = "100", Side = Buy };

    private static LocalOkxRestServer Server(string path, string reply) =>
        new(new() { ["POST /api/v5/rfq/" + path] = reply });

    private static OkxBlockRestClient Client(LocalOkxRestServer server, bool raw = false) =>
        new OkxRestApiClient(new OkxRestApiOptions(new OkxApiCredentials("key", "secret", "pass"))
        {
            BaseAddress = server.BaseAddress, AutoTimestamp = false, RawResponse = raw
        }).Block;

    private static async Task<bool> Send(OkxBlockRestClient api, string path) => path switch
    {
        Rfq => (await api.CreateRfqAsync(["maker"], [Leg()], "R1")).Success,
        Quote => (await api.CreateQuoteAsync("41", Buy, [Bid()], "Q1")).Success,
        Execute => (await api.ExecuteQuoteAsync("41", "007")).Success,
        "cancel-rfq" => (await api.CancelRfqAsync("41")).Success,
        "cancel-batch-rfqs" => (await api.CancelRfqsAsync(["41"])).Success,
        "cancel-all-rfqs" => (await api.CancelAllRfqsAsync()).Success,
        Cancel => (await api.CancelQuoteAsync("007")).Success,
        Batch => (await api.CancelQuotesAsync(["007"])).Success,
        "cancel-all-quotes" => (await api.CancelAllQuotesAsync()).Success,
        Countdown => (await api.CancelAllQuotesAfterAsync(60)).Success,
        Mmp => (await api.SetMmpAsync(5000, 2000, 100)).Success,
        "mmp-reset" => (await api.ResetMmpAsync()).Success,
        Products => (await api.SetQuoteProductsAsync([new() { InstrumentType = OkxInstrumentType.Spot, IncludeAll = true }])).Success,
        _ => throw new ArgumentOutOfRangeException(nameof(path))
    };

    [Theory]
    [InlineData(Rfq)]
    [InlineData(Quote)]
    [InlineData(Execute)]
    [InlineData("cancel-rfq")]
    [InlineData("cancel-batch-rfqs")]
    [InlineData("cancel-all-rfqs")]
    [InlineData(Cancel)]
    [InlineData(Batch)]
    [InlineData("cancel-all-quotes")]
    [InlineData(Countdown)]
    [InlineData(Mmp)]
    [InlineData("mmp-reset")]
    [InlineData(Products)]
    public async Task Commands_DoNotConfirmMissingResultsOrRetry(string path)
    {
        foreach (var data in new[] { "[]", "null", "[{}]", "[null]", "[{},{}]" })
        {
            using var server = Server(path, $$"""{"code":"0","data":{{data}}}""");
            Assert.False(await Send(Client(server), path));
            Assert.Single(server.Requests);
        }
    }

    [Theory]
    [InlineData(Cancel, """{"quoteId":"7","sCode":"0"}""")]
    [InlineData(Cancel, """{"quoteId":"007"}""")]
    [InlineData(Cancel, """{"quoteId":"007","sCode":false}""")]
    [InlineData(Cancel, """{"rfqId":"007","sCode":"0"}""")]
    [InlineData("cancel-rfq", """{"rfqId":"42","sCode":"0"}""")]
    [InlineData("cancel-rfq", """{"rfqId":41,"sCode":"0"}""")]
    [InlineData("cancel-rfq", """{"rfqId":"41","sCode":"00"}""")]
    [InlineData(Batch, """{"quoteId":"007","sCode":"70001"}""")]
    [InlineData("cancel-batch-rfqs", """{"rfqId":"41","sCode":"70000"}""")]
    public async Task Cancellations_RequireMatchingStringIdsAndItemStatus(string path, string row)
    {
        using var server = Server(path, $$"""{"code":"0","data":[{{row}}]}""");
        Assert.False(await Send(Client(server), path));
    }

    [Theory]
    [InlineData("0", 70001)]
    [InlineData("2", 2)]
    public async Task QuoteBatch_PreservesReorderedPartialOutcomes(string code, int error)
    {
        var reply = $$"""
            {"code":"{{code}}","data":[{"quoteId":"22","sCode":"70001","sMsg":"missing"},{"quoteId":"11","sCode":"0"}]}
            """;
        using var server = Server(Batch, reply);
        var result = await Client(server, raw: true).CancelQuotesAsync(["11", "22"]);
        Assert.False(result.Success);
        Assert.Equal(error, result.Error!.Code);
        Assert.Equal(reply, result.Raw);
        Assert.Equal(new long[] { 22, 11 }, result.Data.Select(row => row.QuoteId));
        Assert.Equal("70001", result.Data[0].ErrorCode);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("cancel-all-rfqs")]
    [InlineData("cancel-all-quotes")]
    [InlineData("mmp-reset")]
    public async Task BulkCommands_RequireOneValidTimestampWithoutItemStatus(string path)
    {
        foreach (var ts in new[] { "0", "\"0\"", "\"-100\"", "true", "1234567890123", "\"1e12\"", "\"9223372036854775807\"" })
        {
            using var invalid = Server(path, "{\"code\":\"0\",\"data\":[{\"ts\":" + ts + "}]}");
            Assert.False(await Send(Client(invalid), path));
        }
        using var valid = Server(path, """{"code":"0","data":[{"ts":"1697026383085"}]}""");
        Assert.True(await Send(Client(valid), path));
    }

    [Theory]
    [InlineData(Countdown, """{"ts":"1587971400","triggerTime":"0"}""")]
    [InlineData(Mmp, """{"timeInterval":"0","frozenInterval":"2000","countLimit":"100"}""")]
    [InlineData(Rfq, """{"rfqId":"41","state":"failed","clRfqId":"R1"}""")]
    [InlineData(Quote, """{"quoteId":"007","state":"active","clQuoteId":"Q1","rfqId":"42"}""")]
    [InlineData(Execute, """{"blockTdId":"44","quoteId":"007","rfqId":"42"}""")]
    public async Task UnexpectedOutcomes_FailEvenUnderCodeZero(string path, string row)
    {
        using var server = Server(path, $$"""{"code":"0","data":[{{row}}]}""");
        Assert.False(await Send(Client(server), path));
    }

    [Fact]
    public async Task Quote_CancelKeepsLeadingZerosAndUsesExchangeIdFirst()
    {
        using var server = Server(Cancel, """{"code":"0","data":[{"quoteId":"007","clQuoteId":"other","sCode":"0"}]}""");
        var result = await Client(server).CancelQuoteAsync("007", "Bond007", "41");
        Assert.True(result.Success, result.Error?.Message);
        Assert.Equal("007", result.Data.QuoteIdText);
        Assert.Equal(7, result.Data.QuoteId);
        Assert.True(JToken.DeepEquals(JObject.Parse("""{"quoteId":"007","clQuoteId":"Bond007","rfqId":"41"}"""),
            JObject.Parse(Assert.Single(server.Requests).Body)));
    }

    [Theory]
    [InlineData("R1", true)]
    [InlineData("r1", false)]
    [InlineData("", false)]
    public async Task ClientIdOnly_RequiresExactClientEcho(string echo, bool success)
    {
        using var server = Server("cancel-rfq", $$"""
            {"code":"0","data":[{"rfqId":"900719925474099300000","clRfqId":"{{echo}}","sCode":"0"}]}
            """);
        var result = await Client(server).CancelRfqAsync(clientRfqId: "R1");
        Assert.Equal(success, result.Success);
        Assert.Equal("900719925474099300000", result.Data.RfqIdText);
        Assert.Equal(0, result.Data.RfqId);
    }

    [Fact]
    public async Task RfqBatch_MatchesInResponseOrderWithoutEnumeratingTwice()
    {
        var reads = 0;
        IEnumerable<string> Ids()
        {
            Assert.Equal(1, ++reads);
            yield return "r1";
            yield return "r2";
        }
        using var server = Server("cancel-batch-rfqs", """
            {"code":"0","data":[{"rfqId":"22","clRfqId":"r2","sCode":"0"},{"rfqId":"11","clRfqId":"r1","sCode":"0"}]}
            """);
        var result = await Client(server).CancelRfqsAsync(clientRfqIds: Ids());
        Assert.True(result.Success, result.Error?.Message);
        Assert.Equal(new[] { "22", "11" }, result.Data.Select(row => row.RfqIdText));
        Assert.Equal(1, reads);
    }

    [Theory]
    [InlineData("0", """{"quoteId":"11","sCode":"0"}""", 2)]
    [InlineData("0", """{"quoteId":"33","sCode":"0"}""", 2)]
    [InlineData("0", """{"quoteId":"22","sCode":false}""", 1)]
    [InlineData("0", """{"quoteId":"22"}""", 1)]
    [InlineData("0", "null", 1)]
    [InlineData("1", """{"quoteId":"22","sCode":"0"}""", 2)]
    [InlineData("2", """{"quoteId":"22","sCode":"0"}""", 2)]
    public async Task Batch_UnconfirmedRepliesKeepReadableRows(string code, string second, int count)
    {
        using var server = Server(Batch, $$"""
            {"code":"{{code}}","data":[{"quoteId":"11","sCode":"0"},{{second}}]}
            """);
        var result = await Client(server).CancelQuotesAsync(["11", "22"]);
        Assert.False(result.Success);
        Assert.Contains("Reconcile", result.Error!.Message);
        Assert.Equal(count, result.Data.Count);
        Assert.Equal("11", result.Data[0].QuoteIdText);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1")]
    public async Task Rejection_PreservesSpecificErrorWhenIdIsAbsent(string code)
    {
        using var server = Server(Cancel, $$"""
            {"code":"{{code}}","data":[{"quoteId":"","sCode":"70400","sMsg":"replaced","subCode":"detail"}]}
            """);
        var result = await Client(server).CancelQuoteAsync("007");
        Assert.False(result.Success);
        Assert.Equal(70400, result.Error!.Code);
        Assert.Equal("detail", result.Error.Data);
        Assert.Equal("70400", result.Data.ErrorCode);
        Assert.Empty(result.Raw!);
    }

    [Theory]
    [InlineData(60, "1587971400", "1587971460", true)]
    [InlineData(10, "1587971400000", "1587971410000", true)]
    [InlineData(120, "1587971400", "1587971520", true)]
    [InlineData(0, "1587971400", "0", true)]
    [InlineData(0, "1587971400", "1587971460", false)]
    [InlineData(60, "1587971400", "1587971459", false)]
    [InlineData(60, "1587971400", "1587971460000", false)]
    public async Task Countdown_VerifiesRequestedProtectionAndNormalizesSeconds(int timeout, string timestamp, string trigger, bool success)
    {
        var reply = $$"""{"code":"0","data":[{"ts":"{{timestamp}}","triggerTime":"{{trigger}}"}]}""";
        using var server = Server(Countdown, reply);
        var result = await Client(server, raw: true).CancelAllQuotesAfterAsync(timeout);
        Assert.Equal(success, result.Success);
        Assert.Equal(reply, result.Raw);
        Assert.Equal(timeout.ToString(), (string?)JObject.Parse(Assert.Single(server.Requests).Body)["timeOut"]);
        if (success)
        {
            Assert.Equal(1587971400000, result.Data.Timestamp);
            Assert.Equal(timeout == 0 ? 0 : result.Data.Timestamp + timeout * 1000L, result.Data.TriggerTimestamp);
        }
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(600000, 0, 100)]
    [InlineData(5000, 2000, 100)]
    public async Task Mmp_RequiresAnExactEcho(int window, int frozen, int count)
    {
        var row = $$"""{"timeInterval":"{{window}}","frozenInterval":"{{frozen}}","countLimit":"{{count}}"}""";
        using var server = Server(Mmp, $$"""{"code":"0","data":[{{row}}]}""");
        var result = await Client(server).SetMmpAsync(window, frozen, count);
        Assert.True(result.Success, result.Error?.Message);
        Assert.True(JToken.DeepEquals(JObject.Parse(row), JObject.Parse(Assert.Single(server.Requests).Body)));
    }

    private static OkxBlockAllocationRequest Allocation(string account, string size) => new()
    {
        Account = account, Legs = [new() { InstrumentId = Instrument, Size = size }]
    };

    [Theory]
    [InlineData("R1", "active", true)]
    [InlineData("R1", "filled", true)]
    [InlineData("R1", "failed", false)]
    [InlineData("r1", "active", false)]
    public async Task Rfq_ChecksClientAndState(string clientId, string state, bool success)
    {
        using var server = Server(Rfq, $$"""
            {"code":"0","data":[{"rfqId":"41","clRfqId":"{{clientId}}","state":"{{state}}",
            "legs":[{"instId":"BTC-USDT","sz":"2.0","side":"buy"}]}]}
            """);
        Assert.Equal(success, await Send(Client(server), Rfq));
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("100.00", "41", "Q1", true)]
    [InlineData("101", "41", "Q1", false)]
    [InlineData("100", "42", "Q1", false)]
    [InlineData("100", "41", "q1", false)]
    public async Task Quote_ChecksTargetPriceAndClientId(string price, string rfq, string clientId, bool success)
    {
        using var server = Server(Quote, $$"""
            {"code":"0","data":[{"rfqId":"{{rfq}}","clQuoteId":"{{clientId}}","quoteId":"007",
            "state":"active","quoteSide":"buy","legs":[{"instId":"BTC-USDT","sz":"2","px":"{{price}}","side":"buy"}]}]}
            """);
        Assert.Equal(success, await Send(Client(server), Quote));
    }

    [Theory]
    [InlineData("sub2", "0", "1", true)]
    [InlineData("sub2", "51000", "1", false)]
    [InlineData("sub1", "0", "1", false)]
    [InlineData("sub2", "0", "2", false)]
    public async Task GroupRfq_RequiresExactAccountsSizesAndStatuses(string second, string status, string size, bool success)
    {
        using var server = Server(Rfq, $$"""
            {"code":"0","data":[{"rfqId":"41","groupId":"g1","state":"active",
            "legs":[{"instId":"BTC-USDT","sz":"2","side":"buy"}],
            "acctAlloc":[{"acct":"sub1","sCode":"0","legs":[{"instId":"BTC-USDT","sz":"1"}]},
            {"acct":"{{second}}","sCode":"{{status}}","legs":[{"instId":"BTC-USDT","sz":"{{size}}"}]}]}]}
            """);
        var result = await Client(server).CreateRfqAsync(["maker"], [Leg()],
            accountAllocations: [Allocation("sub2", "1"), Allocation("sub1", "1")]);
        Assert.Equal(success, result.Success);
        Assert.Equal(status, result.Data.AccountLevelAllocations[1].Code);
    }

    [Theory]
    [InlineData("007", "41", "51", "101", true)]
    [InlineData("7", "41", "51", "101", false)]
    [InlineData("007", "43", "51", "101", false)]
    [InlineData("007", "41", "", "101", false)]
    [InlineData("007", "41", "51", "", false)]
    public async Task Execution_NeedsMatchingRfqQuoteAndExecutionEvidence(string quote, string rfq, string block, string trade, bool success)
    {
        using var server = Server(Execute, $$"""
            {"code":"0","data":[{"rfqId":"{{rfq}}","quoteId":"{{quote}}","blockTdId":"{{block}}","cTime":"1697026383085",
            "legs":[{"instId":"BTC-USDT","px":"100","sz":"2","side":"buy","tradeId":"{{trade}}"}]}]}
            """);
        var result = await Client(server).ExecuteQuoteAsync("41", "007", [new() { InstrumentId = Instrument, Size = "2" }]);
        Assert.Equal(success, result.Success);
        var item = Assert.Single(result.Data);
        Assert.Equal(quote, item.QuoteIdText);
        Assert.Equal(success, item.IsSuccessful);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("0", "0", "52", "102", true)]
    [InlineData("0", "51000", "", "", false)]
    [InlineData("2", "51000", "", "", false)]
    [InlineData("0", "0", "", "102", false)]
    [InlineData("0", "0", "52", "", false)]
    public async Task GroupExecution_PreservesAccountOutcomesWithEmptyParentIds(
        string code, string status, string block, string trade, bool success)
    {
        using var server = Server(Execute, $$"""
            {"code":"{{code}}","data":[{"rfqId":"41","quoteId":"007","blockTdId":"","cTime":"1697026383085",
            "legs":[{"instId":"BTC-USDT","px":"100","sz":"2","side":"buy","tradeId":""}],
            "acctAlloc":[{"acct":"0","sCode":"0","blockTdId":"51","legs":[{"sz":"1","tradeId":"101"}]},
            {"acct":"sub","sCode":"{{status}}","blockTdId":"{{block}}","legs":[{"sz":"1","tradeId":"{{trade}}"}]}]}]}
            """);
        var result = await Client(server).ExecuteQuoteAsync("41", "007");
        Assert.Equal(success, result.Success);
        var item = Assert.Single(result.Data);
        Assert.Null(item.BlockTradeId);
        Assert.Empty(Assert.Single(item.Legs).TradeIdText);
        Assert.Equal("51", item.AccountLevelAllocations[0].BlockTradeId);
        Assert.Equal(status, item.AccountLevelAllocations[1].Code);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task InvalidActions_AreRejectedBeforeDispatch()
    {
        using var server = Server(Quote, Empty);
        var api = Client(server);
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CancelRfqAsync());
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CancelQuoteAsync(rfqId: "41"));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CancelQuoteAsync(" "));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CancelRfqsAsync(["41", "41"]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CancelQuotesAsync(clientQuoteIds: ["A", "A"]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateRfqAsync(["maker"], [Leg()], new string('x', 33)));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateRfqAsync(["maker"], [Leg() with { LimitPrice = "100" }, Leg()]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateRfqAsync(["maker"], [Leg("0")]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateQuoteAsync("41", Buy, [Bid() with { Price = "" }]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateQuoteAsync("41", Buy, [Bid()], expiresIn: 9));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateQuoteAsync("41", Buy, [Bid()], expiresIn: 121));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateQuoteAsync("41", Buy, [Bid()], null, false, null, "bad-tag"));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.ExecuteQuoteAsync("41", "007", []));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.ExecuteQuoteAsync("41", "", null));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.SetMmpAsync(600001, 100, 1));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.SetMmpAsync(100, -1, 1));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.SetMmpAsync(100, 1, -1));
        foreach (var timeout in new[] { -1, 1, 9, 121 })
            await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CancelAllQuotesAfterAsync(timeout));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.SetQuoteProductsAsync([]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.SetQuoteProductsAsync(
            [new() { InstrumentType = OkxInstrumentType.Swap, Data = [new() { InstrumentId = Instrument }] }]));
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task GroupInputs_CheckTotalsRatiosAndAccountLimits()
    {
        using var server = Server(Rfq, Empty);
        var api = Client(server);
        const string eth = "ETH-USDT";
        var legs = new[] { Leg("0.3"), Leg("0.6") with { InstrumentId = eth } };
        OkxBlockAllocationRequest Account(string name, string btcSize, string ethSize) => new()
        {
            Account = name,
            Legs = [new() { InstrumentId = eth, Size = ethSize }, new() { InstrumentId = Instrument, Size = btcSize }]
        };
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateRfqAsync(["m"], legs,
            accountAllocations: [Account("0", "0.1", "0.3"), Account("sub", "0.2", "0.3")]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateRfqAsync(["m"], legs,
            accountAllocations: [Account("sub", "0.1", "0.2")]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateRfqAsync(["m"], [Leg()],
            accountAllocations: [Allocation("sub", "1"), Allocation("sub", "1")]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateRfqAsync(["m"], [Leg("11")],
            accountAllocations: Enumerable.Range(1, 11).Select(i => Allocation("sub" + i, "1"))));
        Assert.Empty(server.Requests);
        await api.CreateRfqAsync(["m"], legs, accountAllocations: [Account("0", "0.1", "0.20"), Account("sub", "0.2", "0.4")]);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task MakerSettings_CaptureNestedDataBeforeTheNextYield()
    {
        IEnumerable<OkxBlockQuoteProductRequest> ProductsOnce()
        {
            var entry = new OkxBlockQuoteProductRequestData { InstrumentFamily = "BTC-USDT", MaximumBlockSize = "1" };
            var request = new OkxBlockQuoteProductRequest { InstrumentType = OkxInstrumentType.Swap, Data = [entry] };
            yield return request;
            request.InstrumentType = OkxInstrumentType.Futures;
            entry.MaximumBlockSize = "20";
            yield return request;
        }
        using var server = Server(Products, """{"code":"0","data":[{"result":true}]}""");
        var result = await Client(server).SetQuoteProductsAsync(ProductsOnce());
        Assert.True(result.Success);
        var body = JArray.Parse(Assert.Single(server.Requests).Body);
        Assert.Equal("SWAP", (string?)body[0]["instType"]);
        Assert.Equal("1", (string?)body[0]["data"]![0]!["maxBlockSz"]);
        Assert.Equal("20", (string?)body[1]["data"]![0]!["maxBlockSz"]);
    }

    [Fact]
    public async Task History_AnyChildFilledIsNotFullGroupSuccess()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/rfq/trades"] = """
                {"code":"0","data":[{"rfqId":"41","quoteId":"007","isSuccessful":true,"blockTdId":"",
                 "legs":[{"instId":"BTC-USDT","tradeId":"","px":"100","sz":"1","side":"buy"}],
                 "acctAlloc":[{"acct":"0","errorCode":"0","blockTdId":"51"},{"acct":"sub","errorCode":"51000","blockTdId":""}]}]}
                """
        });
        var result = await Client(server).GetTradesAsync(rfqId: "41", quoteId: "007");
        Assert.True(result.Success);
        var item = Assert.Single(result.Data);
        Assert.True(item.IsSuccessful);
        Assert.Equal("007", item.QuoteIdText);
        Assert.Null(item.BlockTradeId);
        Assert.Empty(Assert.Single(item.Legs).TradeIdText);
        Assert.Equal("51000", item.AccountLevelAllocations[1].Code);
    }

    [Fact]
    public async Task Batch_RepeatedExchangeIdCannotConfirmTwoClientTargets()
    {
        using var server = Server(Batch, """
            {"code":"0","data":[{"quoteId":"11","clQuoteId":"q1","sCode":"0"},{"quoteId":"11","clQuoteId":"q2","sCode":"0"}]}
            """);
        var result = await Client(server).CancelQuotesAsync(clientQuoteIds: ["q1", "q2"]);
        Assert.False(result.Success);
        Assert.Contains("Reconcile", result.Error!.Message);
        Assert.Equal(2, result.Data.Count);
    }

    [Theory]
    [InlineData("1649670009", true)]
    [InlineData("1649670009000", true)]
    [InlineData("16496700090", false)]
    public async Task Execution_KeepsTextBlockIdAndReadsSampleOrTableTimestamp(string time, bool success)
    {
        using var server = Server(Execute, $$"""
            {"code":"0","data":[{"rfqId":"41","quoteId":"007","blockTdId":"00180184","cTime":"{{time}}",
            "legs":[{"instId":"BTC-USDT","px":"100","sz":"2","side":"buy","tradeId":"00101"}]}]}
            """);
        var result = await Client(server).ExecuteQuoteAsync("41", "007");
        Assert.Equal(success, result.Success);
        var item = Assert.Single(result.Data);
        Assert.Equal("00180184", item.BlockTradeIdText);
        Assert.Equal(180184L, item.BlockTradeId);
        Assert.Equal("00101", Assert.Single(item.Legs).TradeIdText);
        if (success) Assert.Equal(1649670009000L, item.CreateTimestamp);
    }

    [Theory]
    [InlineData("2", "1", "0.5", false)]
    [InlineData("2", "1", "1.5", false)]
    [InlineData("2", "1", "1.00", true)]
    [InlineData("0.3", "0.1", "0.20", true)]
    [InlineData("10", "10", "0.0000000000000000000000000001", false)]
    [InlineData("79228162514264337593543950335", "79228162514264337593543950335", "1", false)]
    public async Task GroupExecution_ReconcilesExactSizesWithoutRequestedLegs(
        string parent, string first, string second, bool success)
    {
        using var server = Server(Execute, $$"""
            {"code":"0","data":[{"rfqId":"41","quoteId":"007","blockTdId":"","cTime":"1697026383085",
            "legs":[{"instId":"BTC-USDT","px":"100","sz":"{{parent}}","side":"buy","tradeId":""}],
            "acctAlloc":[{"acct":"0","sCode":"0","blockTdId":"51","legs":[{"sz":"{{first}}","tradeId":"101"}]},
            {"acct":"sub","sCode":"0","blockTdId":"52","legs":[{"sz":"{{second}}","tradeId":"102"}]}]}]}
            """);

        var result = await Client(server).ExecuteQuoteAsync("41", "007");

        Assert.Equal(success, result.Success);
        var item = Assert.Single(result.Data);
        Assert.Equal(success, item.IsSuccessful);
        Assert.Equal("102", Assert.Single(item.AccountLevelAllocations[1].Legs).TradeId);
        if (!success) Assert.Contains("Reconcile", result.Error!.Message);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task GroupExecution_SingleLegCannotIgnoreAnExplicitDifferentInstrument()
    {
        using var server = Server(Execute, """
            {"code":"0","data":[{"rfqId":"41","quoteId":"007","blockTdId":"","cTime":"1697026383085",
            "legs":[{"instId":"BTC-USDT","px":"100","sz":"2","side":"buy","tradeId":""}],
            "acctAlloc":[{"acct":"sub","sCode":"0","blockTdId":"52",
            "legs":[{"instId":"ETH-USDT","sz":"2","tradeId":"102"}]}]}]}
            """);

        var result = await Client(server).ExecuteQuoteAsync("41", "007");

        Assert.False(result.Success);
        Assert.False(Assert.Single(result.Data).IsSuccessful);
        Assert.Single(server.Requests);
    }

    private static JObject GroupExecution() => JObject.Parse("""
        {"code":"0","data":[{"rfqId":"41","quoteId":"007","blockTdId":"","cTime":"1697026383085",
        "legs":[{"instId":"BTC-USDT","px":"100","sz":"2","side":"buy","fee":"-0.03","feeCcy":"USDT","tradeId":""},
                {"instId":"ETH-USDT","px":"50","sz":"4","side":"sell","fee":"0.01","feeCcy":"USDT","tradeId":""}],
        "acctAlloc":[{"acct":"0","sCode":"0","blockTdId":"51","legs":[
            {"instId":"ETH-USDT","sz":"2","tradeId":"101","fee":"0.02","feeCcy":"USDT"},
            {"instId":"BTC-USDT","sz":"1","tradeId":"102","fee":"-0.01","feeCcy":"USDT"}]},
            {"acct":"sub","sCode":"0","blockTdId":"52","legs":[
            {"instId":"BTC-USDT","sz":"1.00","tradeId":"103","fee":"-0.0200","feeCcy":"USDT"},
            {"instId":"ETH-USDT","sz":"2","tradeId":"104","fee":"-0.01","feeCcy":"USDT"}]}]}]}
        """);

    [Theory]
    [InlineData("1", "2", "-0.02", "-0.01", true)]
    [InlineData("2", "1", "-0.02", "-0.01", false)]
    [InlineData("1", "2", "-0.01", "-0.02", false)]
    [InlineData("1", "2", "-0.02", "0.01", false)]
    [InlineData("1", "2", "-0.02000000000000000000000000000", "-0.01", true)]
    public async Task GroupExecution_MatchesReorderedLegsPerInstrument(
        string btcSize, string ethSize, string btcFee, string ethFee, bool success)
    {
        var reply = GroupExecution();
        var legs = reply.SelectToken("data[0].acctAlloc[1].legs")!;
        legs[0]!["sz"] = btcSize;
        legs[1]!["sz"] = ethSize;
        legs[0]!["fee"] = btcFee;
        legs[1]!["fee"] = ethFee;
        using var server = Server(Execute, reply.ToString());

        var result = await Client(server).ExecuteQuoteAsync("41", "007",
            [new() { InstrumentId = "ETH-USDT", Size = "4" }, new() { InstrumentId = Instrument, Size = "2.00" }]);

        Assert.Equal(success, result.Success);
        var item = Assert.Single(result.Data);
        Assert.Equal(success, item.IsSuccessful);
        Assert.Null(item.BlockTradeId);
        Assert.Equal("52", item.AccountLevelAllocations[1].BlockTradeId);
        Assert.Equal(["103", "104"], item.AccountLevelAllocations[1].Legs.Select(leg => leg.TradeId));
        Assert.Empty(result.Raw!);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("legs[1].instId", "BTC-USDT")]
    [InlineData("acctAlloc[0].legs[0].instId", "BTC-USDT")]
    [InlineData("acctAlloc[0].legs[0].instId", "SOL-USDT")]
    [InlineData("acctAlloc[0].legs[0].instId", null)]
    [InlineData("acctAlloc[1].legs[0].instId", "")]
    [InlineData("acctAlloc[1].acct", "0")]
    [InlineData("acctAlloc[0].legs[0].sz", "0")]
    [InlineData("acctAlloc[0].legs[0].sz", "-2")]
    [InlineData("acctAlloc[1].legs[0].feeCcy", "BTC")]
    [InlineData("legs[0].fee", "-0.03000000000000000000000000001")]
    [InlineData("acctAlloc[0].legs[1].fee", "-0.01000000000000000000000000001")]
    public async Task GroupExecution_RejectsAmbiguousLegsOrInconsistentFees(string path, string? value)
    {
        var reply = GroupExecution();
        var field = reply.SelectToken("data[0]." + path)!;
        if (value == null) field.Parent!.Remove();
        else field.Replace(value);
        using var server = Server(Execute, reply.ToString());

        var result = await Client(server).ExecuteQuoteAsync("41", "007");

        Assert.False(result.Success);
        var item = Assert.Single(result.Data);
        Assert.False(item.IsSuccessful);
        Assert.Equal(2, item.AccountLevelAllocations.Count);
        Assert.Contains("Reconcile", result.Error!.Message);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("0", true)]
    [InlineData("-0.00", true)]
    [InlineData("0.0000000000000000000000000001", false)]
    public async Task GroupExecution_ChecksEvenZeroNetFees(string fee, bool success)
    {
        var reply = GroupExecution();
        reply.SelectToken("data[0].legs[1].fee")!.Replace(fee);
        reply.SelectToken("data[0].acctAlloc[1].legs[1].fee")!.Replace("-0.02");
        using var server = Server(Execute, reply.ToString());
        var result = await Client(server).ExecuteQuoteAsync("41", "007");
        Assert.Equal(success, result.Success);
        Assert.Equal(success, Assert.Single(result.Data).IsSuccessful);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("fee", "0.01", true)]
    [InlineData("feeCcy", "0.01", true)]
    [InlineData("fee", "0.02", false)]
    [InlineData("feeCcy", "0.02", false)]
    public async Task GroupExecution_IncompleteBtcFeeDoesNotSuppressEthCheck(string missing, string ethFee, bool success)
    {
        var reply = GroupExecution();
        reply.SelectToken("data[0].acctAlloc[1].legs[0]." + missing)!.Parent!.Remove();
        reply.SelectToken("data[0].legs[1].fee")!.Replace(ethFee);
        using var server = Server(Execute, reply.ToString());

        var result = await Client(server).ExecuteQuoteAsync("41", "007");

        Assert.Equal(success, result.Success);
        Assert.Equal(success, Assert.Single(result.Data).IsSuccessful);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("51000")]
    [InlineData("0")]
    public async Task GroupExecution_AccountStatusCannotContradictSuccess(string code)
    {
        var reply = GroupExecution();
        reply.SelectToken("data[0].acctAlloc[1]")!["errorCode"] = code;
        using var server = Server(Execute, reply.ToString());
        var result = await Client(server).ExecuteQuoteAsync("41", "007");
        var item = Assert.Single(result.Data);
        Assert.Equal(code, item.AccountLevelAllocations[1].Code);
        Assert.Equal(code == "0", result.Success);
        Assert.Equal(result.Success, item.IsSuccessful);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task Execution_ThirdRequestInThreeSecondsIsLimitedLocally()
    {
        using var server = Server(Execute, Empty);
        var api = new OkxRestApiClient(new OkxRestApiOptions(new OkxApiCredentials("key", "secret", "pass"))
        {
            BaseAddress = server.BaseAddress, AutoTimestamp = false, RateLimitingBehavior = RateLimitingBehavior.Fail
        }).Block;

        await api.ExecuteQuoteAsync("41", "007");
        await api.ExecuteQuoteAsync("42", "008");
        var third = await api.ExecuteQuoteAsync("43", "009");

        Assert.IsType<ClientRateLimitError>(third.Error);
        Assert.Equal(2, server.Requests.Count);
    }
}
