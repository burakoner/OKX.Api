using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using OKX.Api.Tests.TestInfrastructure;
using OKX.Api.Trade;

namespace OKX.Api.Tests.Trade;

public class OkxTradeAttachedAlgoRestTests
{
    private const string Instrument = "BTC-USDT-SWAP";

    // Each pass sees only the elements that were not consumed on earlier passes.
    private static IEnumerable<T> Drain<T>(params T[] items)
    {
        var queue = new Queue<T>(items);
        return Consume();

        IEnumerable<T> Consume()
        {
            while (queue.TryDequeue(out var item))
                yield return item;
        }
    }

    private static OkxTradeRestClient Trade(LocalOkxRestServer server) =>
        new OkxRestApiClient(new OkxRestApiOptions(new OkxApiCredentials("key", "secret", "pass"))
        {
            BaseAddress = server.BaseAddress,
            AutoTimestamp = false,
        }).Trade;

    private static JToken SignedBody(LocalOkxRestServer server, string endpoint)
    {
        var request = Assert.Single(server.Requests);
        Assert.Equal("POST", request.Method);
        Assert.Equal("/api/v5/trade/" + endpoint, request.Path);
        var payload = request.Headers["OK-ACCESS-TIMESTAMP"] + request.Method + request.Path + request.Query + request.Body;
        var signature = HMACSHA256.HashData("secret"u8, Encoding.UTF8.GetBytes(payload));
        Assert.Equal(Convert.ToBase64String(signature), request.Headers["OK-ACCESS-SIGN"]);
        return JToken.Parse(request.Body);
    }

    private static OkxTradeOrderPlaceRequest Order(IEnumerable<OkxTradeOrderPlaceRequestAttachedAlgo>? attached) => new()
    {
        InstrumentId = Instrument, TradeMode = OkxTradeMode.Cross, OrderSide = OkxTradeOrderSide.Buy,
        OrderType = OkxTradeOrderType.LimitOrder, Size = 1m, Price = 42000m, AttachedAlgoOrders = attached
    };

