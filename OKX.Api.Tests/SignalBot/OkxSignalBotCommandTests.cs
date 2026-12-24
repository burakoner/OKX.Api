using Newtonsoft.Json.Linq;
using OKX.Api.Account;
using OKX.Api.SignalBot;
using OKX.Api.Tests.TestInfrastructure;
using OKX.Api.Trade;

namespace OKX.Api.Tests.SignalBot;

public class OkxSignalBotCommandTests
{
    private const string Root = "/api/v5/tradingBot/signal/";
    private const string Instrument = "BTC-USDT-SWAP";
    private const string Id = """{"code":"0","data":[{"algoId":"42"}]}""";
    private const string Ack = """{"code":"0","data":[{"algoId":"42","sCode":"0"}]}""";
    private const string Empty = """{"code":"0","msg":"","data":[]}""";
    private const string Channel = "create-signal";
    private const string Place = "sub-order";
    private const string Cancel = "cancel-sub-order";
    private const string Stop = "stop-order-algo";
    private const string Create = "order-algo";
    private const string Query = "sub-orders";

    private static LocalOkxRestServer Server(string path, string reply) =>
        new(new() { [(path == Query ? "GET " : "POST ") + Root + path] = reply });

    private static OkxSignalBotRestClient Client(LocalOkxRestServer server, bool raw = false) =>
        new OkxRestApiClient(new OkxRestApiOptions(new OkxApiCredentials("key", "secret", "pass"))
        {
            BaseAddress = server.BaseAddress, AutoTimestamp = false, RawResponse = raw
        }).SignalBot;

    private static JObject Body(LocalOkxRestServer server) => JObject.Parse(Assert.Single(server.Requests).Body);

    private static OkxSignalBotExitParamaters Exit() => new()
    {
        TakeProfitStopLossTriggerPrice = OkxSignalBotTriggerPrice.ProfitAndLossPercent,
        TakeProfitPercentage = "0.01", StopLossPercentage = "0.02"
    };

    private static async Task<bool> Send(OkxSignalBotRestClient bot, string path) => path switch
    {
        Channel => (await bot.CreateSignalAsync("name")).Success,
        Create => (await bot.CreateSignalBotAsync(19, 2, 100, OkxSignalBotOrderType.MarketOrder, instrumentIds: [Instrument])).Success,
        Stop => (await bot.CancelSignalBotsAsync([42])).Success,
        "margin-balance" => (await bot.AdjustMarginBalanceAsync(42, OkxAccountMarginAddReduce.Add, 10)).Success,
        "amendTPSL" => (await bot.AmendTPSLAsync(42, Exit())).Success,
        "set-instruments" => (await bot.SetInstrumentsAsync(42, [Instrument], false)).Success,
        "close-position" => (await bot.ClosePositionAsync(42, Instrument)).Success,
        Place => (await bot.PlaceSubOrderAsync(42, Instrument, OkxTradeOrderSide.Buy, OkxTradeOrderType.MarketOrder, 2, null)).Success,
        Cancel => (await bot.CancelSubOrderAsync(42, Instrument, 73)).Success,
        _ => throw new ArgumentOutOfRangeException(nameof(path))
    };

    [Theory]
    [InlineData(Channel)]
    [InlineData(Create)]
    [InlineData(Stop)]
    [InlineData("margin-balance")]
    [InlineData("amendTPSL")]
    [InlineData("set-instruments")]
    [InlineData("close-position")]
    [InlineData(Cancel)]
    public async Task IdentifierCommands_RejectMissingExtraAndMalformedOutcomes(string path)
    {
        var row = path switch
        {
            Channel => """{"signalChanId":"41","signalChanToken":"sensitive"}""",
            Create or Stop => """{"algoId":"42","sCode":"0"}""",
            Cancel => """{"signalOrdId":"73","sCode":"0"}""",
            _ => """{"algoId":"42"}"""
        };
        foreach (var invalid in new[] { "", "{}", "null", row + "," + row, row.Replace("Id\":\"", "Id\":\"0") })
        {
            using var bad = Server(path, $$"""{"code":"0","data":[{{invalid}}]}""");
            Assert.False(await Send(Client(bad), path));
            Assert.Single(bad.Requests);
        }
        using var server = Server(path, $$"""{"code":"0","data":[{{row}}]}""");
        Assert.True(await Send(Client(server), path));
    }

