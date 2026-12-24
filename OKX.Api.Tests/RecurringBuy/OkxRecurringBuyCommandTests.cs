using ApiSharp.Models;
using Newtonsoft.Json.Linq;
using OKX.Api.RecurringBuy;
using OKX.Api.Tests.TestInfrastructure;
using OKX.Api.Trade;

namespace OKX.Api.Tests.RecurringBuy;

public class OkxRecurringBuyCommandTests
{
    private const string Root = "/api/v5/tradingBot/recurring/";
    private const string Stop = "stop-order-algo";
    private const string Ack = """{"code":"0","data":[{"algoId":"42","algoClOrdId":"Plan1","sCode":"0","tag":"abc"}]}""";

    private static LocalOkxRestServer Server(string path, string body) => new(new() { ["POST " + Root + path] = body });

    private static OkxRecurringBuyRestClient Client(LocalOkxRestServer server, bool raw = false) =>
        new OkxRestApiClient(new OkxRestApiOptions(new OkxApiCredentials("key", "secret", "pass"))
        {
            BaseAddress = server.BaseAddress, AutoTimestamp = false, RawResponse = raw
        }).RecurringBuy;

    private static Task<RestCallResult<OkxRecurringBuyOrderResponse>> Send(OkxRecurringBuyRestClient api, string path) =>
        path switch
        {
            "order-algo" => api.PlaceOrderAsync("plan", [new() { Currency = "BTC", Ratio = "1" }],
                OkxRecurringBuyPeriod.Monthly, 1, null, 0, "0", 50, "USDT", OkxTradeMode.Cash, "Plan1"),
            "amend-order-algo" => api.AmendOrderAsync(42, "new name"),
            Stop => api.StopOrderAsync(42),
            "amend-recurring-time" => api.AmendRecurringTimeAsync(42, OkxRecurringBuyTimeType.Immediate, OkxRecurringBuyPeriod.Daily, "3"),
            "amend-recurring-amount" => api.AmendRecurringAmountAsync(42, 12.50m),
            "add-investment" => api.AddInvestmentAsync(42, 12.50m),
            "pause" => api.PauseAsync(42),
            "restart" => api.RestartAsync(42),
            "amend-price-range" => api.AmendPriceRangeAsync(42, [new() { Currency = "BTC" }]),
            _ => throw new ArgumentOutOfRangeException(nameof(path))
        };

    [Theory]
    [InlineData("order-algo")]
    [InlineData("amend-order-algo")]
    [InlineData(Stop)]
    [InlineData("amend-recurring-time")]
    [InlineData("amend-recurring-amount")]
    [InlineData("add-investment")]
    [InlineData("pause")]
    [InlineData("restart")]
    [InlineData("amend-price-range")]
    public async Task Commands_RequireOneMatchingOutcomeAndNeverReplay(string path)
    {
        foreach (var body in new[]
        {
            """{"code":"0","data":[]}""",
            """{"code":"0","data":[{"algoId":"42","algoClOrdId":"Plan1"}]}""",
            """{"code":"0","data":[{"algoId":"43","algoClOrdId":"plan1","sCode":"0"}]}""",
            """{"code":"0","data":[{"algoId":"42","algoClOrdId":"Plan1","sCode":"0"},{"algoId":"43","sCode":"0"}]}"""
        })
        {
            using var server = Server(path, body);
            var result = await Send(Client(server), path);
            Assert.Single(server.Requests);
            Assert.False(result.Success);
            Assert.Contains("Reconcile", result.Error!.Message);
            Assert.Empty(result.Raw!);
        }
    }

    [Theory]
    [InlineData("order-algo")]
    [InlineData("amend-order-algo")]
    [InlineData(Stop)]
    [InlineData("amend-recurring-time")]
    [InlineData("amend-recurring-amount")]
    [InlineData("add-investment")]
    [InlineData("pause")]
    [InlineData("restart")]
    [InlineData("amend-price-range")]
    public async Task Commands_SendDocumentedBodyAndKeepMatchingReply(string path)
    {
        using var server = Server(path, Ack);
        var result = await Send(Client(server, raw: true), path);
        Assert.True(result.Success, result.Error?.Message);
        Assert.Equal(42, result.Data.OrderId);
        Assert.Equal("Plan1", result.Data.ClientOrderId);
        Assert.Equal("abc", result.Data.Tag);
        Assert.Equal(Ack, result.Raw);
        var body = JToken.Parse(Assert.Single(server.Requests).Body);
        if (path == Stop) body = Assert.Single(Assert.IsType<JArray>(body));
        if (path == "order-algo")
        {
            Assert.Equal("50", (string?)body["amt"]);
            Assert.Equal("Plan1", (string?)body["algoClOrdId"]);
            Assert.Null(body["source"]);
            Assert.Null(body["recurringTimeType"]);
            Assert.NotNull(body["tag"]);
            return;
        }
        Assert.Equal(JTokenType.String, body["algoId"]!.Type);
        Assert.Equal("42", (string?)body["algoId"]);
        if (path is "add-investment" or "amend-recurring-amount")
        {
            Assert.Equal("12.50", (string?)body["amount"]);
            Assert.Null(body["amt"]);
        }
    }

