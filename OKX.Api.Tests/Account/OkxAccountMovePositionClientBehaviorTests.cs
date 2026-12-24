using System.Security.Cryptography;
using System.Text;
using ApiSharp.Models;
using ApiSharp.Throttling;
using Newtonsoft.Json.Linq;
using OKX.Api.Account;
using OKX.Api.Tests.TestInfrastructure;
using OKX.Api.Trade;

namespace OKX.Api.Tests.Account;

public class OkxAccountMovePositionClientBehaviorTests
{
    [Fact]
    public async Task MovePositionsAsync_SerializesCurrentContractAndParsesResponse()
    {
        using var server = CreateServer();
        var client = CreateClient(server);

        var request = CreateRequest();
        request.Legs.Single().To.Currency = null;
        var result = await client.Account.MovePositionsAsync(request);

        Assert.True(result.Success, result.Error?.ToString());
        Assert.Equal(123456789, result.Data!.BlockTradeId);
        Assert.Equal(OkxAccountMovePositionState.Filled, result.Data.State);
        Assert.Single(result.Data.Legs);

        var body = JObject.Parse(Assert.Single(server.Requests).Body);
        Assert.Equal("0", (string?)body["fromAcct"]);
        Assert.Equal("copydesk", (string?)body["toAcct"]);
        Assert.Equal("move15", (string?)body["clientId"]);
        Assert.Equal("987654321", (string?)body["legs"]![0]!["from"]!["posId"]);
        Assert.Equal("cross", (string?)body["legs"]![0]!["to"]!["tdMode"]);
        Assert.Null(body["legs"]![0]!["to"]!["ccy"]);
    }

