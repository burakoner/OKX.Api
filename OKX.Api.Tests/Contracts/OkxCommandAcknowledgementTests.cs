using ApiSharp.Models;
using Newtonsoft.Json.Linq;
using OKX.Api.Algo;
using OKX.Api.Base;
using OKX.Api.Common;
using OKX.Api.Dca;
using OKX.Api.Spread;
using OKX.Api.Tests.TestInfrastructure;
using OKX.Api.Trade;

namespace OKX.Api.Tests.Contracts;

public class OkxCommandAcknowledgementTests
{
    private static OkxRestApiClient Client(LocalOkxRestServer server) =>
        new(new OkxRestApiOptions(new OkxApiCredentials("key", "secret", "pass"))
        {
            BaseAddress = server.BaseAddress, AutoTimestamp = false
        });

    private sealed class Socket(string body, Action? afterSend = null) : OkxWebSocketApiClient
    {
        public JObject? Argument { get; private set; }

        internal override Task<CallResult<T>> RootQueryAsync<T>(OkxSocketEndpoint endpoint, object request, bool authenticated)
        {
            Assert.Null(Argument);
            var command = JObject.FromObject(request, Newtonsoft.Json.JsonSerializer.Create(SerializerOptions.WithConverters));
            Argument = Assert.IsType<JObject>(command["args"]![0]);
            afterSend?.Invoke();
            var reply = JObject.Parse(body);
            reply["id"] = command["id"];
            reply["op"] = command["op"];
            Assert.True(HandleQueryResponse<T>(null!, request, reply, out var result));
            return Task.FromResult(result!);
        }
    }

    [Theory]
    [InlineData("""{"code":"0"}""")]
    [InlineData("""{"code":"0","data":[]}""")]
    [InlineData("""{"code":"0","data":[null]}""")]
    [InlineData("""{"code":"0","data":[{"sCode":"0","ordId":"42"},{"sCode":"0","ordId":"42"}]}""")]
    [InlineData("""{"code":"0","data":[{"ordId":"42"}]}""")]
    [InlineData("""{"code":"0","data":[{"sCode":"00","ordId":"42"}]}""")]
    [InlineData("""{"code":"0","data":[{"sCode":false,"ordId":"42"}]}""")]
    [InlineData("""{"code":"0","data":[{"sCode":"0","ordId":""}]}""")]
    [InlineData("""{"code":"0","data":[{"sCode":"0","ordId":42.1}]}""")]
    [InlineData("""{"code":"0","data":[{"sCode":"0","ordId":"4.2E1"}]}""")]
    [InlineData("""{"code":"0","data":[{"sCode":"0","ordId":42}]}""")]
    [InlineData("""{"code":"0","data":[{"sCode":"0","ordId":"0"}]}""")]
    [InlineData("""{"code":"0","data":[{"sCode":"0","ordId":"9223372036854775808"}]}""")]
    [InlineData("""{"code":"0","data":[{"sCode":"0","ordId":"42","clOrdId":{"value":"private"}}]}""")]
    public async Task SpreadCancel_RequiresOneConfirmedOrderOnBothTransports(string body)
    {
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/sprd/cancel-order"] = body });
        using var socket = new Socket(body);
        var rest = await Client(server).Spread.CancelOrderAsync(42);
        var ws = await socket.Spread.CancelOrderAsync(new() { OrderId = 42 });

        Assert.Single(server.Requests);
        foreach (var result in new CallResult<OkxSpreadOrderCancel>[] { rest, ws })
        {
            Assert.False(result.Success);
            Assert.Contains("Reconcile", result.Error!.Message);
            Assert.DoesNotContain("private", result.Error.Message);
            Assert.Null(result.Data);
        }
    }

