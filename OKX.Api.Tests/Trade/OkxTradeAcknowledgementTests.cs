using ApiSharp.Models;
using Newtonsoft.Json.Linq;
using OKX.Api.Base;
using OKX.Api.Tests.TestInfrastructure;
using OKX.Api.Trade;

namespace OKX.Api.Tests.Trade;

public class OkxTradeAcknowledgementTests
{
    private static OkxTradeOrderPlaceRequest Place() => new()
    {
        InstrumentId = "BTC-USDT", InstrumentIdCode = 101, TradeMode = OkxTradeMode.Cash,
        OrderSide = OkxTradeOrderSide.Buy, OrderType = OkxTradeOrderType.LimitOrder, Size = 1m, Price = 100m
    };

    private static OkxTradeRestClient Trade(LocalOkxRestServer server, bool raw = false) =>
        new OkxRestApiClient(new OkxRestApiOptions(new OkxApiCredentials("key", "secret", "pass"))
        {
            BaseAddress = server.BaseAddress, AutoTimestamp = false, RawResponse = raw
        }).Trade;

    private sealed class Socket(JObject reply) : OkxWebSocketApiClient
    {
        internal int Sent { get; private set; }
        internal JObject? Command { get; private set; }

        internal override Task<CallResult<T>> RootQueryAsync<T>(OkxSocketEndpoint endpoint, object request, bool authenticated)
        {
            Sent++;
            var command = JObject.FromObject(request, Newtonsoft.Json.JsonSerializer.Create(SerializerOptions.WithConverters));
            Command = command;
            reply["id"] = command["id"];
            reply["op"] = command["op"];
            Assert.True(HandleQueryResponse<T>(null!, request, reply, out var result));
            return Task.FromResult(result!);
        }
    }

    [Fact]
    public async Task MutableSocketPlaceBatch_PreservesEachInstrumentAndSize()
    {
        using var socket = new Socket(JObject.Parse("""{"code":"0","data":[{"ordId":"11","sCode":"0"},{"ordId":"22","sCode":"0"}]}"""));
        var order = Place();
        IEnumerable<OkxTradeOrderPlaceRequest> Orders()
        {
            yield return order;
            order.InstrumentIdCode = 202;
            order.Size = 2;
            yield return order;
        }

        Assert.True((await socket.Trade.PlaceOrdersAsync(Orders(), 123456)).Success);
        Assert.Equal(1, socket.Sent);
        Assert.Equal("123456", (string?)socket.Command!["expTime"]);
        var args = socket.Command["args"]!;
        Assert.Equal(new long[] { 101, 202 }, args.Select(row => (long)row["instIdCode"]!));
        Assert.Equal(new[] { "1", "2" }, args.Select(row => (string?)row["sz"]));
        Assert.All(args, row => Assert.Null(row["instId"]));
        Assert.Equal("BTC-USDT", order.InstrumentId);
    }

    [Fact]
    public async Task MutableSocketAmendBatch_PreservesEachOrderAndRequestId()
    {
        using var socket = new Socket(JObject.Parse("""{"code":"0","data":[{"ordId":"22","reqId":"b","sCode":"0"},{"ordId":"11","reqId":"a","sCode":"0"}]}"""));
        static IEnumerable<OkxTradeOrderAmendRequest> Orders()
        {
            var order = new OkxTradeOrderAmendRequest { InstrumentIdCode = 101, OrderId = 11, RequestId = "a", NewPrice = 10 };
            yield return order;
            order.OrderId = 22;
            order.RequestId = "b";
            order.NewPrice = 20;
            yield return order;
        }

        Assert.True((await socket.Trade.AmendOrdersAsync(Orders())).Success);
        Assert.Equal(1, socket.Sent);
        var args = socket.Command!["args"]!;
        Assert.Equal(new[] { "11", "22" }, args.Select(row => (string?)row["ordId"]));
        Assert.Equal(new[] { "a", "b" }, args.Select(row => (string?)row["reqId"]));
        Assert.Equal(new[] { "10", "20" }, args.Select(row => (string?)row["newPx"]));
    }