    [Theory]
    [InlineData("margin-balance")]
    [InlineData("amendTPSL")]
    [InlineData("set-instruments")]
    [InlineData("close-position")]
    public async Task Changes_NeedMatchingIdButNotItemStatus(string path)
    {
        foreach (var invalid in new[]
        {
            Id.Replace("42", "43"), Id.Replace("\"42\"", "42"),
            """{"code":"0","data":[{"algoId":"42","sCode":false}]}""",
            """{"code":"0","data":[{"algoId":"42","sCode":"51000"}]}""",
            """{"code":"1","data":[{"algoId":"42","sCode":"0"}]}"""
        })
        {
            using var bad = Server(path, invalid);
            Assert.False(await Send(Client(bad), path));
        }
        using var valid = Server(path, Id);
        Assert.True(await Send(Client(valid), path));
    }

    [Theory]
    [InlineData(Create, Id)]
    [InlineData(Cancel, """{"code":"0","data":[{"signalOrdId":"73"}]}""")]
    [InlineData(Cancel, """{"code":"0","data":[{"signalOrdId":"74","sCode":"0"}]}""")]
    [InlineData(Cancel, """{"code":"0","data":[{"ordId":"73","sCode":"0"}]}""")]
    [InlineData(Create, """{"code":"0","data":[{"algoId":42,"sCode":false}]}""")]
    [InlineData(Create, """{"code":"0","data":[{"algoId":"1e2","sCode":"0"}]}""")]
    [InlineData(Create, """{"code":"0","data":[{"algoId":"9223372036854775808","sCode":"0"}]}""")]
    public async Task OrderOutcomes_MustIdentifyTheRightTargetAndHaveStatus(string path, string reply)
    {
        using var server = Server(path, reply);
        Assert.False(await Send(Client(server), path));
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("""{"code":"0","data":[{"signalChanId":"15"}]}""")]
    [InlineData("""{"code":"0","data":[{"signalChanId":"15","signalChanToken":" "}]}""")]
    [InlineData("""{"code":"0","data":[{"signalChanId":15,"signalChanToken":"secret-token"}]}""")]
    [InlineData("""{"code":"0","data":[{"signalChanId":"15","signalChanToken":123}]}""")]
    public async Task Channel_RequiresIdAndNonblankStringToken(string reply)
    {
        using var server = Server(Channel, reply);
        var result = await Client(server).CreateChannelAsync("bot");
        Assert.False(result.Success);
        Assert.Null(result.Data);
        Assert.Empty(result.Raw!);
        Assert.DoesNotContain("secret-token", result.Error!.Message);
    }

