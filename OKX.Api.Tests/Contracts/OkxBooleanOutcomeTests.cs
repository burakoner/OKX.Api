using ApiSharp.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OKX.Api.Account;
using OKX.Api.Base;
using OKX.Api.Block;
using OKX.Api.Common;
using OKX.Api.Tests.TestInfrastructure;
using OKX.Api.Trade;

namespace OKX.Api.Tests.Contracts;

public class OkxBooleanOutcomeTests
{
    private static OkxRestApiClient Client(LocalOkxRestServer server) =>
        new(new OkxRestApiOptions(new OkxApiCredentials("key", "secret", "pass"))
        {
            BaseAddress = server.BaseAddress, AutoTimestamp = false, RawResponse = true
        });

    private sealed class Socket(JObject reply) : OkxWebSocketApiClient
    {
        internal JObject? Command { get; private set; }

        internal override Task<CallResult<T>> RootQueryAsync<T>(OkxSocketEndpoint endpoint, object request, bool authenticated)
        {
            Assert.Null(Command);
            Command = JObject.FromObject(request, JsonSerializer.Create(SerializerOptions.WithConverters));
            reply["id"] = Command["id"];
            reply["op"] = Command["op"];
            Assert.True(HandleQueryResponse<T>(null!, request, reply, out var result));
            return Task.FromResult(result!);
        }
    }