    [Theory]
    [InlineData("""{"code":"0"}""")]
    [InlineData("""{"code":"0","data":null}""")]
    [InlineData("""{"code":"0","data":[]}""")]
    [InlineData("""{"code":"0","data":[null]}""")]
    [InlineData("""{"code":"0","data":[{}]}""")]
    [InlineData("""{"code":"0","data":[{"ordId":"12"}]}""")]
    [InlineData("""{"code":"0","data":[{"sCode":"0"}]}""")]
    [InlineData("""{"code":"0","data":[{"ordId":"12","sCode":false}]}""")]
    [InlineData("""{"code":"0","data":[{"ordId":"12","sCode":"0"},{"ordId":"13","sCode":"0"}]}""")]
    [InlineData("""{"data":[{"ordId":"12","sCode":"0"}]}""")]
    [InlineData("""{"code":null,"data":[{"ordId":"12","sCode":"0"}]}""")]
    [InlineData("""{"code":false,"data":[{"ordId":"12","sCode":"0"}]}""")]
    public async Task UnconfirmedSingle_FailsOnBothTransportsWithoutReplay(string json)
    {
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/order"] = json });
        using var socket = new Socket(JObject.Parse(json));
        var rest = await Trade(server, raw: true).PlaceOrderAsync(Place());
        var ws = await socket.Trade.PlaceOrderAsync(Place());

        Assert.Single(server.Requests);
        Assert.Equal(1, socket.Sent);
        Assert.False(rest.Success);
        Assert.False(ws.Success);
        Assert.Equal(json, rest.Raw);
        Assert.Equal("order", (string?)JObject.Parse(ws.Raw!)["op"]);
        Assert.Null(rest.Error?.Code);
        Assert.Null(ws.Error?.Code);
    }

    [Theory]
    [InlineData("""{"data":[{"ordId":"12","sCode":"0"}]}""")]
    [InlineData("""{"code":false,"data":[{"ordId":"12","sCode":"0"}]}""")]
    public async Task InvalidEnvelope_StillExposesOrdersForReconciliation(string json)
    {
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/batch-orders"] = json });
        using var socket = new Socket(JObject.Parse(json));
        var rest = await Trade(server).PlaceOrdersAsync([Place()]);
        var ws = await socket.Trade.PlaceOrdersAsync([Place()]);
        Assert.False(rest.Success);
        Assert.False(ws.Success);
        Assert.Equal(12, Assert.Single(rest.Data).OrderId);
        Assert.Equal(rest.Data, ws.Data);
        Assert.Single(server.Requests);
        Assert.Equal(1, socket.Sent);
    }

