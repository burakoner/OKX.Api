using System.Net;
using ApiSharp.Models;
using OKX.Api.Account;
using OKX.Api.Tests.TestInfrastructure;

namespace OKX.Api.Tests.Contracts;

public class RestErrorPrivacyTests
{
    private const string Config = "GET /api/v5/account/config";
    private const string Marker = "private-response-marker";

    private static OkxRestApiClient Client(LocalOkxRestServer server, bool raw = false) =>
        new(new OkxRestApiOptions(new OkxApiCredentials("key", "secret", "pass"))
        {
            BaseAddress = server.BaseAddress, AutoTimestamp = false, RawResponse = raw
        });

    private static void CheckError<T>(RestCallResult<T> result, string expectedRaw, HttpStatusCode status)
    {
        Assert.False(result.Success);
        Assert.Equal(status, result.Response?.StatusCode);
        Assert.NotNull(result.Error);
        Assert.DoesNotContain(Marker, result.Error.Message);
        Assert.DoesNotContain(Marker, result.Error.ToString());
        Assert.Null(result.Error.Data);
        Assert.Equal(expectedRaw, result.Raw);
    }

    [Theory]
    [InlineData(200, false)]
    [InlineData(200, true)]
    [InlineData(429, false)]
    [InlineData(429, true)]
    public async Task EmptyServerMessage_NeverUsesTheBody(int status, bool raw)
    {
        const string body = """{"code":"50011","msg":"","data":[{"uid":"private-response-marker"}]}""";
        using var server = new LocalOkxRestServer(new() { [Config] = body }, (HttpStatusCode)status);
        var result = await Client(server, raw).Account.GetConfigurationAsync();

        Assert.Single(server.Requests);
        CheckError(result, raw ? body : "", (HttpStatusCode)status);
        Assert.IsType<ServerError>(result.Error);
        Assert.Equal(50011, result.Error.Code);
        Assert.Equal("OKX error 50011", result.Error.Message);
    }