    [Theory]
    [InlineData(200)]
    [InlineData(403)]
    public async Task NumericServerError_SurvivesMalformedMessage(int status)
    {
        const string json = """{"code":"50030","msg":{},"data":[{"result":true}]}""";
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/account/mmp-reset"] = json
        }, (System.Net.HttpStatusCode)status);
        var result = await Client(server).Account.ResetMmpAsync("BTC-USD");
        Assert.False(result.Success);
        Assert.Equal(50030, result.Error?.Code);
        Assert.Null(result.Data);
        Assert.Equal(json, result.Raw);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("""{"data":[]}""")]
    [InlineData("""{"code":null,"data":[]}""")]
    [InlineData("""{"code":false,"data":[]}""")]
    [InlineData("""{"code":"00","data":[]}""")]
    [InlineData("""{"code":" 0","data":[]}""")]
    [InlineData("""{"code":0.1,"data":[]}""")]
    [InlineData("""{"code":{},"data":[]}""")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("[{}]")]
    public async Task InvalidEnvelope_DoesNotConfirmEmptySuccessOrQueries(string json)
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/account/activate-feature"] = json,
            ["GET /api/v5/asset/currencies"] = json,
            ["POST /api/v5/finance/staking-defi/eth/purchase"] = json
        });
        var client = Client(server);
        var activation = await client.Account.ActivateFeatureAsync(OkxAccountFeature.UsdcOrderBookTrading);
        var query = await client.Funding.GetCurrenciesAsync();
        var purchase = await client.Financial.EthStaking.PurchaseAsync(1m);
        Assert.False(activation.Success);
        Assert.False(query.Success);
        Assert.False(purchase.Success);
        Assert.Null(purchase.Data);
        Assert.Equal(json, purchase.Raw);
        Assert.Equal(3, server.Requests.Count);
    }

    [Theory]
    [InlineData("""{"code":"0","data":[]}""")]
    [InlineData("""{"code":0,"data":[]}""")]
    public async Task ExplicitZero_AcceptsDocumentedEmptySuccess(string json)
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/finance/staking-defi/eth/purchase"] = json,
            ["GET /api/v5/asset/currencies"] = json
        });
        var client = Client(server);
        Assert.True((await client.Financial.EthStaking.PurchaseAsync(1m)).Data);
        var result = await client.Funding.GetCurrenciesAsync();
        Assert.True(result.Success);
        Assert.Empty(result.Data);
    }

    [Theory]
    [InlineData("""{"data":[{"result":true}]}""")]
    [InlineData("""{"code":null,"data":[{"result":true}]}""")]
    [InlineData("""{"code":false,"data":[{"result":true}]}""")]
    [InlineData("""{"code":"0","data":[]}""")]
    [InlineData("""{"code":"0","data":[null]}""")]
    [InlineData("""{"code":"0","data":[{}]}""")]
    [InlineData("""{"code":"0","data":[{"result":1}]}""")]
    [InlineData("""{"code":"0","data":[{"result":"true"}]}""")]
    [InlineData("""{"code":"0","data":[{"result":null}]}""")]
    [InlineData("""{"code":"0","data":[{"result":true},{"result":true}]}""")]
    [InlineData("""{"code":"0","data":[{"result":false}]}""")]
    [InlineData("""{"code":"58388","msg":"rejected","data":[{"result":true}]}""")]
    public async Task TravelRule_RequiresExplicitZeroAndOneTrueBoolean(string json)
    {
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/asset/travel-rule/unlock"] = json });
        var result = await Client(server).Funding.UnlockTravelRuleDepositAsync("42", new()
        {
            PersonType = "2", WalletType = "private", OriginatorCompanyName = "Example"
        });
        Assert.False(result.Success);
        Assert.Null(result.Data);
        Assert.Equal(json, result.Raw);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("""{"data":[{"isInvitedByMe":true}]}""")]
    [InlineData("""{"code":"0","data":[{"isInvitedByMe":0}]}""")]
    [InlineData("""{"code":"0","data":[{"isInvitedByMe":"false"}]}""")]
    [InlineData("""{"code":"0","data":[{"isInvitedByMe":true},{"isInvitedByMe":false}]}""")]
    public async Task Invitee_MalformedAnswersAreNotRelationships(string json)
    {
        using var server = new LocalOkxRestServer(new() { ["GET /api/v5/affiliate/invitee/relation"] = json });
        var result = await Client(server).Affiliate.GetInviteeRelationAsync("123");
        Assert.False(result.Success);
        Assert.Null(result.Data);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("""{"data":[{"result":true}]}""")]
    [InlineData("""{"code":false,"data":[{"result":true}]}""")]
    [InlineData("""{"data":[{"sCode":"0","result":true}]}""")]
    [InlineData("""{"code":false,"data":[{"sCode":"0","result":true}]}""")]
    [InlineData("""{"code":"00","data":[{"sCode":"0","result":true}]}""")]
    [InlineData("""{"code":"0"}""")]
    [InlineData("""{"code":"0","data":[]}""")]
    [InlineData("""{"code":"0","data":[null]}""")]
    [InlineData("""{"code":"0","data":[{}]}""")]
    [InlineData("""{"code":"0","data":[{"result":2}]}""")]
    [InlineData("""{"code":"0","data":[{"result":"true"}]}""")]
    [InlineData("""{"code":"0","data":[{"result":true},{"result":false}]}""")]
    [InlineData("""{"code":"0","data":[{"result":false}]}""", false)]
    [InlineData("""{"code":"0","data":[{"result":true}]}""", true)]
    [InlineData("""{"code":"60013","msg":"Invalid args","data":[]}""", null, 60013)]
    public async Task MassCancel_RequiresConfirmationAndKeepsNegativeResults(string json, bool? expected = null, int? error = null)
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/trade/mass-cancel"] = json,
            ["POST /api/v5/sprd/mass-cancel"] = json
        });
        var client = Client(server);
        var trade = await client.Trade.MassCancelAsync(OkxInstrumentType.Option, "BTC-USD");
        var spread = await client.Spread.CancelOrdersAsync();
        using var first = new Socket(JObject.Parse(json));
        using var second = new Socket(JObject.Parse(json));
        var wsTrade = await first.Trade.MassCancelAsync(new() { InstrumentType = OkxInstrumentType.Option, InstrumentFamily = "BTC-USD" });
        var wsSpread = await second.Spread.CancelOrdersAsync();
        foreach (var result in new CallResult[] { trade, spread, wsTrade, wsSpread })
        {
            Assert.Equal(expected == true, result.Success);
            Assert.Equal(error, result.Error?.Code);
        }
        Assert.Equal(json, trade.Raw);
        Assert.Equal(json, spread.Raw);
        Assert.Equal("mass-cancel", (string?)JObject.Parse(wsTrade.Raw!)["op"]);
        Assert.Equal("sprd-mass-cancel", (string?)JObject.Parse(wsSpread.Raw!)["op"]);
        Assert.Equal(expected, trade.Data);
        Assert.Equal(expected, spread.Data);
        Assert.Equal(expected, wsTrade.Data?.Result);
        Assert.Equal(expected, wsSpread.Data?.Result);
        Assert.Equal(2, server.Requests.Count);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(0, "0")]
    [InlineData(10000, "10000")]
    public async Task MassCancel_UsesTheSameOptionalStringInterval(int? interval, string? expected)
    {
        const string json = """{"code":"0","data":[{"result":true}]}""";
        using var server = new LocalOkxRestServer(new() { ["POST /api/v5/trade/mass-cancel"] = json });
        using var socket = new Socket(JObject.Parse(json));
        var result = await Client(server).Trade.MassCancelAsync(OkxInstrumentType.Option, "BTC-USD", interval);
        var reply = await socket.Trade.MassCancelAsync(new()
        {
            InstrumentType = OkxInstrumentType.Option, InstrumentFamily = "BTC-USD", LockInterval = interval
        });

        Assert.True(result.Success);
        Assert.True(reply.Success);
        var body = JObject.Parse(Assert.Single(server.Requests).Body);
        foreach (var args in new JToken[] { body, socket.Command!["args"]![0]! })
        {
            Assert.Equal("OPTION", (string?)args["instType"]);
            Assert.Equal("BTC-USD", (string?)args["instFamily"]);
            Assert.Equal(expected, (string?)args["lockInterval"]);
            Assert.Equal(expected is null ? null : (JTokenType?)JTokenType.String, args["lockInterval"]?.Type);
        }
    }

    [Theory]
    [InlineData(OkxInstrumentType.Option, "BTC-USD", -1)]
    [InlineData(OkxInstrumentType.Option, "BTC-USD", 10001)]
    [InlineData(OkxInstrumentType.Option, " ", 0)]
    [InlineData(OkxInstrumentType.Spot, "BTC-USD", 1)]
    public async Task InvalidMassCancel_IsNotSent(OkxInstrumentType type, string family, int interval)
    {
        using var server = new LocalOkxRestServer(new());
        using var socket = new Socket(new());
        await Assert.ThrowsAnyAsync<ArgumentException>(() => Client(server).Trade.MassCancelAsync(type, family, interval));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => socket.Trade.MassCancelAsync(new()
        {
            InstrumentType = type, InstrumentFamily = family, LockInterval = interval
        }));
        Assert.Empty(server.Requests);
        Assert.Null(socket.Command);
    }

    [Theory]
    [InlineData(true, "true", true)]
    [InlineData(false, "false", false)]
    [InlineData(false, "true", true)]
    [InlineData(true, "false", false)]
    [InlineData(false, "0", null)]
    [InlineData(true, "\"true\"", null)]
    [InlineData(false, "null", null)]
    public async Task AutoSettings_RequireTheRequestedState(bool requested, string value, bool? actual)
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/account/set-auto-loan"] = """{"code":"0","data":[{"autoLoan":VALUE}]}""".Replace("VALUE", value),
            ["POST /api/v5/account/set-auto-repay"] = """{"code":"0","data":[{"autoRepay":VALUE}]}""".Replace("VALUE", value)
        });
        var client = Client(server);
        var loan = await client.Account.SetAutoLoanAsync(requested);
        var repay = await client.Account.SetAutoRepayAsync(requested);
        Assert.Equal(requested == actual, loan.Success);
        Assert.Equal(loan.Success, repay.Success);
        Assert.Equal(actual, loan.Data);
        Assert.Equal(actual, repay.Data);
        Assert.Equal(2, server.Requests.Count);
    }

    [Theory]
    [InlineData("""{"code":"0","data":{"hasNextPage":false,"rows":[]}}""", true)]
    [InlineData("""{"code":"0","data":{"hasNextPage":"false","rows":[]}}""", false)]
    [InlineData("""{"code":"0","data":{"hasNextPage":0,"rows":[]}}""", false)]
    [InlineData("""{"code":"0","data":{"rows":[]}}""", false)]
    [InlineData("""{"code":"0","data":null}""", false)]
    [InlineData("""{"data":{"hasNextPage":true}}""", false)]
    public async Task GlpCPage_MissingOrCoercedFlagIsNotTheLastPage(string json, bool success)
    {
        using var server = new LocalOkxRestServer(new() { ["GET /api/v5/users/glp-c/instruments"] = json });
        var result = await Client(server).Account.GetGlpCEligibleInstrumentsAsync("SPOT", 1, 20, 1);
        Assert.Equal(success, result.Success);
        if (success) Assert.False(result.Data.HasNextPage);
        else Assert.Null(result.Data);
    }

    [Fact]
    public async Task QuoteSettings_KeepSingleUseProductsThroughSigning()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/rfq/maker-instrument-settings"] = """{"code":"0","data":[{"result":true}]}"""
        });
        var products = new Queue<OkxBlockQuoteProductRequest>();
        products.Enqueue(new() { InstrumentType = OkxInstrumentType.Spot, Data = [new() { InstrumentId = "BTC-USDT" }] });
        IEnumerable<OkxBlockQuoteProductRequest> Drain()
        {
            while (products.TryDequeue(out var product)) yield return product;
        }
        var result = await Client(server).Block.SetQuoteProductsAsync(Drain());
        Assert.True(result.Success);
        var sent = Assert.Single(server.Requests);
        var item = Assert.Single(JArray.Parse(sent.Body));
        Assert.Equal("BTC-USDT", (string?)item["data"]![0]!["instId"]);
        Assert.Equal(sent.Body, result.Request?.Body);
    }

    [Fact]
    public async Task InvalidSettings_AreNotSent()
    {
        using var server = new LocalOkxRestServer(new());
        var client = Client(server);
        await Assert.ThrowsAsync<ArgumentException>(() => client.CopyTrading.AmendProfitSharingRatioAsync(0.1m, OkxInstrumentType.Spot));
        await Assert.ThrowsAsync<ArgumentException>(() => client.Account.ResetMmpAsync(" "));
        Assert.Empty(server.Requests);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    [InlineData("1", null)]
    public async Task SettingsCommands_RequireAffirmativeConfirmation(string value, bool? expected)
    {
        var json = """{"code":"0","data":[{"result":VALUE}]}""".Replace("VALUE", value);
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/rfq/maker-instrument-settings"] = json,
            ["POST /api/v5/copytrading/amend-profit-sharing-ratio"] = json,
            ["POST /api/v5/account/mmp-reset"] = json
        });
        var client = Client(server);
        var block = await client.Block.SetQuoteProductsAsync([new() { InstrumentType = OkxInstrumentType.Spot, IncludeAll = true }]);
        var copy = await client.CopyTrading.AmendProfitSharingRatioAsync(0.1m);
        var reset = await client.Account.ResetMmpAsync("BTC-USD");
        Assert.Equal(expected == true, block.Success);
        Assert.Equal(block.Success, copy.Success);
        Assert.Equal(block.Success, reset.Success);
        Assert.Equal(expected, block.Data);
        Assert.Equal(expected, copy.Data?.Result);
        Assert.Equal(expected, reset.Data);
        Assert.Equal(3, server.Requests.Count);
    }
}
