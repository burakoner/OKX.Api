using System.Security.Cryptography;
using System.Text;
using ApiSharp.Models;
using ApiSharp.Throttling;
using Newtonsoft.Json.Linq;
using OKX.Api.Algo;
using OKX.Api.Tests.TestInfrastructure;

namespace OKX.Api.Tests.Algo;

public class OkxAlgoCancellationTests
{
    private const string Path = "/api/v5/trade/cancel-algos";
    private const string Route = "POST " + Path;

    private static OkxAlgoRestClient Client(LocalOkxRestServer server, bool raw = false, RateLimitingBehavior behavior = RateLimitingBehavior.Fail) =>
        new OkxRestApiClient(new OkxRestApiOptions(new OkxApiCredentials("key", "secret", "pass"))
        {
            BaseAddress = server.BaseAddress, AutoTimestamp = false, RawResponse = raw,
            RateLimitingBehavior = behavior
        }).Algo;

    private static OkxAlgoCancelOrderRequest Order(string id) => new() { InstrumentId = "BTC-USDT", AlgoOrderId = id };

    [Fact]
    public async Task OneShotBatch_KeepsBothTargetsThroughSigning()
    {
        using var server = new LocalOkxRestServer(new()
        {
            [Route] = """{"code":"0","data":[{"algoId":"11","sCode":"0"},{"algoId":"22","sCode":"0"}]}"""
        });
        var queue = new Queue<OkxAlgoCancelOrderRequest>([Order("11"), new() { InstrumentId = "ETH-USDT", AlgoClientOrderId = "client22" }]);
        IEnumerable<OkxAlgoCancelOrderRequest> Drain()
        {
            while (queue.TryDequeue(out var item)) yield return item;
        }

        var result = await Client(server).CancelOrdersAsync(Drain());
        var request = Assert.Single(server.Requests);
        Assert.Equal("POST", request.Method);
        Assert.Equal(Path, request.Path);
        Assert.Empty(request.Query);
        var body = JArray.Parse(request.Body);
        Assert.Equal(2, body.Count);
        Assert.True(JToken.DeepEquals(JObject.Parse("""{"instId":"BTC-USDT","algoId":"11"}"""), body[0]));
        Assert.True(JToken.DeepEquals(JObject.Parse("""{"instId":"ETH-USDT","algoClOrdId":"client22"}"""), body[1]));
        var payload = request.Headers["OK-ACCESS-TIMESTAMP"] + request.Method + request.Path + request.Body;
        var signature = HMACSHA256.HashData("secret"u8, Encoding.UTF8.GetBytes(payload));
        Assert.Equal(Convert.ToBase64String(signature), request.Headers["OK-ACCESS-SIGN"]);
        Assert.True(result.Success, result.Error?.Message);
    }

    [Fact]
    public async Task ReusedInputRow_IsCapturedAtEachYield()
    {
        using var server = new LocalOkxRestServer(new()
        {
            [Route] = """{"code":"0","data":[{"algoId":"22","sCode":"0"},{"algoId":"11","sCode":"0"}]}"""
        });
        var count = 0;
        IEnumerable<OkxAlgoCancelOrderRequest> Source()
        {
            Assert.Equal(1, ++count);
            var row = Order("11");
            row.AlgoClientOrderId = "original";
            yield return row;
            row.AlgoOrderId = "22";
            row.AlgoClientOrderId = null;
            yield return row;
        }
        var result = await Client(server).CancelOrdersAsync(Source());
        var body = JArray.Parse(Assert.Single(server.Requests).Body);
        Assert.Equal("11", (string?)body[0]["algoId"]);
        Assert.Equal("original", (string?)body[0]["algoClOrdId"]);
        Assert.Equal("22", (string?)body[1]["algoId"]);
        Assert.Null(body[1]["algoClOrdId"]);
        Assert.True(result.Success);
    }

