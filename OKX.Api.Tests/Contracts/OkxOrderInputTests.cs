using ApiSharp.Models;
using Newtonsoft.Json.Linq;
using OKX.Api.Algo;
using OKX.Api.Base;
using OKX.Api.Common;
using OKX.Api.Spread;
using OKX.Api.Tests.TestInfrastructure;
using OKX.Api.Trade;

namespace OKX.Api.Tests.Contracts;

public class OkxOrderInputTests
{
    private const string Instrument = "BTC-USDT-SWAP";
    private const string AlgoAck = """{"code":"0","data":[{"sCode":"0","algoId":"9007199254740993"}]}""";
    private static OkxRestApiClient Client(LocalOkxRestServer server) =>
        new(new OkxRestApiOptions(new OkxApiCredentials("key", "secret", "pass"))
        {
            BaseAddress = server.BaseAddress, AutoTimestamp = false
        });

    private sealed class Socket : OkxWebSocketApiClient
    {
        public List<object> Commands { get; } = [];

        internal override Task<CallResult<T>> RootQueryAsync<T>(OkxSocketEndpoint endpoint, object request, bool authenticated)
        {
            Commands.Add(request);
            return Task.FromResult(new CallResult<T>(new ServerError("Recorded")));
        }
    }

    private static OkxTradeOrderAmendRequest Amend() => new()
    {
#pragma warning disable CS0618 // instId is required for REST batches.
        InstrumentId = Instrument,
#pragma warning restore CS0618
        InstrumentIdCode = 101, OrderId = 42, NewPrice = 100
    };