    [Theory]
    [InlineData("order", false)]
    [InlineData("order", true)]
    [InlineData("order-precheck", false)]
    [InlineData("order-precheck", true)]
    public async Task PlaceAndPrecheck_KeepOneShotProtection(string endpoint, bool useModel)
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/trade/order"] = """{"code":"0","data":[{"ordId":"1","sCode":"0"}]}""",
            ["POST /api/v5/trade/order-precheck"] = """{"code":"0","data":[{"imr":"10"}]}"""
        });
        var trade = Trade(server);
        var attached = Drain(new OkxTradeOrderPlaceRequestAttachedAlgo
        {
            StopLossTriggerPrice = 41000m, StopLossOrderPrice = "-1",
            TakeProfitTriggerPrice = 44000m, TakeProfitOrderPrice = -1m
        });
        var order = Order(attached);
        if (endpoint == "order")
        {
            var result = useModel
                ? await trade.PlaceOrderAsync(order)
                : await trade.PlaceOrderAsync(Instrument, order.TradeMode, order.OrderSide, order.PositionSide,
                    order.OrderType, 1m, 42000m, attachedAlgoOrders: attached);
            Assert.True(result.Success);
        }
        else
        {
            var result = useModel
                ? await trade.OrderPrecheckAsync(new OkxTradeOrderPrecheckRequest
                {
                    InstrumentId = Instrument, TradeMode = order.TradeMode, OrderSide = order.OrderSide,
                    OrderType = order.OrderType, Size = 1m, Price = 42000m, AttachedAlgoOrders = attached
                })
                : await trade.OrderPrecheckAsync(Instrument, order.TradeMode, order.OrderSide,
                    order.OrderType, 1m, 42000m, attachedAlgoOrders: attached);
            Assert.True(result.Success);
        }

        var protection = Assert.Single(SignedBody(server, endpoint)["attachAlgoOrds"]!);
        Assert.Equal("41000", (string?)protection["slTriggerPx"]);
        Assert.Equal("-1", (string?)protection["slOrdPx"]);
        Assert.Equal("44000", (string?)protection["tpTriggerPx"]);
        Assert.Equal("-1", (string?)protection["tpOrdPx"]);
        Assert.Same(attached, order.AttachedAlgoOrders);
    }

    [Fact]
    public async Task SplitProtection_PreservesAllLegsInOrder()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/trade/order"] = """{"code":"0","data":[{"ordId":"1","sCode":"0"}]}"""
        });
        var legs = Drain(
            new OkxTradeOrderPlaceRequestAttachedAlgo { TakeProfitTriggerPrice = 43000m, TakeProfitOrderPrice = -1m, Size = 1m },
            new OkxTradeOrderPlaceRequestAttachedAlgo { TakeProfitTriggerPrice = 44000m, TakeProfitOrderPrice = -1m, Size = 2m },
            new OkxTradeOrderPlaceRequestAttachedAlgo { StopLossTriggerPrice = 41000m, StopLossOrderPrice = "-1" });
        Assert.True((await Trade(server).PlaceOrderAsync(Order(legs) with { Size = 3m })).Success);
        var sent = Assert.IsType<JArray>(SignedBody(server, "order")["attachAlgoOrds"]);
        Assert.Equal(3, sent.Count);
        Assert.Equal("43000", (string?)sent[0]!["tpTriggerPx"]);
        Assert.Equal("1", (string?)sent[0]!["sz"]);
        Assert.Equal("44000", (string?)sent[1]!["tpTriggerPx"]);
        Assert.Equal("2", (string?)sent[1]!["sz"]);
        Assert.Equal("41000", (string?)sent[2]!["slTriggerPx"]);
    }

    [Fact]
    public async Task PreCancelledPlace_DoesNotConsumeProtection()
    {
        using var server = new LocalOkxRestServer(new());
        var protection = Drain(new OkxTradeOrderPlaceRequestAttachedAlgo { StopLossTriggerPrice = 41000m, StopLossOrderPrice = "-1" });
        var result = await Trade(server).PlaceOrderAsync(Order(protection), new CancellationToken(true));
        Assert.False(result.Success);
        Assert.Empty(server.Requests);
        Assert.Single(protection);
    }

    [Fact]
    public async Task UnreadableProtection_StopsTheEntireBatch()
    {
        static IEnumerable<OkxTradeOrderPlaceRequestAttachedAlgo> Broken()
        {
            yield return new() { TakeProfitTriggerPrice = 44000m, TakeProfitOrderPrice = -1m };
            throw new InvalidOperationException("Missing stop");
        }

        using var server = new LocalOkxRestServer(new());
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() =>
            Trade(server).PlaceOrdersAsync([Order(null), Order(Broken())]));
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task PlaceBatch_KeepsOneShotProtectionWithItsParent()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/trade/batch-orders"] = """{"code":"0","data":[{"ordId":"1","sCode":"0"},{"ordId":"2","sCode":"0"}]}"""
        });
        var first = Drain(new OkxTradeOrderPlaceRequestAttachedAlgo { StopLossTriggerPrice = 41000m, StopLossOrderPrice = "-1" });
        var second = Drain(new OkxTradeOrderPlaceRequestAttachedAlgo { CallbackRatio = 0.05m, ActivePrice = 43000m });

        var result = await Trade(server).PlaceOrdersAsync([Order(first), Order(second)]);
        Assert.True(result.Success);
        var batch = SignedBody(server, "batch-orders");
        Assert.Equal("41000", (string?)Assert.Single(batch[0]!["attachAlgoOrds"]!)["slTriggerPx"]);
        Assert.Equal("0.05", (string?)Assert.Single(batch[1]!["attachAlgoOrds"]!)["callbackRatio"]);
    }

    [Fact]
    public async Task PlaceBatch_ReadsSharedProtectionOnceForBothParents()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/trade/batch-orders"] = """{"code":"0","data":[{"ordId":"1","sCode":"0"},{"ordId":"2","sCode":"0"}]}"""
        });
        var shared = Drain(new OkxTradeOrderPlaceRequestAttachedAlgo { StopLossTriggerPrice = 41000m, StopLossOrderPrice = "-1" });
        var first = Order(shared);
        var second = first with { Price = 42100m };
        Assert.True((await Trade(server).PlaceOrdersAsync([first, second])).Success);
        var batch = Assert.IsType<JArray>(SignedBody(server, "batch-orders"));
        Assert.Equal(2, batch.Count);
        Assert.All(batch, order => Assert.Equal("41000", (string?)Assert.Single(order["attachAlgoOrds"]!)["slTriggerPx"]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Amend_KeepsOneShotProtectionAndTarget(bool batch)
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/trade/amend-order"] = """{"code":"0","data":[{"ordId":"1","sCode":"0"}]}""",
            ["POST /api/v5/trade/amend-batch-orders"] = """{"code":"0","data":[{"ordId":"1","sCode":"0"},{"ordId":"2","sCode":"0"}]}"""
        });
        var trade = Trade(server);
        var attached = Drain(new OkxTradeOrderAmendRequestAttachedAlgo
        {
            AttachedAlgoId = "123", NewStopLossTriggerPrice = "41000", NewStopLossOrderPrice = "-1"
        });
        JToken order;
        if (batch)
        {
#pragma warning disable CS0618 // Required for REST.
            var first = new OkxTradeOrderAmendRequest { InstrumentId = Instrument, OrderId = 1, NewPrice = 42001m, AttachedAlgoOrders = attached };
#pragma warning restore CS0618
            var second = first with { OrderId = 2, AttachedAlgoOrders = null };
            Assert.True((await trade.AmendOrdersAsync([first, second])).Success);
            var orders = SignedBody(server, "amend-batch-orders");
            Assert.Null(orders[1]!["attachAlgoOrds"]);
            Assert.Same(attached, first.AttachedAlgoOrders);
            order = orders[0]!;
        }
        else
        {
            Assert.True((await trade.AmendOrderAsync(Instrument, 1, newPrice: 42001m, attachedAlgoOrders: attached)).Success);
            order = SignedBody(server, "amend-order");
        }

        var protection = Assert.Single(order["attachAlgoOrds"]!);
        Assert.Equal("123", (string?)protection["attachAlgoId"]);
        Assert.Equal("41000", (string?)protection["newSlTriggerPx"]);
        Assert.Equal("-1", (string?)protection["newSlOrdPx"]);
    }
}