    [Theory]
    [InlineData("""{"code":"0"}""")]
    [InlineData("""{"code":"0","data":null}""")]
    [InlineData("""{"code":"0","data":[{}]}""")]
    [InlineData("""{"code":"0","data":[null]}""")]
    [InlineData("""{"code":"0","data":[{"sCode":"51000"}]}""")]
    [InlineData("""{"code":"0","data":[{"sCode":false}]}""")]
    [InlineData("""{"code":"0","data":[{"sCode":"0"},{"sCode":"0"}]}""")]
    [InlineData("""{"code":"1","data":[]}""")]
    public async Task PlaceSubOrder_RejectsUnconfirmedResults(string reply)
    {
        using var server = Server(Place, reply);
        Assert.False(await Send(Client(server), Place));
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task PlaceSubOrder_DocumentedEmptyArrayIsValid()
    {
        using var server = Server(Place, Empty);
        Assert.True(await Send(Client(server), Place));
        var body = Body(server);
        Assert.Equal("market", (string?)body["ordType"]);
        Assert.Null(body["px"]);
    }

    [Fact]
    public async Task CancelSubOrder_EmptyReplyFailsWithoutThrowing()
    {
        using var server = Server(Cancel, Empty);
        var result = await Client(server).CancelSubOrderAsync(42, Instrument, 73);
        Assert.False(result.Success);
        Assert.Null(result.Data);
        Assert.Contains("Reconcile", result.Error!.Message);
    }

    [Fact]
    public async Task Channel_RequiresBothFieldsAndDoesNotPrintToken()
    {
        using var server = Server(Channel,
            """{"code":"0","data":[{"signalChanId":"9007199254740993","signalChanToken":"secret-token"}]}""");
        var result = await Client(server).CreateChannelAsync("name", "description");
        Assert.True(result.Success);
        Assert.Equal(9007199254740993, result.Data.SignalChannelId);
        Assert.Equal("secret-token", result.Data.SignalChannelToken);
        Assert.DoesNotContain("secret-token", result.Data.ToString());
        Assert.Empty(result.Raw!);
        var body = Body(server);
        Assert.Equal("description", (string?)body["signalChanDesc"]);
        Assert.Equal("name", (string?)body["signalChanName"]);
    }

    [Fact]
    public async Task Place_SendsExpiryHeaderAndLimitOrderBody()
    {
        using var server = Server(Place, Empty);
        var result = await Client(server, raw: true).PlaceSubOrderWithExpiryAsync(42, Instrument, OkxTradeOrderSide.Sell,
            OkxTradeOrderType.LimitOrder, 2, 2.15m, 1893456000123, reduceOnly: true);
        Assert.True(result.Success, result.Error?.Message);
        Assert.Equal(Empty, result.Raw);
        Assert.Equal("1893456000123", Assert.Single(server.Requests).Headers["expTime"]);
        var body = Body(server);
        Assert.Null(body["expTime"]);
        Assert.Equal("limit", (string?)body["ordType"]);
        Assert.Equal("2.15", (string?)body["px"]);
        Assert.Equal("2", (string?)body["sz"]);
        Assert.Equal("sell", (string?)body["side"]);
        Assert.Equal("42", (string?)body["algoId"]);
        Assert.Equal(Instrument, (string?)body["instId"]);
        Assert.Equal(JTokenType.Boolean, body["reduceOnly"]!.Type);
        Assert.True(body["reduceOnly"]!.Value<bool>());
    }

    [Theory]
    [InlineData("ioc", OkxSignalBotOrderType.ImmediateOrCancel, "canceled", OkxSignalBotSuborderState.Cancelled)]
    [InlineData("market", OkxSignalBotOrderType.MarketOrder, "filled", OkxSignalBotSuborderState.Filled)]
    [InlineData("limit", OkxSignalBotOrderType.LimitOrder, "cancelling", OkxSignalBotSuborderState.Cancelling)]
    public async Task SubOrders_MapsTextIdsAndActualOrderType(string type, OkxSignalBotOrderType expected,
        string state, OkxSignalBotSuborderState expectedState)
    {
        using var server = Server(Query, $$"""
            {"code":"0","data":[{"algoId":"42","ordId":"9007199254740993","clOrdId":"O0042",
            "ordType":"{{type}}","state":"{{state}}","tag":"abc","px":"","instId":"BTC-USDT-SWAP"}]}
            """);
        var result = await Client(server).GetSubOrdersBySignalIdAsync(42, "O0042");
        Assert.True(result.Success, result.Error?.Message);
        var order = Assert.Single(result.Data);
        Assert.Equal("O0042", order.SignalOrderId);
        Assert.Equal(9007199254740993, order.SuborderId);
        Assert.Equal(expected, order.OrderType);
        Assert.Equal(expectedState, order.State);
        Assert.Equal("abc", order.Tag);
        Assert.Null(order.Price);
        var query = Assert.Single(server.Requests).Query;
        Assert.Contains("signalOrdId=O0042", query);
        Assert.Contains("algoOrdType=contract", query);
        Assert.DoesNotContain("clOrdId", query);
    }

    [Fact]
    public async Task EventAndCancellation_RetainPrefixedIds()
    {
        const string reply = """{"code":"0","data":[{"signalOrdId":"O0042","sCode":"0"}]}""";
        using var server = new LocalOkxRestServer(new()
        {
            ["GET " + Root + "event-history"] = """
                {"code":"0","data":[{"algoId":"42","eventCtime":"1697453400959","eventUtime":"",
                "eventStatus":"success","eventType":"signal_processing","alertMsg":"private",
                "eventProcessMsg":"processed","triggeredOrdData":[{"clOrdId":"O0042"}]}]}
                """,
            ["POST " + Root + Cancel] = reply
        });
        var api = Client(server, raw: true);
        var events = await api.GetSignalBotEventsAsync(42, after: 1697453400960, limit: 5);
        Assert.True(events.Success, events.Error?.Message);
        var item = Assert.Single(events.Data);
        Assert.Equal("private", item.AlertMessage);
        Assert.DoesNotContain("private", item.ToString());
        Assert.Equal("processed", item.EventProcessMessage);
        Assert.Equal(OkxSignalBotEventStatus.Success, item.EventStatus);
        Assert.Equal(OkxSignalBotEventType.SignalProcessing, item.EventType);
        Assert.Null(item.UpdateTimestamp);
        var id = Assert.Single(item.TriggeredOrders).ClientOrderId;
        var result = await api.CancelSubOrderBySignalIdAsync(42, Instrument, id);
        Assert.True(result.Success);
        Assert.Equal(reply, result.Raw);
        Assert.Equal("O0042", result.Data);
        Assert.Contains("after=1697453400960", server.Requests[0].Query);
        Assert.Contains("limit=5", server.Requests[0].Query);
        Assert.True(JToken.DeepEquals(JObject.Parse("""
            {"algoId":"42","instId":"BTC-USDT-SWAP","signalOrdId":"O0042"}
            """), JObject.Parse(server.Requests[1].Body)));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("2")]
    public async Task Stop_ConflictingEnvelopeDoesNotConfirmAnyTargets(string code)
    {
        using var server = Server(Stop, $$"""{"code":"{{code}}","data":[{"algoId":"42","sCode":"0"}]}""");
        var result = await Client(server).CancelSignalBotsAsync([42]);
        Assert.False(result.Success);
        Assert.Contains("Reconcile", result.Error!.Message);
        Assert.Equal(code, result.Error.Code.ToString());
        Assert.Empty(result.Data);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1")]
    public async Task Cancel_RejectsWithItemErrorAndSubcodeWhenIdIsMissing(string code)
    {
        using var server = Server(Cancel, $$"""
            {"code":"{{code}}","data":[{"signalOrdId":"","sCode":"51000","sMsg":"","subCode":"detail"}]}
            """);
        var result = await Client(server).CancelSubOrderAsync(42, Instrument, 73);
        Assert.False(result.Success);
        Assert.Equal(51000, result.Error!.Code);
        Assert.Equal("detail", result.Error.Data);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task Cancel_IgnoresNeitherCaseNorConflictingTargetOnRejection()
    {
        using var server = Server(Cancel, """{"code":"1","data":[{"signalOrdId":"o0042","sCode":"51000"}]}""");
        var result = await Client(server).CancelSubOrderBySignalIdAsync(42, Instrument, "O0042");
        Assert.False(result.Success);
        Assert.Null(result.Data);
        Assert.Contains("Reconcile", result.Error!.Message);
    }

    [Fact]
    public async Task Query_CancelledFilterTakesPrecedenceAndEmptyListIsValid()
    {
        using var server = Server(Query, Empty);
        var result = await Client(server).GetSubOrdersAsync(42, OkxSignalBotSuborderState.Cancelled, signalOrderId: 73);
        Assert.True(result.Success);
        Assert.Empty(result.Data);
        var query = Assert.Single(server.Requests).Query;
        Assert.Contains("state=cancelled", query);
        Assert.DoesNotContain("signalOrdId", query);
    }

    [Fact]
    public async Task Create_CapturesSettingsBeforeUserIteratorAndUsesWireTypes()
    {
        using var server = Server(Create, Ack);
        var exit = Exit();
        var entry = new OkxSignalBotEntryParamaters
        {
            EntryType = OkxSignalBotEntryType.FixedMargin, AllowMultipleEntry = true, Amount = "20"
        };
        IEnumerable<string> Instruments()
        {
            entry.Amount = "250";
            exit.StopLossPercentage = "0.9";
            yield return Instrument;
        }
        var result = await Client(server).CreateSignalBotAsync(19, 2, 100, OkxSignalBotOrderType.LimitOrder,
            instrumentIds: Instruments(), ratio: 0.01m, entryParamaters: entry, exitParamaters: exit);
        Assert.True(result.Success, result.Error?.Message);
        Assert.Equal(42, result.Data.AlgoId);
        var body = Body(server);
        Assert.Equal("19", (string?)body["signalChanId"]);
        Assert.Equal("2", (string?)body["lever"]);
        Assert.Equal("100", (string?)body["investAmt"]);
        Assert.Equal("1", (string?)body["subOrdType"]);
        Assert.Equal("0.01", (string?)body["ratio"]);
        Assert.Equal(JTokenType.Boolean, body["includeAll"]!.Type);
        Assert.False(body["includeAll"]!.Value<bool>());
        Assert.True(JToken.DeepEquals(JObject.Parse("""
            {"entryType":"2","amt":"20","allowMultipleEntry":true}
            """), body["entrySettingParam"]));
        Assert.True(JToken.DeepEquals(JObject.Parse("""
            {"tpSlType":"pnl","tpPct":"0.01","slPct":"0.02"}
            """), body["exitSettingParam"]));
    }

    [Fact]
    public async Task Create_UsesStringRatioAndOmitsEmptyOptionalFields()
    {
        using var server = Server(Create, Ack);
        var result = await Client(server).CreateSignalBotAsync(19, 2, 100, OkxSignalBotOrderType.TradingView,
            includeAll: true, entryParamaters: new()
            {
                EntryType = OkxSignalBotEntryType.PercentageOfFreeMargin, Ratio = "0.2"
            });
        Assert.True(result.Success);
        var body = Body(server);
        Assert.Equal("9", (string?)body["subOrdType"]);
        Assert.True(body["includeAll"]!.Value<bool>());
        Assert.Null(body["instIds"]);
        Assert.Null(body["ratio"]);
        Assert.True(JToken.DeepEquals(JObject.Parse("""
            {"entryType":"4","ratio":"0.2","allowMultipleEntry":false}
            """), body["entrySettingParam"]));
        Assert.Null(body["exitSettingParam"]);
    }

    [Fact]
    public async Task Amend_OmitsUnspecifiedProtection()
    {
        using var server = Server("amendTPSL", Id);
        var result = await Client(server).AmendTPSLAsync(42, new()
        {
            TakeProfitStopLossTriggerPrice = OkxSignalBotTriggerPrice.Price, StopLossPercentage = "0.03"
        });
        Assert.True(result.Success);
        Assert.Equal(42, Assert.Single(result.Data));
        Assert.True(JToken.DeepEquals(JObject.Parse("""
            {"algoId":"42","exitSettingParam":{"tpSlType":"price","slPct":"0.03"}}
            """), Body(server)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Margin_RetainsExplicitReinvestmentChoice(bool? reinvest)
    {
        using var server = Server("margin-balance", Id);
        var result = await Client(server).AdjustMarginBalanceAsync(42, OkxAccountMarginAddReduce.Add, 1.25m, reinvest);
        Assert.True(result.Success);
        Assert.Equal(42, Assert.Single(result.Data));
        var body = Body(server);
        Assert.Equal("1.25", (string?)body["amt"]);
        Assert.Equal("add", (string?)body["type"]);
        if (reinvest.HasValue)
        {
            Assert.Equal(JTokenType.Boolean, body["allowReinvest"]!.Type);
            Assert.Equal(reinvest, (bool?)body["allowReinvest"]);
        }
        else Assert.Null(body["allowReinvest"]);
    }

    [Fact]
    public async Task InvalidCommands_AreNotSent()
    {
        using var server = Server(Place, Empty);
        var api = Client(server);
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateSignalAsync(" "));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateSignalBotAsync(0, 2, 100, OkxSignalBotOrderType.LimitOrder));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateSignalBotAsync(1, 0, 100, OkxSignalBotOrderType.LimitOrder));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateSignalBotAsync(1, 2, -1, OkxSignalBotOrderType.LimitOrder));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateSignalBotAsync(1, 2, 10, OkxSignalBotOrderType.ImmediateOrCancel));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateSignalBotAsync(1, 2, 10, OkxSignalBotOrderType.MarketOrder, ratio: 0.1m));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CreateSignalBotAsync(1, 2, 10, OkxSignalBotOrderType.MarketOrder,
            entryParamaters: new() { EntryType = OkxSignalBotEntryType.Contracts, Ratio = "1" }));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AdjustMarginBalanceAsync(42, OkxAccountMarginAddReduce.Add, 0));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AdjustMarginBalanceAsync(42, 0, 10));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.AmendTPSLAsync(42, new()));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.SetInstrumentsAsync(42, [], false));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.ClosePositionAsync(42));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.ClosePositionAsync(0, Instrument));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CancelSubOrderAsync(42, Instrument, 0));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.CancelSubOrderBySignalIdAsync(42, Instrument, " "));
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task SubOrder_InvalidInputsAreNotSent()
    {
        using var server = Server(Place, Empty);
        var bot = Client(server);
        const OkxTradeOrderSide buy = OkxTradeOrderSide.Buy;
        const OkxTradeOrderType limit = OkxTradeOrderType.LimitOrder;
        await Assert.ThrowsAnyAsync<ArgumentException>(() => bot.PlaceSubOrderAsync(42, Instrument, buy, limit, 1, null));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => bot.PlaceSubOrderAsync(42, Instrument, buy, limit, 1, 0));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => bot.PlaceSubOrderAsync(42, Instrument, buy, OkxTradeOrderType.MarketOrder, 1, 10));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => bot.PlaceSubOrderAsync(42, Instrument, buy, limit, 0, 1));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => bot.PlaceSubOrderAsync(42, Instrument, 0, limit, 1, 10));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => bot.PlaceSubOrderAsync(42, "", buy, limit, 1, 10));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => bot.PlaceSubOrderWithExpiryAsync(42, Instrument, buy, limit, 1, 10, 0));
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task Cancel_NumericApiReturnsExactMatchingSignalId()
    {
        const long id = 9007199254740993;
        using var server = Server(Cancel, """{"code":"0","data":[{"signalOrdId":"9007199254740993","sCode":"0"}]}""");
        var result = await Client(server).CancelSubOrderAsync(42, Instrument, id);
        Assert.True(result.Success);
        Assert.Equal(id, result.Data);
        Assert.Equal("9007199254740993", (string?)Body(server)["signalOrdId"]);
    }

    [Fact]
    public async Task Create_RejectedBotWithEmptyIdPreservesCode()
    {
        using var server = Server(Create, """{"code":"1","data":[{"sCode":"51000","algoId":"","sMsg":"bad"}]}""");
        var result = await Client(server).CreateSignalBotAsync(19, 2, 100, OkxSignalBotOrderType.MarketOrder, includeAll: true);
        Assert.False(result.Success);
        Assert.Equal(51000, result.Error!.Code);
        Assert.Equal("51000", result.Data.ErrorCode);
        Assert.Null(result.Data.AlgoId);
    }

    [Fact]
    public async Task Query_ValidatesSelectorsAndRangeWithoutSending()
    {
        using var server = Server(Query, Empty);
        var bot = Client(server);
        await Assert.ThrowsAnyAsync<ArgumentException>(() => bot.GetSubOrdersAsync(42));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => bot.GetSubOrdersAsync(42, OkxSignalBotSuborderState.Cancelling));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => bot.GetSubOrdersAsync(42, OkxSignalBotSuborderState.Live, limit: 101));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => bot.GetSubOrdersBySignalIdAsync(42, " "));
        Assert.Empty(server.Requests);
    }

    [Theory]
    [InlineData(Place, """{"sCode":"0","algoId":"43"}""")]
    [InlineData(Place, """{"sCode":"0","instId":"ETH-USDT-SWAP"}""")]
    [InlineData(Cancel, """{"sCode":"0","signalOrdId":"73","algoId":"41"}""")]
    [InlineData(Cancel, """{"sCode":"0","signalOrdId":"73","instId":"ETH-USDT-SWAP"}""")]
    [InlineData("close-position", """{"algoId":"42","instId":"ETH-USDT-SWAP"}""")]
    public async Task ConflictingAdditionalEcho_IsNotConfirmation(string path, string row)
    {
        using var server = Server(path, $$"""{"code":"0","data":[{{row}}]}""");
        Assert.False(await Send(Client(server), path));
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task Place_AcceptsSingleMatchingSuccessAndOmitsExpiryByDefault()
    {
        using var server = Server(Place, Ack);
        Assert.True(await Send(Client(server), Place));
        Assert.False(Assert.Single(server.Requests).Headers.ContainsKey("expTime"));
    }
}