    [Theory]
    [InlineData(null, null)]
    [InlineData(null, "   ")]
    [InlineData(0L, "abc")]
    [InlineData(-1L, null)]
    [InlineData(42L, "")]
    public async Task MissingOrInvalidTarget_StopsRestAndSocketBeforeSending(long? id, string? clientId)
    {
        using var server = new LocalOkxRestServer(new());
        var api = Client(server);
        using var ws = new Socket();
        var amend = Amend() with { OrderId = id, ClientOrderId = clientId };
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.Trade.AmendOrderAsync(Instrument, id, clientId, newPrice: 1));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.Trade.AmendOrdersAsync([Amend(), amend]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => ws.Trade.AmendOrderAsync(amend));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => ws.Trade.AmendOrdersAsync([Amend(), amend]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.Trade.CancelOrderAsync(Instrument, id, clientId));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => ws.Trade.CancelOrderAsync(new() { InstrumentIdCode = 101, OrderId = id, ClientOrderId = clientId }));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.Spread.AmendOrderAsync(id, clientId, newQuantity: 1));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => ws.Spread.AmendOrderAsync(new() { OrderId = id, ClientOrderId = clientId, NewPrice = "-1" }));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.Spread.CancelOrderAsync(id, clientId));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => ws.Spread.CancelOrderAsync(new() { OrderId = id, ClientOrderId = clientId }));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => api.Algo.AmendOrderAsync(Instrument, id, clientId, newSize: 1));
        Assert.Empty(server.Requests);
        Assert.Empty(ws.Commands);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-2")]
    [InlineData("0.000")]
    [InlineData("1,000")]
    [InlineData(" 1")]
    [InlineData("1e-3")]
    [InlineData("NaN")]
    [InlineData("")]
    [InlineData("1\0")]
    public async Task InvalidStringQuantity_IsNotOmittedOrRoundedEvenWhenPriceIsSet(string quantity)
    {
        using var server = new LocalOkxRestServer(new());
        using var ws = new Socket();
        var amend = Amend() with { NewQuantity = quantity };
        await Assert.ThrowsAnyAsync<ArgumentException>(() => Client(server).Trade.AmendOrdersAsync([Amend(), amend]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => ws.Trade.AmendOrderAsync(amend));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => ws.Trade.AmendOrdersAsync([Amend(), amend]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => ws.Spread.AmendOrderAsync(new() { OrderId = 42, NewPrice = "2", NewQuantity = quantity }));
        Assert.Empty(server.Requests);
        Assert.Empty(ws.Commands);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task NonPositiveQuantity_IsRejectedOnPlacementPrecheckAndAmendment(int quantity)
    {
        using var server = new LocalOkxRestServer(new());
        using var ws = new Socket();
        var api = Client(server);
        var order = new OkxTradeOrderPlaceRequest
        {
            InstrumentId = Instrument, InstrumentIdCode = 101, Size = quantity, Price = 100,
            OrderSide = OkxTradeOrderSide.Buy, TradeMode = OkxTradeMode.Cross, OrderType = OkxTradeOrderType.LimitOrder
        };
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => api.Trade.PlaceOrderAsync(Instrument, order.TradeMode,
            order.OrderSide, OkxTradePositionSide.Net, order.OrderType, quantity, 100));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => api.Trade.PlaceOrderAsync(order));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => api.Trade.PlaceOrdersAsync([order]));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => ws.Trade.PlaceOrderAsync(order));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => ws.Trade.PlaceOrdersAsync([order]));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => api.Trade.OrderPrecheckAsync(Instrument, order.TradeMode,
            order.OrderSide, order.OrderType, quantity, 100));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => api.Trade.AmendOrderAsync(Instrument, 42, newQuantity: quantity));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => api.Spread.PlaceOrderAsync("spread", order.OrderSide,
            OkxSpreadOrderType.LimitOrder, quantity, 1));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => ws.Spread.PlaceOrderAsync(new() { SpreadId = "spread", Quantity = quantity }));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => api.Spread.AmendOrderAsync(42, newQuantity: quantity));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => api.Algo.PlaceOrderAsync(Instrument, order.TradeMode,
            order.OrderSide, OkxAlgoOrderType.Trigger, size: quantity));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => api.Algo.AmendOrderAsync(Instrument, 42, newSize: quantity));
        Assert.Empty(server.Requests);
        Assert.Empty(ws.Commands);
    }

    [Fact]
    public async Task MissingSocketSize_IsNotAValidPlacement()
    {
        using var ws = new Socket();
        var order = new OkxTradeOrderPlaceRequest
        {
            InstrumentIdCode = 101, Price = 100, OrderSide = OkxTradeOrderSide.Buy,
            TradeMode = OkxTradeMode.Cross, OrderType = OkxTradeOrderType.LimitOrder
        };
        await Assert.ThrowsAsync<ArgumentException>(() => ws.Trade.PlaceOrderAsync(order));
        await Assert.ThrowsAsync<ArgumentException>(() => ws.Trade.PlaceOrdersAsync([order]));
        Assert.Empty(ws.Commands);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 0)]
    public async Task SmartIceberg_DoesNotSendNonPositiveSplits(int sizeLimit, int count)
    {
        using var server = new LocalOkxRestServer(new());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Client(server).Algo.PlaceOrderAsync(Instrument,
            OkxTradeMode.Cross, OkxTradeOrderSide.Buy, OkxAlgoOrderType.SmartIceberg, size: 10, sizeLimit: sizeLimit,
            limitOrderNumber: count, aggressiveness: OkxAlgoSmartIcebergAggressiveness.Mid));
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task ExplicitNonPositiveSplitSizes_StopBeforeSending()
    {
        using var server = new LocalOkxRestServer(new());
        using var ws = new Socket();
        var trade = Client(server).Trade;
        var order = new OkxTradeOrderPlaceRequest
        {
            InstrumentId = Instrument, InstrumentIdCode = 101, Size = 1, Price = 100,
            OrderSide = OkxTradeOrderSide.Buy, TradeMode = OkxTradeMode.Cross, OrderType = OkxTradeOrderType.LimitOrder,
            AttachedAlgoOrders = [new() { Size = 0, TakeProfitTriggerPrice = 120, TakeProfitOrderPrice = -1 }]
        };
        var amend = Amend() with { AttachedAlgoOrders = [new() { AttachedAlgoId = "123", NewSize = "-1" }] };
        await Assert.ThrowsAnyAsync<ArgumentException>(() => trade.PlaceOrdersAsync([order]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => trade.PlaceOrderAsync(order));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => trade.OrderPrecheckAsync(Instrument, order.TradeMode,
            order.OrderSide, order.OrderType, 1, 100, attachedAlgoOrders: order.AttachedAlgoOrders));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => trade.AmendOrdersAsync([amend]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => trade.AmendOrderAsync(Instrument, 42, newPrice: 100,
            attachedAlgoOrders: amend.AttachedAlgoOrders));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => ws.Trade.PlaceOrderAsync(order));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => ws.Trade.PlaceOrdersAsync([order]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => ws.Trade.AmendOrderAsync(amend));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => ws.Trade.AmendOrdersAsync([amend]));
        Assert.Empty(server.Requests);
        Assert.Empty(ws.Commands);
    }

    [Fact]
    public async Task MissingChangeOrInstrument_IsNotAnAmendment()
    {
        using var server = new LocalOkxRestServer(new());
        using var ws = new Socket();
        var api = Client(server);
        var unchanged = Amend() with { NewPrice = null, CancelOnFail = true, RequestId = "R" };
        await Assert.ThrowsAsync<ArgumentException>(() => api.Trade.AmendOrderAsync(Instrument, 42, cancelOnFail: true));
        await Assert.ThrowsAsync<ArgumentException>(() => api.Trade.AmendOrdersAsync([unchanged]));
        await Assert.ThrowsAsync<ArgumentException>(() => ws.Trade.AmendOrderAsync(unchanged));
        await Assert.ThrowsAsync<ArgumentException>(() => ws.Trade.AmendOrdersAsync([unchanged]));
        await Assert.ThrowsAsync<ArgumentException>(() => api.Trade.AmendOrderAsync(" ", 42, newPrice: 1));
#pragma warning disable CS0618
        await Assert.ThrowsAsync<ArgumentException>(() => api.Trade.AmendOrdersAsync([Amend() with { InstrumentId = null }]));
#pragma warning restore CS0618
        await Assert.ThrowsAsync<ArgumentException>(() => api.Spread.AmendOrderAsync(42));
        await Assert.ThrowsAsync<ArgumentException>(() => ws.Spread.AmendOrderAsync(new() { OrderId = 42, NewPrice = " " }));
        await Assert.ThrowsAsync<ArgumentException>(() => api.Algo.AmendOrderAsync(Instrument, 42, cancelOnFail: true));
        await Assert.ThrowsAsync<ArgumentException>(() => api.Algo.AmendOrderAsync("", 42, newSize: 1));
        Assert.Empty(server.Requests);
        Assert.Empty(ws.Commands);
    }

    [Fact]
    public async Task StringQuantitiesKeepPrecisionAndSpreadPricesMayBeNegative()
    {
        const string quantity = "0.000000000000000000000000000001";
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/trade/amend-batch-orders"] = """{"code":"0","data":[{"ordId":"42","sCode":"0"}]}"""
        });
        var request = Amend() with { NewPrice = null, NewQuantity = quantity };
        Assert.True((await Client(server).Trade.AmendOrdersAsync([request])).Success);
        Assert.Equal(quantity, (string?)JArray.Parse(Assert.Single(server.Requests).Body)[0]!["newSz"]);
        using var ws = new Socket();
        await ws.Spread.AmendOrderAsync(new() { ClientOrderId = "abc", NewPrice = "-0.01" });
        Assert.Single(ws.Commands);
    }

    [Fact]
    public async Task AlgoAmend_WritesStringIdWithoutLosingDeleteOrMarketPrices()
    {
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/amend-algos"] = AlgoAck });
        var result = await Client(server).Algo.AmendOrderAsync(Instrument, 9007199254740993,
            newTakeProfitTriggerPrice: 0, newStopLossTriggerPrice: 100, newStopLossOrderPrice: -1);
        Assert.True(result.Success);
        var body = JObject.Parse(Assert.Single(server.Requests).Body);
        Assert.Equal(JTokenType.String, body["algoId"]!.Type);
        Assert.Equal("9007199254740993", (string?)body["algoId"]);
        Assert.Equal("0", (string?)body["newTpTriggerPx"]);
        Assert.Equal("-1", (string?)body["newSlOrdPx"]);
    }

    [Fact]
    public async Task AlgoPlace_FullCloseReplacesSizeOnlyForSupportedTypes()
    {
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/order-algo"] = AlgoAck });
        var api = Client(server);
        Task Place(OkxAlgoOrderType type, decimal? size, decimal? fraction) =>
            api.Algo.PlaceOrderAsync(Instrument, OkxTradeMode.Cross, OkxTradeOrderSide.Sell, type,
                size: size, closeFraction: fraction, reduceOnly: true, slTriggerPrice: 100, slOrderPrice: -1);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => Place(OkxAlgoOrderType.Conditional, null, null));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => Place(OkxAlgoOrderType.OCO, 1, 1));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => Place(OkxAlgoOrderType.Conditional, null, 0.5m));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => Place(OkxAlgoOrderType.Trigger, null, 1));
        await Place(OkxAlgoOrderType.Conditional, null, 1);
        var body = JObject.Parse(Assert.Single(server.Requests).Body);
        Assert.Equal("1", (string?)body["closeFraction"]);
        Assert.Null(body["sz"]);
    }

    [Theory]
    [InlineData("0.0001")]
    [InlineData("0.01")]
    [InlineData("0.00375")]
    public async Task Twap_RatioIsAnInvariantStringNotAnEnumOrPercent(string value)
    {
        const string reply = """{"code":"0","data":[{"sCode":"0","algoId":"42","algoClOrdId":"t1"}]}""";
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/order-algo"] = reply });
        var ratio = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        var result = await Client(server).Algo.PlaceTwapOrderAsync(Instrument, OkxTradeMode.Cross, OkxTradeOrderSide.Buy,
            10, 1, 100, 10, priceVarianceRatio: ratio, positionSide: OkxTradePositionSide.Net, clientOrderId: "t1");
        Assert.True(result.Success);
        var body = JObject.Parse(Assert.Single(server.Requests).Body);
        Assert.Equal("twap", (string?)body["ordType"]);
        Assert.Equal("net", (string?)body["posSide"]);
        Assert.Equal("t1", (string?)body["algoClOrdId"]);
        Assert.False(string.IsNullOrWhiteSpace((string?)body["tag"]));
        Assert.Null(body["pxSpread"]);
        foreach (var (key, expected) in new[] { ("sz", "10"), ("szLimit", "1"), ("pxLimit", "100"), ("timeInterval", "10"), ("pxVar", value) })
        {
            Assert.Equal(JTokenType.String, body[key]!.Type);
            Assert.Equal(expected, (string?)body[key]);
        }
    }

    [Fact]
    public async Task Twap_InvalidInputsNeverSend()
    {
        using var server = new LocalOkxRestServer(new());
        var api = Client(server);
        Task Place(decimal? ratio, decimal? spread = null) =>
            api.Algo.PlaceTwapOrderAsync(Instrument, OkxTradeMode.Cross, OkxTradeOrderSide.Buy, 10, 1, 100, 10, ratio, spread);
        await Assert.ThrowsAsync<ArgumentException>(() => Place(null));
        await Assert.ThrowsAsync<ArgumentException>(() => Place(0.01m, 0));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Place(0.000099m));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Place(0.010001m));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Place(null, -1));
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task Twap_LegacyEnumNeverBecomesAnInventedPercentage()
    {
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/order-algo"] = AlgoAck });
        var api = Client(server);
        Task Place(OkxPriceVariance? mode = null, decimal? spread = null, decimal average = 1, decimal limit = 0, long interval = 10)
            => api.Algo.PlaceOrderAsync(Instrument, OkxTradeMode.Cross, OkxTradeOrderSide.Buy, OkxAlgoOrderType.TWAP,
                size: 10, priceVariance: mode, priceSpread: spread, sizeLimit: average, priceLimit: limit, timeInterval: interval);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => Place());
        await Assert.ThrowsAnyAsync<ArgumentException>(() => Place(OkxPriceVariance.Variance));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => Place(OkxPriceVariance.Variance, 1));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => Place(OkxPriceVariance.Spread));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => Place(spread: -1));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => Place(spread: 0, average: 0));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => Place(spread: 0, limit: -1));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => Place(spread: 0, interval: 0));
        await Place(spread: 0);
        await Place(OkxPriceVariance.Spread, 1);
        Assert.Equal(2, server.Requests.Count);
        var bodies = server.Requests.Select(r => JObject.Parse(r.Body)).ToArray();
        Assert.All(bodies, b => Assert.Null(b["pxVar"]));
        Assert.Equal("0", (string?)bodies[0]["pxSpread"]);
        Assert.Equal("1", (string?)bodies[1]["pxSpread"]);
    }
}