    [Theory]
    [InlineData("0", "")]
    [InlineData("0", ",null")]
    [InlineData("0", ",{}")]
    [InlineData("0", """,{"sCode":"bad"}""")]
    [InlineData("0", """,{"ordId":"12","sCode":"0"}""", 2)]
    [InlineData("0", """,{"ordId":"13","sCode":"00"}""")]
    [InlineData("0", """,{"ordId":"not-a-number","sCode":"0"}""")]
    [InlineData("0", """,{"ordId":"13","sCode":"0"},{"ordId":"14","sCode":"0"}""", 3)]
    [InlineData("2", ",null")]
    [InlineData("2", """,{"sCode":"0","ts":"bad","ordId":"13"}""")]
    [InlineData("1", ",{}")]
    public async Task IncompleteBatch_PreservesReadableItemsEvenWithRawDisabled(string code, string tail, int kept = 1)
    {
        var json = $$"""{"code":"{{code}}","data":[{"ordId":"12","sCode":"0"}{{tail}}]}""";
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/batch-orders"] = json });
        using var socket = new Socket(JObject.Parse(json));
        var rest = await Trade(server).PlaceOrdersAsync([Place(), Place()]);
        var ws = await socket.Trade.PlaceOrdersAsync([Place(), Place()]);

        Assert.Single(server.Requests);
        Assert.Equal(1, socket.Sent);
        Assert.False(rest.Success);
        Assert.False(ws.Success);
        Assert.True(string.IsNullOrEmpty(rest.Raw));
        Assert.Equal(code == "0" ? null : (int?)int.Parse(code), rest.Error?.Code);
        Assert.Equal(rest.Error?.Code, ws.Error?.Code);
        Assert.Equal(12, rest.Data.First().OrderId);
        Assert.Equal(kept, rest.Data.Count);
        Assert.Equal(rest.Data, ws.Data);
        Assert.Equal("batch-orders", (string?)JObject.Parse(ws.Raw!)["op"]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Amendment_MalformedFirstRowDoesNotHideLaterOutcomes(int code)
    {
        var json = $$"""{"code":"{{code}}","data":[{"sCode":[]},{"ordId":"12","sCode":"0"},{"ordId":"","sCode":"51008","subCode":"1000"}]}""";
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/amend-batch-orders"] = json });
        using var socket = new Socket(JObject.Parse(json));
#pragma warning disable CS0618
        var first = new OkxTradeOrderAmendRequest { InstrumentId = "BTC-USDT", InstrumentIdCode = 101, OrderId = 11, NewPrice = 2 };
#pragma warning restore CS0618
        var orders = new[] { first, first with { OrderId = 12 }, first with { OrderId = 13 } };
        var rest = await Trade(server, raw: true).AmendOrdersAsync(orders);
        var ws = await socket.Trade.AmendOrdersAsync(orders);
        Assert.False(rest.Success);
        Assert.False(ws.Success);
        Assert.Equal(json, rest.Raw);
        Assert.Equal(code == 0 ? null : (int?)code, rest.Error?.Code);
        Assert.Equal(rest.Error?.Code, ws.Error?.Code);
        Assert.Equal(new[] { "0", "51008" }, rest.Data.Select(row => row.ErrorCode));
        Assert.Equal("1000", rest.Data[1].SubCode);
        Assert.Equal(rest.Data, ws.Data);
        Assert.Single(server.Requests);
        Assert.Equal(1, socket.Sent);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task CancellationBatch_PreservesAcceptedAndRejectedItems(int code)
    {
        var json = $$"""{"code":"{{code}}","data":[{"ordId":"12","sCode":"0"},{"ordId":"13","sCode":"51400","sMsg":"Already canceled"}]}""";
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/cancel-batch-orders"] = json });
        using var socket = new Socket(JObject.Parse(json));
#pragma warning disable CS0618 // REST requires instId.
        var first = new OkxTradeOrderCancelRequest { InstrumentId = "BTC-USDT", InstrumentIdCode = 101, OrderId = 12 };
#pragma warning restore CS0618
        var orders = new[] { first, first with { OrderId = 13 } };
        var rest = await Trade(server).CancelOrdersAsync(orders);
        var ws = await socket.Trade.CancelOrdersAsync(orders);
        Assert.Single(server.Requests);
        Assert.Equal(1, socket.Sent);
        Assert.Equal(code == 0, rest.Success);
        Assert.Equal(rest.Success, ws.Success);
        Assert.Equal(code == 0 ? null : (int?)code, ws.Error?.Code);
        Assert.Equal(new[] { "0", "51400" }, rest.Data.Select(row => row.ErrorCode));
        Assert.Equal(rest.Data, ws.Data);
        var body = JArray.Parse(server.Requests[0].Body);
        Assert.Equal("BTC-USDT", (string?)body[0]!["instId"]);
        Assert.Null(body[0]!["instIdCode"]);
        Assert.Equal(JTokenType.String, body[0]!["ordId"]!.Type);
        Assert.Equal(JTokenType.String, socket.Command!["args"]![0]!["ordId"]!.Type);
        Assert.Equal(101, first.InstrumentIdCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(21)]
    public async Task CancelBatch_RejectsInvalidCountWithoutSending(int count)
    {
        using var server = new LocalOkxRestServer(new());
        using var socket = new Socket(new());
#pragma warning disable CS0618
        var orders = Enumerable.Repeat(new OkxTradeOrderCancelRequest { InstrumentId = "BTC-USDT", InstrumentIdCode = 101, OrderId = 12 }, count);
#pragma warning restore CS0618
        await Assert.ThrowsAsync<ArgumentException>(() => Trade(server).CancelOrdersAsync(orders));
        await Assert.ThrowsAsync<ArgumentException>(() => socket.Trade.CancelOrdersAsync(orders));
        Assert.Empty(server.Requests);
        Assert.Equal(0, socket.Sent);
    }

    [Fact]
    public async Task EmptyOrderList_IsStillAValidQueryResult()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/trade/orders-pending"] = """{"code":"0","data":[]}"""
        });
        var result = await Trade(server).GetOpenOrdersAsync(new OkxTradeOpenOrdersRequest());
        Assert.True(result.Success);
        Assert.Empty(result.Data);
    }

    [Theory]
    [InlineData("[{}]")]
    [InlineData("""{"code":"0","data":{"sCode":"0","ordId":"12"}}""")]
    [InlineData("""{"code":"0","data":[{"sCode":"0","ordId":"12","ts":"bad"}]}""")]
    public async Task InvalidCancellationReply_DoesNotThrowOrClaimSuccess(string json)
    {
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/cancel-order"] = json });
        var result = await Trade(server).CancelOrderAsync("BTC-USDT", 12);
        Assert.False(result.Success);
        Assert.Null(result.Data);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task Cancel_RequiresInstrumentAndOrderReferenceBeforeSending()
    {
        using var server = new LocalOkxRestServer(new());
        using var socket = new Socket(new());
        var trade = Trade(server);
        await Assert.ThrowsAsync<ArgumentException>(() => trade.CancelOrderAsync("BTC-USDT"));
        await Assert.ThrowsAsync<ArgumentException>(() => trade.CancelOrdersAsync([new() { InstrumentIdCode = 101, OrderId = 12 }]));
        await Assert.ThrowsAsync<ArgumentException>(() => socket.Trade.CancelOrderAsync(new() { InstrumentIdCode = 101 }));
        Assert.Empty(server.Requests);
        Assert.Equal(0, socket.Sent);
    }

    [Theory]
    [InlineData("""{"ordId":"11","sCode":"0","clOrdId":"abc"}""")]
    [InlineData("""{"ordId":"11","sCode":"0","clOrdId":""}""")]
    [InlineData("""{"ordId":"11","sCode":"0"}""")]
    [InlineData("""{"ordId":"11","sCode":"0","clOrdId":123}""", "123")]
    public async Task Place_RequiresSubmittedClientIdOnAcceptance(string row, string clientId = "ABC")
    {
        var json = """{"code":"0","data":[""" + row + "]}";
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/order"] = json });
        using var socket = new Socket(JObject.Parse(json));
        var order = Place() with { ClientOrderId = clientId };
        var rest = await Trade(server).PlaceOrderAsync(order);
        var ws = await socket.Trade.PlaceOrderAsync(order);
        Assert.False(rest.Success);
        Assert.False(ws.Success);
        Assert.Null(rest.Error!.Code);
        Assert.Equal(11, rest.Data.OrderId);
        Assert.Equal(rest.Data, ws.Data);
        Assert.Single(server.Requests);
        Assert.Equal(1, socket.Sent);
    }

    [Fact]
    public async Task Place_ParameterOverloadAlsoChecksClientId()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/trade/order"] = """{"code":"0","data":[{"ordId":"11","clOrdId":"foreign","sCode":"0"}]}"""
        });
        var result = await Trade(server).PlaceOrderAsync("BTC-USDT", OkxTradeMode.Cash, OkxTradeOrderSide.Buy,
            OkxTradePositionSide.Net, OkxTradeOrderType.MarketOrder, 1, clientOrderId: "mine");
        Assert.False(result.Success);
        Assert.Equal("foreign", result.Data.ClientOrderId);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData(11L, "ignored", "22", "ignored", false)]
    [InlineData(null, "mine", "11", "other", false)]
    [InlineData(null, "mine", "11", "", false)]
    [InlineData(null, "mine", "11", "mine", true)]
    [InlineData(11L, "ignored", "11", "actual", true)]
    public async Task Cancel_ChecksTheEffectiveTarget(long? orderId, string clientId, string returnedId, string returnedClient, bool expected)
    {
        var json = $$"""{"code":"0","data":[{"ordId":"{{returnedId}}","clOrdId":"{{returnedClient}}","sCode":"0"}]}""";
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/cancel-order"] = json });
        using var socket = new Socket(JObject.Parse(json));
        var rest = await Trade(server).CancelOrderAsync("BTC-USDT", orderId, clientId);
        var ws = await socket.Trade.CancelOrderAsync(new() { InstrumentIdCode = 101, OrderId = orderId, ClientOrderId = clientId });
        Assert.Equal(expected, rest.Success);
        Assert.Equal(expected, ws.Success);
        Assert.Equal(returnedClient, rest.Data.ClientOrderId);
        Assert.Equal(rest.Data, ws.Data);
        Assert.Single(server.Requests);
        Assert.Equal(1, socket.Sent);
    }

    [Theory]
    [InlineData("11", "a", false)]
    [InlineData("11", "", false)]
    [InlineData("22", "A", false)]
    [InlineData("11", "A", true)]
    public async Task Amend_RequiresBothOrderAndRequestId(string id, string requestId, bool expected)
    {
        var json = $$"""{"code":"0","data":[{"ordId":"{{id}}","reqId":"{{requestId}}","sCode":"0"}]}""";
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/amend-order"] = json });
        using var socket = new Socket(JObject.Parse(json));
        var rest = await Trade(server).AmendOrderAsync("BTC-USDT", 11, requestId: "A", newPrice: 2);
        var ws = await socket.Trade.AmendOrderAsync(new() { InstrumentIdCode = 101, OrderId = 11, RequestId = "A", NewPrice = 2 });
        Assert.Equal(expected, rest.Success);
        Assert.Equal(expected, ws.Success);
        Assert.Equal(requestId, rest.Data.RequestId);
        Assert.Equal(rest.Data, ws.Data);
        Assert.Single(server.Requests);
        Assert.Equal(1, socket.Sent);
    }

    [Theory]
    [InlineData("11", "0", false)]
    [InlineData("11", "51400", false)]
    [InlineData("33", "0", false)]
    [InlineData("", "51400", true)]
    [InlineData("22", "0", true)]
    public async Task CancelBatch_EachTargetCanBeUsedOnce(string firstId, string status, bool expected)
    {
        var json = $$"""{"code":"0","data":[{"ordId":"{{firstId}}","sCode":"{{status}}"},{"ordId":"11","sCode":"0"}]}""";
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/cancel-batch-orders"] = json });
        using var socket = new Socket(JObject.Parse(json));
#pragma warning disable CS0618 // REST requires instId.
        var first = new OkxTradeOrderCancelRequest { InstrumentId = "BTC-USDT", InstrumentIdCode = 101, OrderId = 11 };
#pragma warning restore CS0618
        var orders = new[] { first, first with { OrderId = 22 } };
        var rest = await Trade(server).CancelOrdersAsync(orders);
        var ws = await socket.Trade.CancelOrdersAsync(orders);
        Assert.Equal(expected, rest.Success);
        Assert.Equal(expected, ws.Success);
        Assert.Equal(status, rest.Data[0].ErrorCode);
        Assert.Equal(11, rest.Data[1].OrderId);
        Assert.Equal(rest.Data, ws.Data);
        Assert.Single(server.Requests);
        Assert.Equal(1, socket.Sent);
    }

    [Theory]
    [InlineData("22", "B", "11", "A", true)]
    [InlineData("22", "A", "11", "B", false)]
    [InlineData("22", "B", "11", "B", false)]
    [InlineData("11", "B", "11", "A", true, 11)]
    [InlineData("11", "A", "11", "A", false, 11)]
    public async Task AmendBatch_MatchesPairsRatherThanIndependentIdSets(
        string id1, string req1, string id2, string req2, bool expected, int secondTarget = 22)
    {
        var json = $$"""
            {"code":"0","data":[{"ordId":"{{id1}}","reqId":"{{req1}}","sCode":"0"},
                                {"ordId":"{{id2}}","reqId":"{{req2}}","sCode":"0"}]}
            """;
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/amend-batch-orders"] = json });
        using var socket = new Socket(JObject.Parse(json));
#pragma warning disable CS0618 // REST requires instId.
        var first = new OkxTradeOrderAmendRequest { InstrumentId = "BTC-USDT", InstrumentIdCode = 101, OrderId = 11, RequestId = "A", NewPrice = 2 };
#pragma warning restore CS0618
        var orders = new[] { first, first with { OrderId = secondTarget, RequestId = "B" } };
        var rest = await Trade(server).AmendOrdersAsync(orders);
        var ws = await socket.Trade.AmendOrdersAsync(orders);
        Assert.Equal(expected, rest.Success);
        Assert.Equal(expected, ws.Success);
        Assert.Equal(new[] { req1, req2 }, rest.Data.Select(row => row.RequestId));
        Assert.Equal(rest.Data, ws.Data);
        Assert.Single(server.Requests);
        Assert.Equal(1, socket.Sent);
    }

    [Theory]
    [InlineData("B", "A", "0", true)]
    [InlineData("A", "A", "0", false)]
    [InlineData("C", "A", "0", false)]
    [InlineData("", "A", "51008", true)]
    [InlineData("A", "A", "51008", false)]
    public async Task PlaceBatch_ReservesNamedIdsAcrossAllRows(string first, string second, string status, bool expected)
    {
        var json = $$"""
            {"code":"0","data":[{"ordId":"11","clOrdId":"{{first}}","sCode":"{{status}}"},
                                {"ordId":"22","clOrdId":"{{second}}","sCode":"0"}]}
            """;
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/batch-orders"] = json });
        using var socket = new Socket(JObject.Parse(json));
        var orders = new[] { Place() with { ClientOrderId = "A" }, Place() with { ClientOrderId = "B" } };
        var rest = await Trade(server).PlaceOrdersAsync(orders);
        var ws = await socket.Trade.PlaceOrdersAsync(orders);
        Assert.Equal(expected, rest.Success);
        Assert.Equal(expected, ws.Success);
        Assert.Equal(new[] { first, second }, rest.Data.Select(row => row.ClientOrderId));
        Assert.Equal(rest.Data, ws.Data);
        Assert.Single(server.Requests);
        Assert.Equal(1, socket.Sent);
    }

    [Fact]
    public async Task PlaceBatch_DuplicateClientIdIsRejectedBeforeSending()
    {
        using var server = new LocalOkxRestServer(new());
        using var socket = new Socket(new());
        var order = Place() with { ClientOrderId = "repeat" };
        await Assert.ThrowsAsync<ArgumentException>(() => Trade(server).PlaceOrdersAsync([order, order]));
        await Assert.ThrowsAsync<ArgumentException>(() => socket.Trade.PlaceOrdersAsync([order, order]));
        Assert.Empty(server.Requests);
        Assert.Equal(0, socket.Sent);
    }

    [Theory]
    [InlineData("A", "", true)]
    [InlineData("", "A", true)]
    [InlineData("A", "A", false)]
    [InlineData("B", "", false)]
    public async Task PlaceBatch_UnnamedOrderCannotHideDuplicateOrMissingEcho(string first, string second, bool expected)
    {
        var json = $$"""
            {"code":"0","data":[{"ordId":"11","clOrdId":"{{first}}","sCode":"0"},
                                {"ordId":"22","clOrdId":"{{second}}","sCode":"0"}]}
            """;
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/batch-orders"] = json });
        using var socket = new Socket(JObject.Parse(json));
        var orders = new[] { Place(), Place() with { ClientOrderId = "A" } };
        var rest = await Trade(server).PlaceOrdersAsync(orders);
        var ws = await socket.Trade.PlaceOrdersAsync(orders);
        Assert.Equal(expected, rest.Success);
        Assert.Equal(expected, ws.Success);
        Assert.Equal(2, rest.Data.Count);
        Assert.Equal(rest.Data, ws.Data);
        Assert.Single(server.Requests);
        Assert.Equal(1, socket.Sent);
    }

    [Fact]
    public async Task PartialAmendment_ForeignClientIdRetainsNumericAggregateAndBothOutcomes()
    {
        const string json = """
            {"code":"2","msg":"partial","data":[
             {"ordId":"","clOrdId":"other","sCode":"51008","sMsg":"rejected","subCode":"detail"},
             {"ordId":"22","clOrdId":"B","sCode":"0"}]}
            """;
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/amend-batch-orders"] = json });
        using var socket = new Socket(JObject.Parse(json));
#pragma warning disable CS0618
        var order = new OkxTradeOrderAmendRequest { InstrumentId = "BTC-USDT", InstrumentIdCode = 101, ClientOrderId = "A", NewPrice = 2 };
#pragma warning restore CS0618
        var orders = new[] { order, order with { ClientOrderId = "B" } };
        var rest = await Trade(server).AmendOrdersAsync(orders);
        var ws = await socket.Trade.AmendOrdersAsync(orders);
        Assert.False(rest.Success);
        Assert.False(ws.Success);
        Assert.Equal(2, rest.Error!.Code);
        Assert.Equal(2, ws.Error!.Code);
        Assert.Contains("Reconcile", rest.Error.Message);
        Assert.Equal(rest.Error.Message, ws.Error.Message);
        Assert.Equal("detail", rest.Data[0].SubCode);
        Assert.Equal(22, rest.Data[1].OrderId);
        Assert.Equal(rest.Data, ws.Data);
        Assert.True(string.IsNullOrEmpty(rest.Raw));
        Assert.Single(server.Requests);
        Assert.Equal(1, socket.Sent);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1")]
    public async Task RejectionForDifferentOrder_IsNotAttributedToTheSubmittedTarget(string code)
    {
        var json = $$"""{"code":"{{code}}","data":[{"ordId":"22","sCode":"51400","sMsg":"rejected"}]}""";
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/cancel-order"] = json });
        using var socket = new Socket(JObject.Parse(json));
        var rest = await Trade(server).CancelOrderAsync("BTC-USDT", 11);
        var ws = await socket.Trade.CancelOrderAsync(new() { InstrumentIdCode = 101, OrderId = 11 });
        Assert.False(rest.Success);
        Assert.False(ws.Success);
        Assert.Contains("IDs do not match", rest.Error!.Message);
        Assert.Equal(code == "0" ? null : (int?)1, rest.Error.Code);
        Assert.Equal(rest.Error.Code, ws.Error!.Code);
        Assert.Equal("51400", rest.Data.ErrorCode);
        Assert.Equal(rest.Data, ws.Data);
        Assert.Single(server.Requests);
        Assert.Equal(1, socket.Sent);
    }

    [Theory]
    [InlineData("A", true)]
    [InlineData("B", false)]
    public async Task AmendByClientId_RequiresClientAndRequestId(string returnedClientId, bool expected)
    {
        var json = $$"""{"code":"0","data":[{"ordId":"11","clOrdId":"{{returnedClientId}}","reqId":"R","sCode":"0"}]}""";
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/amend-order"] = json });
        using var socket = new Socket(JObject.Parse(json));
        var rest = await Trade(server).AmendOrderAsync("BTC-USDT", clientOrderId: "A", requestId: "R", newPrice: 2);
        var ws = await socket.Trade.AmendOrderAsync(new() { InstrumentIdCode = 101, ClientOrderId = "A", RequestId = "R", NewPrice = 2 });
        Assert.Equal(expected, rest.Success);
        Assert.Equal(expected, ws.Success);
        Assert.Equal(rest.Data, ws.Data);
    }

    [Fact]
    public async Task CancelBatch_MixedTargetsCanBeReassignedWhenOneReplyFitsBoth()
    {
        const string json = """
            {"code":"0","data":[{"ordId":"11","clOrdId":"A","sCode":"0"},{"ordId":"11","sCode":"51400"}]}
            """;
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/cancel-batch-orders"] = json });
        using var socket = new Socket(JObject.Parse(json));
#pragma warning disable CS0618
        var order = new OkxTradeOrderCancelRequest { InstrumentId = "BTC-USDT", InstrumentIdCode = 101, OrderId = 11 };
#pragma warning restore CS0618
        var orders = new[] { order, order with { OrderId = null, ClientOrderId = "A" } };
        var rest = await Trade(server).CancelOrdersAsync(orders);
        var ws = await socket.Trade.CancelOrdersAsync(orders);
        Assert.True(rest.Success);
        Assert.True(ws.Success);
        Assert.Equal(new[] { "0", "51400" }, rest.Data.Select(row => row.ErrorCode));
        Assert.Equal(rest.Data, ws.Data);
    }
}