    [Theory]
    [InlineData("""{"sCode":"0"}""")]
    [InlineData("""{"algoId":"0","sCode":"0"}""")]
    [InlineData("""{"algoId":42,"sCode":"0"}""")]
    [InlineData("""{"algoId":"042","sCode":"0"}""")]
    [InlineData("""{"algoId":"4.2E1","sCode":"0"}""")]
    [InlineData("""{"algoId":"9223372036854775808","sCode":"0"}""")]
    [InlineData("""{"algoId":"42","sCode":false}""")]
    [InlineData("""{"algoId":"42","sCode":"00"}""")]
    public async Task TimeAmend_UnverifiableReplyFailsClosed(string row)
    {
        using var server = Server("amend-recurring-time", $$"""{"code":"0","data":[{{row}}]}""");
        var result = await Send(Client(server), "amend-recurring-time");
        Assert.False(result.Success);
        Assert.Null(result.Data);
        Assert.Contains("Reconcile", result.Error!.Message);
    }

    [Theory]
    [InlineData("0", "")]
    [InlineData("1", "null")]
    [InlineData("1", "\"\"")]
    public async Task RejectionWithoutId_RetainsCodeAndDiagnosticRow(string code, string id)
    {
        var field = id == "" ? "" : $"\"algoId\":{id},";
        var body = $$"""{"code":"{{code}}","data":[{ {{field}}"sCode":"51000","sMsg":"","subCode":"detail","algoClOrdId":"private"}]}""";
        using var server = Server("add-investment", body);
        var result = await Send(Client(server), "add-investment");
        Assert.False(result.Success);
        Assert.Equal(51000, result.Error!.Code);
        Assert.Equal("detail", result.Error.Data);
        Assert.DoesNotContain("private", result.Error.Message);
        Assert.Equal("51000", result.Data.ErrorCode);
        Assert.Equal(0, result.Data.OrderId);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task StopBatch_EnumeratesOnceAndMatchesReversedRepliesById()
    {
        const long first = 9007199254740993;
        var reads = 0;
        IEnumerable<long> Ids()
        {
            Assert.Equal(1, ++reads);
            for (var i = 0; i < 10; i++) yield return first + i;
        }
        var ids = Enumerable.Range(0, 10).Select(i => (first + i).ToString()).ToArray();
        var reply = new JObject
        {
            ["code"] = "0",
            ["data"] = new JArray(ids.Reverse().Select(id => new JObject { ["algoId"] = id, ["sCode"] = "0" }))
        };
        using var server = Server(Stop, reply.ToString());
        var result = await Client(server).StopOrdersAsync(Ids());
        Assert.True(result.Success, result.Error?.Message);
        Assert.Equal(ids.Reverse(), result.Data.Select(r => r.OrderId.ToString()));
        var sent = JArray.Parse(Assert.Single(server.Requests).Body);
        Assert.Equal(ids, sent.Select(row => (string?)row["algoId"]));
        Assert.All(sent, row => Assert.Equal(JTokenType.String, row["algoId"]!.Type));
        Assert.Equal(1, reads);
    }

    [Theory]
    [InlineData("""[{"algoId":"42","sCode":"0"}]""", 1)]
    [InlineData("""[{"algoId":"42","sCode":"0"},{"algoId":"42","sCode":"0"}]""", 2)]
    [InlineData("""[{"algoId":"42","sCode":"0"},{"algoId":"44","sCode":"0"}]""", 2)]
    [InlineData("""[{"algoId":"42","sCode":"0"},{"algoId":"43","sCode":"0"},null]""", 2)]
    [InlineData("""[{"algoId":"42","sCode":"0"},{"algoId":"43"}]""", 1)]
    [InlineData("""[{"algoId":"42","sCode":"0"},{"algoId":43,"sCode":"0"}]""", 1)]
    [InlineData("""[{"algoId":"42","sCode":"0"},{"algoId":"44","sCode":"51000"}]""", 2)]
    public async Task StopBatch_InconsistentRepliesFailAndKeepReadableRows(string rows, int count)
    {
        using var server = Server(Stop, $$"""{"code":"0","data":{{rows}}}""");
        var result = await Client(server).StopOrdersAsync([42, 43]);
        Assert.False(result.Success);
        Assert.Contains("Reconcile", result.Error!.Message);
        Assert.Equal(count, result.Data.Count);
        Assert.Equal(42, result.Data[0].OrderId);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("0", 51000)]
    [InlineData("2", 2)]
    public async Task StopBatch_RejectsPartialSuccessWithoutLosingEitherRow(string code, int expected)
    {
        var reply = $$"""{"code":"{{code}}","data":[{"algoId":"","sCode":"51000"},{"algoId":"42","sCode":"0"}]}""";
        using var server = Server(Stop, reply);
        var result = await Client(server, raw: true).StopOrdersAsync([42, 43]);
        Assert.False(result.Success);
        Assert.Equal(expected, result.Error!.Code);
        Assert.Equal(["51000", "0"], result.Data.Select(row => row.ErrorCode));
        Assert.Equal([0L, 42L], result.Data.Select(row => row.OrderId));
        Assert.Equal(reply, result.Raw);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task ConflictingBatchEnvelope_DoesNotTurnAcceptedRowsIntoAConfirmedRejection()
    {
        const string body = """{"code":"1","data":[{"algoId":"42","sCode":"0"},{"algoId":"43","sCode":"0"}]}""";
        using var server = Server(Stop, body);
        var result = await Client(server).StopOrdersAsync([42, 43]);
        Assert.False(result.Success);
        Assert.Equal(1, result.Error!.Code);
        Assert.Contains("Reconcile", result.Error.Message);
        Assert.Equal(2, result.Data.Count);
    }

    [Fact]
    public async Task StopBatch_GatewayErrorIsNotAnItemRejection()
    {
        using var server = Server(Stop, """{"code":"50011","msg":"","data":[{"algoId":"42","sCode":"0"}]}""");
        var result = await Client(server).StopOrdersAsync([42]);
        Assert.False(result.Success);
        Assert.Equal(50011, result.Error!.Code);
        Assert.Equal("OKX error 50011", result.Error.Message);
        Assert.Null(result.Data);
        Assert.Empty(result.Raw!);
    }

    [Fact]
    public async Task StopBatch_ValidatesLimitsAndCancellationWithoutSending()
    {
        using var server = new LocalOkxRestServer(new());
        var api = Client(server);
        await Assert.ThrowsAsync<ArgumentNullException>(() => api.StopOrdersAsync(null!));
        await Assert.ThrowsAsync<ArgumentException>(() => api.StopOrdersAsync([]));
        await Assert.ThrowsAsync<ArgumentException>(() => api.StopOrdersAsync([1, 1]));
        await Assert.ThrowsAsync<ArgumentException>(() => api.StopOrdersAsync([1, 0]));
        var count = 0;
        IEnumerable<long> Ids()
        {
            for (var i = 1; i <= 12; i++) yield return ++count;
        }
        Assert.False((await api.StopOrdersAsync(Ids(), new CancellationToken(true))).Success);
        Assert.Equal(0, count);
        await Assert.ThrowsAsync<ArgumentException>(() => api.StopOrdersAsync(Ids()));
        Assert.Equal(11, count);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task Place_InvalidScheduleOrAllocationDoesNotSend()
    {
        using var server = new LocalOkxRestServer(new());
        var api = Client(server);
        var order = new OkxRecurringBuyPlaceOrderRequest
        {
            StrategyName = "plan", RecurringList = [new() { Currency = "BTC", Ratio = "1" }],
            Amount = 1, InvestmentCurrency = "USDT", TradeMode = OkxTradeMode.Cash,
            Period = OkxRecurringBuyPeriod.Monthly, RecurringDay = 28, TimeZone = "14", RecurringTime = 0
        };
        foreach (var invalid in new[]
        {
            order with { StrategyName = new string('x', 41) }, order with { StrategyName = " " },
            order with { SourceCodes = [] }, order with { SourceCodes = ["4"] },
            order with { Amount = 0 }, order with { InvestmentCurrency = "BTC" },
            order with { TradeMode = OkxTradeMode.Isolated }, order with { ClientOrderId = "bad-id" },
            order with { TimeZone = "UTC" }, order with { TimeZone = "-13" }, order with { TimeZone = "15" },
            order with { RecurringTime = 24 }, order with { RecurringDay = 29 }, order with { RecurringDay = null },
            order with { Period = OkxRecurringBuyPeriod.Weekly, RecurringDay = 8 },
            order with { Period = OkxRecurringBuyPeriod.Hourly, RecurringDay = null },
            order with { Period = OkxRecurringBuyPeriod.Hourly, RecurringHour = 3 },
            order with { RecurringTimeType = (OkxRecurringBuyTimeType)99 },
            order with { RecurringList = [] }, order with { RecurringList = [new() { Ratio = "1" }] },
            order with { RecurringList = [new() { Currency = "BTC", Ratio = "1,0" }] }
        })
            await Assert.ThrowsAnyAsync<ArgumentException>(() => api.PlaceOrderAsync(invalid));
        Assert.Empty(server.Requests);
    }

    [Theory]
    [InlineData(OkxRecurringBuyPeriod.Weekly, 7, null, "14")]
    [InlineData(OkxRecurringBuyPeriod.Monthly, 28, null, "-12")]
    [InlineData(OkxRecurringBuyPeriod.Hourly, null, 1, "0")]
    [InlineData(OkxRecurringBuyPeriod.Hourly, null, 4, "0")]
    [InlineData(OkxRecurringBuyPeriod.Hourly, null, 8, "0")]
    [InlineData(OkxRecurringBuyPeriod.Hourly, null, 12, "0")]
    public async Task CustomTime_AcceptsScheduleBoundaries(OkxRecurringBuyPeriod period, int? day, int? hour, string zone)
    {
        using var server = Server("amend-recurring-time", Ack);
        var result = await Client(server).AmendRecurringTimeAsync(42, OkxRecurringBuyTimeType.Custom, period,
            zone, recurringHour: hour, recurringDay: day, recurringTime: 0);
        Assert.True(result.Success);
        var body = JObject.Parse(Assert.Single(server.Requests).Body);
        Assert.Equal("0", (string?)body["recurringTime"]);
        Assert.Equal(hour?.ToString(), (string?)body["recurringHour"]);
        Assert.Equal(day?.ToString(), (string?)body["recurringDay"]);
    }

    [Fact]
    public async Task TimeAmend_CustomRequiresDayAndTimeButImmediateCanOmitBoth()
    {
        using var server = Server("amend-recurring-time", Ack);
        var api = Client(server);
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AmendRecurringTimeAsync(42,
            OkxRecurringBuyTimeType.Custom, OkxRecurringBuyPeriod.Weekly, "3", recurringTime: 10));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AmendRecurringTimeAsync(42,
            OkxRecurringBuyTimeType.Custom, OkxRecurringBuyPeriod.Monthly, "3", recurringDay: 1));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AmendRecurringTimeAsync(42,
            OkxRecurringBuyTimeType.Immediate, OkxRecurringBuyPeriod.Hourly, "3"));
        Assert.True((await api.AmendRecurringTimeAsync(42, OkxRecurringBuyTimeType.Immediate,
            OkxRecurringBuyPeriod.Monthly, "3")).Success);
        var body = JObject.Parse(Assert.Single(server.Requests).Body);
        Assert.Equal("2", (string?)body["recurringTimeType"]);
        Assert.Null(body["recurringDay"]);
        Assert.Null(body["recurringTime"]);
    }

    [Fact]
    public async Task InvalidChanges_DoNotSend()
    {
        using var server = new LocalOkxRestServer(new());
        var api = Client(server);
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AmendOrderAsync(42, ""));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AddInvestmentAsync(42, -1));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AmendRecurringAmountAsync(42, 0));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.PauseAsync(0));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.RestartAsync(-1));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.StopOrderAsync(0));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AmendPriceRangeAsync(42, [new() { Currency = "BTC", MinimumPrice = null! }]));
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task EmptyPendingQuery_RemainsValid()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET " + Root + "orders-algo-pending"] = """{"code":"0","data":[]}"""
        });
        var result = await Client(server).GetOpenOrdersAsync();
        Assert.True(result.Success);
        Assert.Empty(result.Data);
    }
}