    [Fact]
    public async Task MovePositionsAsync_RejectsSameAccountBeforeRequest()
    {
        using var server = CreateServer();
        var client = CreateClient(server);
        var request = CreateRequest();
        request.ToAccount = request.FromAccount;

        await Assert.ThrowsAsync<ArgumentException>(() => client.Account.MovePositionsAsync(request));

        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task MovePositionsAsync_RejectsMoreThanThirtyLegsBeforeRequest()
    {
        using var server = CreateServer();
        var client = CreateClient(server);
        var request = CreateRequest();
        request.Legs = Enumerable.Range(0, 31).Select(_ => CreateLeg()).ToList();

        await Assert.ThrowsAsync<ArgumentException>(() => client.Account.MovePositionsAsync(request));

        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task MovePositionsAsync_RejectsInvalidClientIdBeforeRequest()
    {
        using var server = CreateServer();
        var client = CreateClient(server);
        var request = CreateRequest();
        request.ClientOrderId = "move-15";

        await Assert.ThrowsAsync<ArgumentException>(() => client.Account.MovePositionsAsync(request));

        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task MovePositions_CapturesAccountsAndBothSidesBeforeIteratorAdvances()
    {
        using var server = CreateServer(reply =>
        {
            var leg = reply["data"]![0]!["legs"]![0]!;
            leg["from"]!["sz"] = "1";
            leg["to"]!["sz"] = "1";
        });
        var request = CreateRequest();
        var reads = 0;
        IEnumerable<OkxAccountMovePositionLegRequest> Source()
        {
            Assert.Equal(1, ++reads);
            var leg = CreateLeg();
            leg.From.Quantity = "1";
            yield return leg;
            leg.From.Quantity = "7";
            leg.From.Side = OkxTradeOrderSide.Buy;
            leg.To.PositionSide = OkxTradePositionSide.Short;
            leg.To.Currency = "BTC";
            request.FromAccount = "other";
            request.ToAccount = "wrong";
            request.ClientOrderId = "changed";
        }
        request.Legs = Source();
        var result = await CreateClient(server).Account.MovePositionsAsync(request);

        var wire = Assert.Single(server.Requests);
        var signed = wire.Headers["OK-ACCESS-TIMESTAMP"] + wire.Method + wire.Path + wire.Query + wire.Body;
        var signature = HMACSHA256.HashData("secret"u8, Encoding.UTF8.GetBytes(signed));
        Assert.Equal(Convert.ToBase64String(signature), wire.Headers["OK-ACCESS-SIGN"]);
        var body = JObject.Parse(wire.Body);
        var item = Assert.Single(body["legs"]!);
        Assert.Equal("1", (string?)item["from"]!["sz"]);
        Assert.Equal("sell", (string?)item["from"]!["side"]);
        Assert.Equal("net", (string?)item["to"]!["posSide"]);
        Assert.Equal("USDT", (string?)item["to"]!["ccy"]);
        Assert.Equal("0", (string?)body["fromAcct"]);
        Assert.Equal("copydesk", (string?)body["toAcct"]);
        Assert.Equal("move15", (string?)body["clientId"]);
        Assert.True(result.Success, result.Error?.Message);
    }

    [Fact]
    public async Task InvalidInputs_NeverReachTheServer()
    {
        using var server = CreateServer();
        var account = CreateClient(server).Account;
        Action<OkxAccountMovePositionLegRequest>[] changes =
        [
            leg => leg.From = null!,
            leg => leg.To = null!,
            leg => leg.From.Side = default,
            leg => leg.From.Side = (OkxTradeOrderSide)99,
            leg => leg.From.PositionId = " ",
            leg => leg.From.Quantity = null!,
            leg => leg.From.Quantity = "0.0",
            leg => leg.From.Quantity = "-1",
            leg => leg.From.Quantity = "1e5",
            leg => leg.From.Quantity = "1,5",
            leg => leg.To.TradeMode = OkxTradeMode.Cash,
            leg => leg.To.TradeMode = OkxTradeMode.SpotIsolated,
            leg => leg.To.PositionSide = (OkxTradePositionSide)99,
        ];
        foreach (var change in changes)
        {
            var request = CreateRequest();
            change(request.Legs.Single());
            await Assert.ThrowsAnyAsync<ArgumentException>(() => account.MovePositionsAsync(request));
        }
        await Assert.ThrowsAnyAsync<ArgumentException>(() => account.MovePositionsAsync(CreateRequest() with { ClientOrderId = "move15\n" }));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => account.MovePositionsAsync(CreateRequest() with { Legs = [null!] }));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => account.MovePositionsAsync(CreateRequest() with { Legs = [] }));
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task CancelledOrOversizedRequest_DoesNotDrainIterator()
    {
        using var server = CreateServer();
        var account = CreateClient(server).Account;
        var reads = 0;
        IEnumerable<OkxAccountMovePositionLegRequest> Source()
        {
            for (var i = 1; i <= 31; ++i)
            {
                reads++;
                yield return CreateLeg();
            }
            throw new InvalidOperationException("Read past the first excess leg.");
        }
        var request = CreateRequest() with { Legs = Source() };
        var cancelled = await account.MovePositionsAsync(request, new CancellationToken(true));
        Assert.IsType<CancellationRequestedError>(cancelled.Error);
        Assert.Equal(0, reads);
        await Assert.ThrowsAsync<ArgumentException>(() => account.MovePositionsAsync(request));
        Assert.Equal(31, reads);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task SecondMoveWithinOneSecond_IsLimitedLocally()
    {
        using var server = CreateServer();
        var account = CreateClient(server).Account;
        Assert.True((await account.MovePositionsAsync(CreateRequest())).Success);
        var second = await account.MovePositionsAsync(CreateRequest() with { ClientOrderId = "move16" });
        Assert.IsType<ClientRateLimitError>(second.Error);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("[null]")]
    [InlineData("[{}]")]
    [InlineData("[{},{}]")]
    public async Task MissingOrUnreadableOutcome_IsNeverSuccess(string data)
    {
        using var server = CreateServer(reply => reply["data"] = JToken.Parse(data));
        var result = await CreateClient(server).Account.MovePositionsAsync(CreateRequest());
        Assert.False(result.Success);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("clientId", "\"Move15\"")]
    [InlineData("fromAcct", "0")]
    [InlineData("toAcct", "\"other\"")]
    [InlineData("state", "\"failed\"")]
    [InlineData("state", "\"pending\"")]
    [InlineData("state", "2")]
    [InlineData("blockTdId", "\"\"")]
    [InlineData("ts", "\"0\"")]
    [InlineData("legs", "[]")]
    [InlineData("legs[0].from", "null")]
    [InlineData("legs[0].to", "null")]
    [InlineData("legs[0].from.posId", "\"123\"")]
    [InlineData("legs[0].from.posId", "987654321")]
    [InlineData("legs[0].from.side", "\"buy\"")]
    [InlineData("legs[0].from.sz", "\"2.00000000000000000000000000001\"")]
    [InlineData("legs[0].from.sCode", "false")]
    [InlineData("legs[0].to.sCode", "null")]
    [InlineData("legs[0].to.instId", "\"ETH-USDT-SWAP\"")]
    [InlineData("legs[0].to.side", "\"sell\"")]
    [InlineData("legs[0].to.sz", "\"1\"")]
    [InlineData("legs[0].to.px", "\"60000\"")]
    [InlineData("legs[0].to.posSide", "\"short\"")]
    [InlineData("legs[0].to.tdMode", "\"isolated\"")]
    [InlineData("legs[0].to.ccy", "\"BTC\"")]
    public async Task FilledMove_RequiresMatchingTransferAndBothLegOutcomes(string path, string replacement)
    {
        using var server = CreateServer(reply => reply["data"]![0]!.SelectToken(path)!.Replace(JToken.Parse(replacement)));
        var result = await CreateClient(server).Account.MovePositionsAsync(CreateRequest());
        Assert.False(result.Success);
        Assert.Empty(result.Raw!);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("from")]
    [InlineData("to")]
    public async Task Rejection_KeepsLegErrorAndReadableTransfer(string side)
    {
        using var server = CreateServer(reply =>
        {
            var row = reply["data"]![0]!;
            row["state"] = "failed";
            row["blockTdId"] = "";
            var leg = row["legs"]![0]![side]!;
            leg["sCode"] = "51008";
            leg["sMsg"] = "Insufficient margin";
        });
        var result = await CreateClient(server).Account.MovePositionsAsync(CreateRequest());
        Assert.False(result.Success);
        Assert.Equal(51008, result.Error!.Code);
        Assert.Equal(OkxAccountMovePositionState.Failed, result.Data.State);
        var leg = Assert.Single(result.Data.Legs);
        Assert.Equal("51008", side == "from" ? leg.From.ErrorCode : leg.To.ErrorCode);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReorderedLegs_RequireOneMatchPerSubmittedPosition(bool duplicate)
    {
        const string otherId = "000123456789012345678901";
        using var server = CreateServer(reply =>
        {
            var row = reply["data"]![0]!;
            row["blockTdId"] = "99999999999999999999";
            var legs = (JArray)row["legs"]!;
            var other = legs[0].DeepClone();
            if (!duplicate)
            {
                other["from"]!["posId"] = otherId;
                other["from"]!["side"] = "buy";
                other["from"]!["sz"] = "1.25";
                other["to"]!["side"] = "sell";
                other["to"]!["tdMode"] = "isolated";
                other["to"]!["posSide"] = "short";
                other["to"]!["ccy"] = "";
                ((JObject)other["to"]!).Remove("sz");
            }
            legs.Insert(0, other);
        });
        IEnumerable<OkxAccountMovePositionLegRequest> Legs()
        {
            var leg = CreateLeg();
            yield return leg;
            leg.From.PositionId = otherId;
            leg.From.Side = OkxTradeOrderSide.Buy;
            leg.From.Quantity = "1.250";
            leg.To.TradeMode = OkxTradeMode.Isolated;
            leg.To.PositionSide = OkxTradePositionSide.Short;
            leg.To.Currency = null;
            yield return leg;
        }
        var result = await CreateClient(server).Account.MovePositionsAsync(CreateRequest() with { Legs = Legs() });
        Assert.Equal(!duplicate, result.Success);
        Assert.Equal(2, result.Data.Legs.Count);
        Assert.Equal("99999999999999999999", result.Data.BlockTradeIdText);
        if (!duplicate) Assert.Equal(otherId, result.Data.Legs[0].From.PositionIdText);
        var sent = JObject.Parse(Assert.Single(server.Requests).Body)["legs"]!;
        Assert.Equal("987654321", (string?)sent[0]!["from"]!["posId"]);
        Assert.Equal("1.250", (string?)sent[1]!["from"]!["sz"]);
    }

    [Theory]
    [InlineData("51000")]
    [InlineData("51008")]
    [InlineData("70065")]
    public async Task MovePositions_KeepsExchangeErrorsWithoutReplay(string code)
    {
        using var server = CreateServer(reply =>
        {
            reply["code"] = code;
            reply["msg"] = "Move rejected";
            reply["data"] = new JArray();
        });
        var result = await CreateClient(server).Account.MovePositionsAsync(CreateRequest());
        Assert.False(result.Success);
        Assert.Equal(code, result.Error!.Code.ToString());
        Assert.Contains("Move rejected", result.Error.Message);
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("code", "false")]
    [InlineData("code", "\"1\"")]
    [InlineData("data[0].legs[0].from.sCode", "\"51008\"")]
    [InlineData("data[0].legs[0].to.sCode", "\"51008\"")]
    public async Task ContradictoryStatus_DoesNotConfirmAFilledRow(string path, string token)
    {
        using var server = CreateServer(reply => reply.SelectToken(path)!.Replace(JToken.Parse(token)));
        var result = await CreateClient(server).Account.MovePositionsAsync(CreateRequest());
        Assert.False(result.Success);
        Assert.Equal(OkxAccountMovePositionState.Filled, result.Data.State);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task History_AllowsPendingWithoutLegStatus()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/account/move-positions-history"] = """
                {"code":"0","data":[{"clientId":"move15","blockTdId":"123","state":"pending","ts":"1778236800000",
                "fromAcct":"0","toAcct":"copydesk","legs":[{"from":{"posId":"97","side":"sell","sz":"1"},
                "to":{"side":"buy","sz":"1","tdMode":"cross","posSide":"net"}}]}]}
                """
        });
        var history = await CreateClient(server).Account.GetMovePositionsHistoryAsync(clientOrderId: "move15");
        Assert.True(history.Success);
        var item = Assert.Single(history.Data);
        Assert.Equal(OkxAccountMovePositionState.Pending, item.State);
        Assert.Equal(123L, item.BlockTradeId);
        Assert.Equal(97L, Assert.Single(item.Legs).From.PositionId);
    }

    [Fact]
    public async Task ThirtyLegs_KeepOrderAndAllowServerSelectedDestinationDefaults()
    {
        using var server = CreateServer(reply =>
        {
            var legs = (JArray)reply["data"]![0]!["legs"]!;
            var template = legs[0];
            legs.Clear();
            for (var i = 30; i > 0; i--)
            {
                var leg = template.DeepClone();
                leg["from"]!["posId"] = i.ToString();
                legs.Add(leg);
            }
        });
        var request = CreateRequest();
        request.Legs = Enumerable.Range(1, 30).Select(i => new OkxAccountMovePositionLegRequest
        {
            From = new() { PositionId = i.ToString(), Quantity = "2", Side = OkxTradeOrderSide.Sell },
            To = new()
        });
        var result = await CreateClient(server).Account.MovePositionsAsync(request);
        Assert.True(result.Success, result.Error?.Message);
        Assert.Equal(30, result.Data.Legs.Count);
        var sent = Assert.IsType<JArray>(JObject.Parse(Assert.Single(server.Requests).Body)["legs"]);
        Assert.Equal(30, sent.Count);
        Assert.Equal("1", (string?)sent[0]["from"]!["posId"]);
        Assert.Equal("30", (string?)sent[29]["from"]!["posId"]);
        Assert.All(sent, leg => Assert.Empty(Assert.IsType<JObject>(leg["to"])));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("duplicate")]
    [InlineData("malformed")]
    public async Task AmbiguousOrMalformedConfirmation_DoesNotReplayOrExposeBody(string variant)
    {
        using var server = CreateServer(reply =>
        {
            var data = (JArray)reply["data"]!;
            if (variant == "missing") ((JObject)data[0]["legs"]![0]!["from"]!).Remove("sCode");
            if (variant == "duplicate") data.Add(data[0].DeepClone());
            if (variant == "malformed") data[0]["legs"]![0]!["from"]!["px"] = "private-value";
        });
        var result = await CreateClient(server).Account.MovePositionsAsync(CreateRequest());
        Assert.False(result.Success);
        Assert.Null(result.Error!.Code);
        Assert.DoesNotContain("private-value", result.Error.Message);
        Assert.Empty(result.Raw!);
        Assert.Single(server.Requests);
    }

    private static OkxAccountMovePositionRequest CreateRequest()
        => new()
        {
            FromAccount = "0",
            ToAccount = "copydesk",
            ClientOrderId = "move15",
            Legs = [CreateLeg()],
        };

    private static OkxAccountMovePositionLegRequest CreateLeg()
        => new()
        {
            From = new OkxAccountMovePositionLegFromRequest
            {
                PositionId = "987654321",
                Quantity = "2",
                Side = OkxTradeOrderSide.Sell,
            },
            To = new OkxAccountMovePositionLegToRequest
            {
                TradeMode = OkxTradeMode.Cross,
                PositionSide = OkxTradePositionSide.Net,
                Currency = "USDT",
            },
        };

    private static LocalOkxRestServer CreateServer(Action<JObject>? edit = null)
    {
        var reply = JObject.Parse(FixtureReader.ReadManual("Account", "move-positions.json"));
        edit?.Invoke(reply);
        return new(new Dictionary<string, string>
        {
            ["POST /api/v5/account/move-positions"] = reply.ToString(),
        });
    }

    private static OkxRestApiClient CreateClient(LocalOkxRestServer server)
    {
        var options = new OkxRestApiOptions(new OkxApiCredentials("key", "secret", "pass"))
        {
            AutoTimestamp = false,
            RateLimitingBehavior = RateLimitingBehavior.Fail,
            BaseAddress = server.BaseAddress,
        };

        return new OkxRestApiClient(options);
    }
}