    [Theory]
    [InlineData(200, false)]
    [InlineData(200, true)]
    [InlineData(502, false)]
    [InlineData(502, true)]
    public async Task NonJsonBody_StaysOutOfDiagnostics(int status, bool raw)
    {
        const string body = "<html>private-response-marker</html>";
        using var server = new LocalOkxRestServer(new() { [Config] = body }, (HttpStatusCode)status);
        var result = await Client(server, raw).Account.GetConfigurationAsync();
        Assert.Single(server.Requests);
        CheckError(result, raw ? body : "", (HttpStatusCode)status);
        if (status == 200) Assert.IsType<DeserializeError>(result.Error);
        else Assert.Equal(status, Assert.IsType<ServerError>(result.Error).Code);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ModelMismatch_DoesNotExposeTokenOrParserMessage(bool raw)
    {
        const string body = """{"code":"0","data":{"uid":"private-response-marker"}}""";
        using var server = new LocalOkxRestServer(new() { [Config] = body });
        var result = await Client(server, raw).Account.GetConfigurationAsync();
        Assert.Single(server.Requests);
        CheckError(result, raw ? body : "", HttpStatusCode.OK);
        Assert.IsType<DeserializeError>(result.Error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ItemRejection_PreservesSubCodeWithoutFallingBackToRaw(bool raw)
    {
        const string body = """{"code":"1","msg":"","data":[{"sCode":"51400","sMsg":"","subCode":"detail","clOrdId":"private-response-marker"}]}""";
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/sprd/cancel-order"] = body });
        var result = await Client(server, raw).Spread.CancelOrderAsync(42);
        Assert.Single(server.Requests);
        Assert.False(result.Success);
        Assert.Equal(51400, result.Error?.Code);
        Assert.Equal("OKX error 51400 (subCode: detail)", result.Error?.Message);
        Assert.Equal("detail", result.Error?.Data);
        Assert.Equal(Marker, result.Data.ClientOrderId);
        Assert.Equal(raw ? body : "", result.Raw);
    }

    [Theory]
    [InlineData("""{"trace":"private-response-marker"}""")]
    [InlineData("""["private-response-marker"]""")]
    public async Task NestedSubCode_IsNotCopiedIntoErrorFields(string subCode)
    {
        var body = $$$"""{"code":"0","data":{"sCode":"51400","sMsg":"rejected","subCode":{{{subCode}}}}}""";
        using var server = new LocalOkxRestServer(new() { [Config] = body });
        var result = await Client(server).Account.GetConfigurationAsync();
        CheckError(result, "", HttpStatusCode.OK);
        Assert.Equal(51400, result.Error?.Code);
        Assert.Equal("rejected", result.Error?.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HttpFailure_RespectsRawPolicyAcrossClientsAndKeepsActualServerError(bool raw)
    {
        const string body = """{"code":"50030","msg":"rejected","data":[{"id":"private-response-marker"}]}""";
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/public/time"] = body,
            ["GET /api/v5/asset/travel-rule/get-locked"] = body,
            ["POST /api/v5/trade/cancel-order"] = body,
            ["POST /api/v5/trade/cancel-algos"] = body,
            ["GET /api/v5/users/glp-c/enroll/stats"] = body
        }, HttpStatusCode.Forbidden);
        var client = Client(server, raw);
        void Verify<T>(RestCallResult<T> result)
        {
            CheckError(result, raw ? body : "", HttpStatusCode.Forbidden);
            Assert.Equal(50030, result.Error?.Code);
            Assert.Equal("rejected", result.Error?.Message);
            Assert.NotNull(result.Request);
        }
        Verify(await client.Public.GetServerTimeAsync());
        Verify(await client.Funding.GetLockedTravelRuleDepositsAsync());
        Verify(await client.Trade.CancelOrderAsync("BTC-USDT", 42));
        Verify(await client.Algo.CancelOrderAsync(42, "BTC-USDT"));
        Verify(await client.Account.GetGlpCEnrollmentStatisticsAsync("SPOT"));
        Assert.Equal(5, server.Requests.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PartialTradeFailure_PreservesBothItemsWithoutRepeatingOrder(bool raw)
    {
        const string body = """{"code":"2","msg":"","data":[{"ordId":"21","sCode":"0","clOrdId":"private-response-marker"},{"ordId":"22","sCode":"51400","sMsg":"not found"}]}""";
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/cancel-batch-orders"] = body });
#pragma warning disable CS0618 // REST requires instId.
        var result = await Client(server, raw).Trade.CancelOrdersAsync([
            new() { InstrumentId = "BTC-USDT", OrderId = 21 },
            new() { InstrumentId = "BTC-USDT", OrderId = 22 }]);
#pragma warning restore CS0618
        Assert.Single(server.Requests);
        CheckError(result, raw ? body : "", HttpStatusCode.OK);
        Assert.Equal(2, result.Error?.Code);
        Assert.Equal(2, result.Data.Count);
        Assert.Equal(Marker, result.Data[0].ClientOrderId);
        Assert.Equal("51400", result.Data[1].ErrorCode);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(503)]
    public async Task TimeSyncFailure_DoesNotExposeBodyOrSendSignedRequest(int status)
    {
        const string body = "<html>private-response-marker</html>";
        using var server = new LocalOkxRestServer(new() { ["GET /api/v5/public/time"] = body }, (HttpStatusCode)status);
        var client = new OkxRestApiClient(new OkxRestApiOptions(new OkxApiCredentials("key", "secret", "pass"))
        {
            BaseAddress = server.BaseAddress
        });
        var result = await client.Account.GetConfigurationAsync();
        Assert.Equal("/api/v5/public/time", Assert.Single(server.Requests).Path);
        Assert.False(result.Success);
        Assert.True(string.IsNullOrEmpty(result.Raw));
        Assert.NotNull(result.Error);
        Assert.Null(result.Error.Data);
        Assert.DoesNotContain(Marker, result.Error.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DatalessResult_DoesNotLeakMalformedJsonThroughError(bool raw)
    {
        const string body = """{"code":"0","private-response-marker":""";
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/account/activate-feature"] = body });
        var result = await Client(server, raw).Account.ActivateFeatureAsync(OkxAccountFeature.UsdcOrderBookTrading);
        Assert.Single(server.Requests);
        Assert.False(result.Success);
        Assert.IsType<DeserializeError>(result.Error);
        Assert.DoesNotContain(Marker, result.Error.ToString());
        Assert.Null(result.Error.Data);
    }

    [Theory]
    [InlineData("")]
    [InlineData("""{"code":"0","msg":"","data":[{"uid":"private-response-marker"}]}""")]
    [InlineData("""{"code":false,"msg":"private-response-marker"}""")]
    [InlineData("""{"error":"private-response-marker"}""")]
    public async Task HttpFailure_NeverReportsSuccessOrEchoesInvalidEnvelope(string body)
    {
        using var server = new LocalOkxRestServer(new() { [Config] = body }, HttpStatusCode.BadGateway);
        var result = await Client(server).Account.GetConfigurationAsync();
        CheckError(result, "", HttpStatusCode.BadGateway);
        Assert.Equal(502, result.Error?.Code);
        Assert.False(string.IsNullOrWhiteSpace(result.Error?.Message));
        Assert.NotEqual("OKX error 0", result.Error?.Message);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(403)]
    public async Task InvalidMessage_UsesOnlyTheRealOkxCode(int status)
    {
        const string body = """{"code":"50030","msg":{"value":"private-response-marker"},"data":[]}""";
        using var server = new LocalOkxRestServer(new() { [Config] = body }, (HttpStatusCode)status);
        var result = await Client(server).Account.GetConfigurationAsync();
        CheckError(result, "", (HttpStatusCode)status);
        Assert.Equal(50030, result.Error?.Code);
        Assert.Equal("OKX error 50030", result.Error?.Message);
    }
}