    [Fact]
    public async Task InvalidBatches_SendNothing()
    {
        using var server = new LocalOkxRestServer(new());
        var client = Client(server);
        await Assert.ThrowsAsync<ArgumentNullException>(() => client.CancelOrdersAsync(null!));
        await Assert.ThrowsAsync<ArgumentException>(() => client.CancelOrdersAsync([]));
        await Assert.ThrowsAsync<ArgumentException>(() => client.CancelOrdersAsync([Order("11"), null!]));
        await Assert.ThrowsAsync<ArgumentException>(() => client.CancelOrdersAsync(Enumerable.Repeat(Order("11"), 11)));
        await Assert.ThrowsAsync<ArgumentException>(() => client.CancelOrderAsync(11, " "));
        await Assert.ThrowsAsync<ArgumentException>(() => client.CancelOrdersAsync([new() { InstrumentId = "BTC-USDT" }]));
        await Assert.ThrowsAsync<ArgumentException>(() => client.CancelOrdersAsync([Order(" ") with { AlgoClientOrderId = " " }]));
        await Assert.ThrowsAsync<ArgumentException>(() => client.CancelOrdersAsync([Order(" ") with { AlgoClientOrderId = "client" }]));
        await Assert.ThrowsAsync<ArgumentException>(() => client.CancelOrdersAsync([Order("11") with { AlgoClientOrderId = "" }]));
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task PreCanceledAndThrowingSources_DoNotSendPartialBatches()
    {
        using var server = new LocalOkxRestServer(new());
        var client = Client(server);
        IEnumerable<OkxAlgoCancelOrderRequest> Boom()
        {
            yield return Order("11");
            throw new InvalidOperationException();
        }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.CancelOrdersAsync(Boom(), new CancellationToken(true)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.CancelOrdersAsync(Boom()));
        Assert.Empty(server.Requests);
    }

    [Theory]
    [InlineData("""{"code":"0"}""")]
    [InlineData("""{"code":"0","data":null}""")]
    [InlineData("""{"code":"0","data":[]}""")]
    [InlineData("""{"code":"0","data":[null]}""")]
    [InlineData("""{"code":"0","data":[{"algoId":"11"}]}""")]
    [InlineData("""{"code":"0","data":[{"algoId":"11","sCode":"00"}]}""")]
    [InlineData("""{"code":"0","data":[{"algoId":"11","sCode":false}]}""")]
    [InlineData("""{"code":"0","data":[{"algoId":false,"sCode":"0"}]}""")]
    [InlineData("""{"code":"0","data":[{"algoId":"","sCode":"0"}]}""")]
    [InlineData("""{"code":"0","data":[{"sCode":"0"}]}""")]
    [InlineData("""{"code":"0","data":[{"algoId":"12","sCode":"0"}]}""")]
    [InlineData("""{"code":"0","data":[{"algoId":"11","sCode":"0"},{"algoId":"12","sCode":"0"}]}""")]
    public async Task UnconfirmedSingle_FailsWithoutReplay(string json)
    {
        using var server = new LocalOkxRestServer(new() { [Route] = json });
        var result = await Client(server, raw: true).CancelOrderAsync(11, "BTC-USDT");
        var body = JArray.Parse(Assert.Single(server.Requests).Body);
        Assert.Equal("11", (string?)Assert.Single(body)["algoId"]);
        Assert.False(result.Success);
        Assert.Equal(json, result.Raw);
    }

    [Theory]
    [InlineData("0", "")]
    [InlineData("0", ",null")]
    [InlineData("0", """,{"sCode":"0"}""")]
    [InlineData("0", """,{"sCode":"0","algoId":"22","sMsg":{}}""")]
    [InlineData("0", """,{"sCode":"0","algoId":"11"}""", 2)]
    [InlineData("0", """,{"sCode":"0","algoId":"33"}""", 2)]
    [InlineData("2", ",{}")]
    [InlineData("false", ",null")]
    public async Task UncertainBatch_PreservesReadableRows(string code, string tail, int count = 1)
    {
        var json = $$"""{"code":{{code}},"data":[{"sCode":"0","algoId":"11"}{{tail}}]}""";
        using var server = new LocalOkxRestServer(new() { [Route] = json });
        var result = await Client(server).CancelOrdersAsync([Order("11"), Order("22")]);
        Assert.Single(server.Requests);
        Assert.False(result.Success);
        Assert.Equal(code == "2" ? 2 : (int?)null, result.Error?.Code);
        Assert.True(string.IsNullOrEmpty(result.Raw));
        Assert.Equal(count, result.Data.Count);
        Assert.Equal("11", result.Data[0].AlgoOrderId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task MixedBatch_PreservesBothOutcomesAndDeprecatedFields(int code)
    {
        var json = $$"""{"code":"{{code}}","data":[{"algoId":"","sCode":"51400","sMsg":"not found"},{"algoId":"11","sCode":"0","algoClOrdId":"client11","clOrdId":"legacy","tag":"tag"}]}""";
        using var server = new LocalOkxRestServer(new() { [Route] = json });
        var result = await Client(server).CancelOrdersAsync([Order("11"), Order("22")]);
        Assert.Single(server.Requests);
        Assert.Equal(code == 0, result.Success);
        Assert.Equal(code == 0 ? null : (int?)code, result.Error?.Code);
        Assert.Equal("51400", result.Data[0].ErrorCode);
        Assert.Equal("not found", result.Data[0].ErrorMessage);
        Assert.Equal("client11", result.Data[1].ClientAlgoOrderId);
        Assert.Equal("legacy", result.Data[1].ClientOrderId);
        Assert.Equal("tag", result.Data[1].Tag);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task SingleRejection_PreservesNumericErrorAndItem(int code)
    {
        var json = $$"""{"code":"{{code}}","data":[{"algoId":"","sCode":"51400","sMsg":"not found"}]}""";
        using var server = new LocalOkxRestServer(new() { [Route] = json });
        var result = await Client(server).CancelOrderAsync(11, "BTC-USDT");
        Assert.Single(server.Requests);
        Assert.False(result.Success);
        Assert.Equal(51400, result.Error?.Code);
        Assert.Equal("not found", Assert.Single(result.Data).ErrorMessage);
    }

    [Theory]
    [InlineData("BTC-USDT", "BTC-USDT", "ETH-USDT")]
    [InlineData("BTC-USD-270326-60000-C", "BTC-USD-270625-80000-P", "BTC-USD_UM-270326-60000-C")]
    [InlineData("ETH-USD_UM-270326-3000-P", "ETH-USD_UM-270625-4500-C", "ETH-USD-270326-3000-P")]
    public async Task RateLimit_CountsEachOrderByInstrumentOrOptionFamily(string first, string same, string other)
    {
        var json = new JObject
        {
            ["code"] = "0",
            ["data"] = new JArray(Enumerable.Range(1, 10).Select(i => new { algoId = i.ToString(), sCode = "0" })
                .Select(item => JObject.FromObject(item)))
        }.ToString();
        using var server = new LocalOkxRestServer(new() { [Route] = json });
        var client = Client(server);
        var ten = Enumerable.Range(1, 10).Select(i => Order(i.ToString()) with { InstrumentId = first }).ToList();
        Assert.True((await client.CancelOrdersAsync(ten)).Success);
        Assert.True((await client.CancelOrdersAsync(ten)).Success);
        Assert.IsType<ClientRateLimitError>((await client.CancelOrderAsync(11, same)).Error);
        var independent = ten.Select(row => row with { InstrumentId = other }).ToList();
        var mixed = independent.Take(9).Append(Order("10") with { InstrumentId = same });
        Assert.IsType<ClientRateLimitError>((await client.CancelOrdersAsync(mixed)).Error);
        Assert.True((await client.CancelOrdersAsync(independent)).Success);
        Assert.True((await client.CancelOrdersAsync(independent)).Success);
        Assert.Equal(4, server.Requests.Count);
    }

    [Fact]
    public async Task RateLimit_CanceledWaitDoesNotSubmit()
    {
        using var server = new LocalOkxRestServer(new() { [Route] = """{"code":"50011","msg":"limited"}""" });
        var client = Client(server, behavior: RateLimitingBehavior.Wait);
        var ten = Enumerable.Range(1, 10).Select(i => Order(i.ToString()));
        Assert.Equal(50011, (await client.CancelOrdersAsync(ten)).Error?.Code);
        Assert.Equal(50011, (await client.CancelOrdersAsync(ten)).Error?.Code);
        using var ct = new CancellationTokenSource();
        var waiting = client.CancelOrderAsync(11, "BTC-USDT", ct.Token);
        ct.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        Assert.Equal(2, server.Requests.Count);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("2")]
    public async Task RejectionWithoutId_SurvivesMalformedSibling(string code)
    {
        var json = $$"""{"code":"{{code}}","data":[{"sCode":"51400","sMsg":"not found"},null]}""";
        using var server = new LocalOkxRestServer(new() { [Route] = json });
        var result = await Client(server).CancelOrdersAsync([Order("11"), Order("22")]);
        Assert.Single(server.Requests);
        Assert.False(result.Success);
        Assert.Equal("51400", Assert.Single(result.Data).ErrorCode);
    }

    [Fact]
    public async Task UnexpectedExtraRows_AreAvailableForReconciliation()
    {
        using var server = new LocalOkxRestServer(new()
        {
            [Route] = """{"code":"0","data":[{"algoId":"11","sCode":"0"},{"algoId":"12","sCode":"0"}]}"""
        });
        var result = await Client(server).CancelOrderAsync(11, "BTC-USDT");
        Assert.Single(server.Requests);
        Assert.False(result.Success);
        Assert.Equal(new[] { "11", "12" }, result.Data.Select(item => item.AlgoOrderId));
    }

    [Fact]
    public async Task Cancellation_DoesNotChangeConcurrentQueryErrors()
    {
        const string json = """{"code":"0","data":[{"algoId":"11","sCode":"51400","sMsg":"not found"},null]}""";
        using var server = new LocalOkxRestServer(new()
        {
            [Route] = json,
            ["GET /api/v5/trade/order-algo"] = json
        });
        var client = Client(server);
        var cancel = client.CancelOrderAsync(11, "BTC-USDT");
        var query = await client.GetOrderAsync(11);
        Assert.False((await cancel).Success);
        Assert.False(query.Success);
        Assert.Equal(51400, query.Error?.Code);
        Assert.Null(query.Data);
        Assert.Equal(2, server.Requests.Count);
    }
}