    [Theory]
    [InlineData("""{"code":"0","data":[{"sCode":"0","ordId":"43"}]}""", 43)]
    [InlineData("""{"code":"1","data":[{"sCode":"51400","ordId":"43"}]}""", 43)]
    [InlineData("""{"code":false,"data":[{"sCode":"0","ordId":"42"}]}""", 42)]
    [InlineData("""{"code":"1","data":[{"sCode":"0","ordId":"42"}]}""", 42)]
    [InlineData("""{"code":"2","data":[{"sCode":"0","ordId":"42"}]}""", 42)]
    public async Task SpreadCancel_ConflictingReplyKeepsEvidenceWithoutConfirming(string body, long reportedId)
    {
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/sprd/cancel-order"] = body });
        using var socket = new Socket(body);
        var rest = await Client(server).Spread.CancelOrderAsync(42);
        var ws = await socket.Spread.CancelOrderAsync(new() { OrderId = 42 });
        foreach (var result in new CallResult<OkxSpreadOrderCancel>[] { rest, ws })
        {
            Assert.False(result.Success);
            Assert.Equal(reportedId, result.Data!.OrderId);
            Assert.NotEqual(51400, result.Error!.Code);
            Assert.Contains("Reconcile", result.Error.Message);
        }
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1")]
    public async Task SpreadCancel_RejectionWithoutIdKeepsItemAndSubCode(string code)
    {
        var body = $$"""{"code":"{{code}}","data":[{"ordId":"","sCode":"51400","sMsg":"","subCode":"reason"}]}""";
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/sprd/cancel-order"] = body });
        using var socket = new Socket(body);
        var rest = await Client(server).Spread.CancelOrderAsync(42);
        var ws = await socket.Spread.CancelOrderAsync(new() { OrderId = 42 });
        foreach (var result in new CallResult<OkxSpreadOrderCancel>[] { rest, ws })
        {
            Assert.False(result.Success);
            Assert.Equal(51400, result.Error!.Code);
            Assert.Equal("reason", result.Error.Data);
            Assert.Equal("51400", result.Data.ErrorCode);
        }
    }

    [Fact]
    public async Task SpreadPlace_ChecksClientIdAndWritesStrings()
    {
        const string body = """{"code":"0","data":[{"ordId":"42","clOrdId":"ABC","sCode":"0"}]}""";
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/sprd/order"] = body });
        using var socket = new Socket(body);
        var rest = await Client(server).Spread.PlaceOrderAsync("BTC-USDT_BTC-USDT-SWAP",
            OkxTradeOrderSide.Buy, OkxSpreadOrderType.LimitOrder, 2, 2.15m, "abc");
        var ws = await socket.Spread.PlaceOrderAsync(new()
        {
            SpreadId = "BTC-USDT_BTC-USDT-SWAP", ClientOrderId = "abc", OrderSide = OkxTradeOrderSide.Buy,
            OrderType = OkxSpreadOrderType.LimitOrder, Quantity = 2, Price = 2.15m
        });
        Assert.False(rest.Success);
        Assert.False(ws.Success);
        Assert.Equal("2", socket.Argument!["sz"]!.Value<string>());
        Assert.Equal(JTokenType.String, socket.Argument["sz"]!.Type);
        Assert.Equal(JTokenType.String, socket.Argument["px"]!.Type);
    }

    [Theory]
    [InlineData("42", "A", true)]
    [InlineData("42", "B", false)]
    [InlineData("43", "A", false)]
    public async Task SpreadAmend_UsesSubmittedOrderAndRequestIds(string id, string reqId, bool accepted)
    {
        var body = $$"""{"code":"0","data":[{"ordId":"{{id}}","clOrdId":"other","reqId":"{{reqId}}","sCode":"0"}]}""";
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/sprd/amend-order"] = body });
        var order = new OkxSpreadOrderAmendRequest { OrderId = 42, ClientOrderId = "abc", RequestId = "A", NewQuantity = "2" };
        using var socket = new Socket(body, () => order.OrderId = 43);
        var rest = await Client(server).Spread.AmendOrderAsync(42, "abc", "A", 2);
        var ws = await socket.Spread.AmendOrderAsync(order);

        Assert.Equal(accepted, rest.Success);
        Assert.Equal(accepted, ws.Success);
        Assert.Equal(JTokenType.String, socket.Argument!["ordId"]!.Type);
    }

    [Fact]
    public async Task SpreadCancel_SnapshotsClientOnlyTarget()
    {
        var order = new OkxSpreadOrderCancelRequest { ClientOrderId = "before" };
        using var socket = new Socket("""{"code":"0","data":[{"ordId":"42","clOrdId":"after","sCode":"0"}]}""",
            () => order.ClientOrderId = "after");
        Assert.False((await socket.Spread.CancelOrderAsync(order)).Success);
    }

    [Fact]
    public async Task SpreadCancel_ProtocolErrorKeepsEnvelopeCode()
    {
        using var socket = new Socket("""{"code":"60013","msg":"Invalid args","data":[]}""");
        var result = await socket.Spread.CancelOrderAsync(new() { OrderId = 42 });
        Assert.False(result.Success);
        Assert.Equal(60013, result.Error!.Code);
        Assert.Null(result.Data);
    }

    [Theory]
    [InlineData("""{"algoId":"123456789012345678901","algoClOrdId":"abc","sCode":"0"}""", true)]
    [InlineData("""{"algoId":"42","clOrdId":"abc","sCode":"0"}""", false)]
    [InlineData("""{"algoId":"42","algoClOrdId":"ABC","sCode":"0"}""", false)]
    [InlineData("""{"algoId":"42","algoClOrdId":"abc"}""", false)]
    [InlineData("""{"algoId":" ","algoClOrdId":"abc","sCode":"0"}""", false)]
    [InlineData("""{"algoId":true,"algoClOrdId":"abc","sCode":"0"}""", false)]
    public async Task AlgoPlace_RequiresAlgoIdAndClientEcho(string row, bool accepted)
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/trade/order-algo"] = $$"""{"code":"0","data":[{{row}}]}"""
        });
        var result = await Client(server).Algo.PlaceOrderAsync("BTC-USDT-SWAP", OkxTradeMode.Cross,
            OkxTradeOrderSide.Buy, OkxAlgoOrderType.Trigger, size: 1, clientOrderId: "abc", triggerPrice: 100, orderPrice: 99);
        Assert.Equal(accepted, result.Success);
        if (accepted) Assert.Equal("123456789012345678901", result.Data.AlgoOrderId);
    }

    [Theory]
    [InlineData(42L, "other", "A", true)]
    [InlineData(43L, "abc", "A", false)]
    [InlineData(null, "abc", "A", true)]
    [InlineData(null, "other", "A", false)]
    [InlineData(null, "abc", "", false)]
    public async Task AlgoAmend_PrefersAlgoIdAndChecksRequestId(long? id, string echo, string reqId, bool accepted)
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/trade/amend-algos"] = $$"""{"code":"0","data":[{"algoId":"42","algoClOrdId":"{{echo}}","reqId":"{{reqId}}","sCode":"0"}]}"""
        });
        var result = await Client(server).Algo.AmendOrderAsync("BTC-USDT-SWAP", id, "abc", clientRequestId: "A", newSize: 1);
        Assert.Equal(accepted, result.Success);
    }

    [Theory]
    [InlineData("create")]
    [InlineData("amend-order-algo")]
    [InlineData("stop")]
    [InlineData("orders/manual-buy")]
    [InlineData("settings/reinvestment")]
    [InlineData("settings/take-profit")]
    [InlineData("margin/add")]
    [InlineData("margin/reduce")]
    public async Task Dca_DoesNotConfirmAnotherBot(string path)
    {
        using var server = new LocalOkxRestServer(new()
        {
            [$"POST /api/v5/tradingBot/dca/{path}"] = """{"code":"0","data":[{"algoId":"43","algoClOrdId":"other","sCode":"0"}]}"""
        });
        var dca = Client(server).DCA;
        const OkxDcaAlgoOrderType spot = OkxDcaAlgoOrderType.SpotDca;
        var triggers = new[] { new OkxDcaTriggerParametersRequest { TriggerAction = OkxDcaTriggerAction.Start, TriggerStrategy = OkxDcaTriggerStrategy.Instant } };
        var result = await (path switch
        {
            "create" => dca.PlaceOrderAsync("BTC-USDT", spot, 100, 1, 0.1m, triggers, algoClientOrderId: "abc"),
            "amend-order-algo" => dca.AmendOrderAsync(42, 0.1m, 1, 1, 0.1m, 0.2m, 100, 50, 1, false, triggers),
            "stop" => dca.StopOrderAsync(42, spot, OkxDcaStopType.Keep),
            "orders/manual-buy" => dca.ManualBuyAsync(42, spot, 42000, 100),
            "settings/reinvestment" => dca.AmendReinvestmentAsync(42, spot, true),
            "settings/take-profit" => dca.AmendTakeProfitAsync(42, OkxDcaAlgoOrderType.ContractDca, 42000),
            "margin/add" => dca.AddMarginAsync(42, 10),
            "margin/reduce" => dca.ReduceMarginAsync(42, 10),
            _ => throw new ArgumentOutOfRangeException(nameof(path))
        });
        Assert.Single(server.Requests);
        Assert.False(result.Success);
        Assert.Equal(43, result.Data.AlgoOrderId);
        Assert.Contains("Reconcile", result.Error!.Message);
    }

    [Theory]
    [InlineData("""{"code":"0","data":[]}""")]
    [InlineData("""{"code":"0","data":[{"algoId":"42"}]}""")]
    [InlineData("""{"code":"0","data":[{"sCode":"0","algoId":"4.2E1"}]}""")]
    [InlineData("""{"code":"0","data":[{"sCode":"0","algoId":"42"},{"sCode":"0","algoId":"42"}]}""")]
    public async Task DcaMargin_IncompleteResultIsNotSuccess(string body)
    {
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/tradingBot/dca/margin/add"] = body });
        var result = await Client(server).DCA.AddMarginAsync(42, 10);
        Assert.False(result.Success);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task SpreadQuery_EmptyResultRemainsValid()
    {
        using var server = new LocalOkxRestServer(new() { ["GET /api/v5/sprd/order"] = """{"code":"0","data":[]}""" });
        var result = await Client(server).Spread.GetOrderAsync(42);
        Assert.True(result.Success);
        Assert.Null(result.Data);
    }
}
