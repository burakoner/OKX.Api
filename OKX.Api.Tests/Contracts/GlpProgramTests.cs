using ApiSharp.Throttling;
using Newtonsoft.Json.Linq;
using OKX.Api.Account;
using OKX.Api.Tests.TestInfrastructure;

namespace OKX.Api.Tests.Contracts;

public class GlpProgramTests
{
    private static OkxRestApiClient Client(LocalOkxRestServer server, bool raw = false) =>
        new(new OkxRestApiOptions(new OkxApiCredentials("key", "secret", "pass"))
        {
            BaseAddress = server.BaseAddress,
            AutoTimestamp = false,
            RawResponse = raw,
            RateLimitingBehavior = RateLimitingBehavior.Fail,
        });

    [Fact]
    public async Task V2_UsesBusinessIdAndPreservesMissingShares()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/users/glp/v2/overview"] = """{"code":"0","msg":"","data":[{"programs":[{"bizId":"16","gracePeriodEndTime":"","requirement":[{"tier":"Tier 1","share":"0.005"}],"performance":[{"date":"1726876800000","share":null}]}]}]}""",
            ["GET /api/v5/users/glp/v2/details"] = """{"code":"0","msg":"","data":[{"performance":[{"origVol":"100","adjVol":null,"accAdjShare":"0.004"}]}]}""",
            ["GET /api/v5/users/glp/v2/history/performance"] = """{"code":"0","msg":"","data":[{"performance":[{"assessResult":"upgrade","nextTier":"Tier 2"}]}]}""",
        });
        var account = Client(server).Account;
        var program = Assert.Single((await account.GetGlpV2OverviewAsync()).Data.Programs);
        Assert.Null(program.GracePeriodEndTimestamp);
        Assert.Null(Assert.Single(program.Performance).Share);
        Assert.Equal(0.005m, Assert.Single(program.Requirements).Share);
        var day = Assert.Single((await account.GetGlpV2AssessmentDetailsAsync(16)).Data.Performance);
        Assert.Null(day.AdjustedVolume);
        Assert.Equal(0.004m, day.CumulativeAdjustedShare);
        Assert.Equal("upgrade", Assert.Single((await account.GetGlpV2PerformanceHistoryAsync(19)).Data.Performance).AssessmentResult);
        Assert.Empty(server.Requests[0].Query);
        Assert.Contains("bizId=16", server.Requests[1].Query);
        Assert.Contains("bizId=19", server.Requests[2].Query);
        Assert.All(server.Requests, request => Assert.Contains("OK-ACCESS-SIGN", request.Headers.Keys));
    }

    [Fact]
    public async Task GlpC_ObjectResponsesPreserveBothEnrollmentListsAndIndependentCounts()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/users/glp-c/instruments"] = """{"code":"0","msg":"","data":{"page":1,"hasNextPage":true,"rows":[{"requiredUptime":"0.7","instId":"BTC-USDT","instType":"SPOT"}]}}""",
            ["POST /api/v5/users/glp-c/enroll-instruments"] = """{"code":"0","msg":"","data":{"enrolledInsts":[{"instId":"BTC-USDT","instType":"SPOT"}],"failedInsts":[{"instId":"BTC-USDT","instType":"PERP"}]}}""",
            ["GET /api/v5/users/glp-c/enroll/stats"] = """{"code":"0","msg":"","data":{"totalInstCount":500,"registeredInstCount":40,"availableInstCount":450}}""",
        });
        var account = Client(server).Account;
        var page = await account.GetGlpCEligibleInstrumentsAsync("SPOT", 1, 100, 3, "BTC-USDT");
        Assert.True(page.Data.HasNextPage);
        Assert.Equal(0.7m, Assert.Single(page.Data.Rows).RequiredUptime);
        Assert.Contains("filterType=3", server.Requests[0].Query);
        var enrolled = await account.EnrollGlpCInstrumentsAsync([
            new() { InstrumentType = "SPOT", InstrumentId = "BTC-USDT" },
            new() { InstrumentType = "PERP", InstrumentId = "BTC-USDT" }]);
        Assert.True(enrolled.Success);
        Assert.Equal("SPOT", Assert.Single(enrolled.Data.EnrolledInstruments).InstrumentType);
        Assert.Equal("PERP", Assert.Single(enrolled.Data.FailedInstruments).InstrumentType);
        Assert.Equal("PERP", (string?)JObject.Parse(server.Requests[1].Body)["instsToEnroll"]![1]!["instType"]);
        Assert.Equal(450, (await account.GetGlpCEnrollmentStatisticsAsync("PERP")).Data.AvailableInstrumentCount);
        Assert.All(server.Requests, request => Assert.Contains("OK-ACCESS-SIGN", request.Headers.Keys));
    }

    [Fact]
    public async Task GlpC_AssessmentsKeepDelayedEmptyAndProvisionalValues()
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["GET /api/v5/users/glp-c/quote-assessment/minute"] = """{"code":"0","msg":"","data":[{"bilateralWeightedShare":"0.0600000000","levels":[{"level":"3","multiplier":"0.5"}]}]}""",
            ["GET /api/v5/users/glp-c/quote-assessment/hour/instrument"] = """{"code":"0","msg":"","data":[{"hourStatus":"DELAYED","finalizedAt":"","minuteStatusDetail":[{"reasonCode":"BELOW_THRESHOLD"}]}]}""",
            ["GET /api/v5/users/glp-c/quote-assessment/hour/summary"] = """{"code":"0","msg":"","data":[{"instType":"SWAP","state":"in_progress","tier":""}]}""",
        });
        var account = Client(server).Account;
        var end = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var minute = Assert.Single((await account.GetGlpCMinuteAssessmentAsync(end - 1000, end, instrumentIdCode: "10459")).Data);
        Assert.Equal(0.06m, minute.BilateralWeightedShare);
        Assert.Equal(0.5m, Assert.Single(minute.Levels).Multiplier);
        Assert.Contains("instIdCode=10459", server.Requests[0].Query);
        Assert.Contains($"endTs={end}", server.Requests[0].Query);
        var hour = Assert.Single((await account.GetGlpCHourlyInstrumentAssessmentAsync(end - 3600000, end, "BTC-USDT")).Data);
        Assert.Null(hour.FinalizedTimestamp);
        Assert.Equal("BELOW_THRESHOLD", Assert.Single(hour.MinuteStatusDetails).ReasonCode);
        var summary = Assert.Single((await account.GetGlpCHourlyAssessmentSummaryAsync(end, end, "PERP")).Data);
        Assert.Equal("SWAP", summary.InstrumentType);
        Assert.Empty(summary.Tier);
        Assert.Contains("instType=PERP", server.Requests[2].Query);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{"enrolledInsts":[],"failedInsts":[]}""")]
    [InlineData("[]")]
    [InlineData("""{"enrolledInsts":[null],"failedInsts":[{}]}""")]
    public async Task EnrollmentWithoutAnOutcomeDoesNotConfirmSuccess(string data)
    {
        using var server = new LocalOkxRestServer(new()
        {
            ["POST /api/v5/users/glp-c/enroll-instruments"] = "{\"code\":\"0\",\"data\":" + data + "}"
        });
        var result = await Client(server).Account.EnrollGlpCInstrumentsAsync([
            new() { InstrumentType = "SPOT", InstrumentId = "BTC-USDT" }]);
        Assert.False(result.Success);
        Assert.Null(result.Data);
        Assert.Single(server.Requests);
    }

    private const string EnrollRoute = "POST /api/v5/users/glp-c/enroll-instruments";
    private const string Spot = """{"instType":"SPOT","instId":"BTC-USDT"}""";
    private const string Perp = """{"instType":"PERP","instId":"BTC-USDT"}""";

    private static OkxGlpCInstrument Btc(string type) => new() { InstrumentType = type, InstrumentId = "BTC-USDT" };

    [Theory]
    [InlineData("", true)]
    [InlineData(",\"failedInsts\":null", true)]
    [InlineData(",\"failedInsts\":{}", true)]
    [InlineData("", false)]
    [InlineData(",\"enrolledInsts\":false", false)]
    public async Task Enrollment_MissingOrInvalidListPreservesOtherList(string other, bool enrolled)
    {
        var key = enrolled ? "enrolledInsts" : "failedInsts";
        var json = $$$"""{"code":"0","data":{"{{{key}}}":[{{{Spot}}}]{{{other}}}}}""";
        using var server = new LocalOkxRestServer(new() { [EnrollRoute] = json });
        var result = await Client(server).Account.EnrollGlpCInstrumentsAsync([Btc("SPOT")]);
        Assert.Single(server.Requests);
        Assert.False(result.Success);
        Assert.Equal(Btc("SPOT"), Assert.Single(enrolled ? result.Data.EnrolledInstruments : result.Data.FailedInstruments));
        Assert.Empty(enrolled ? result.Data.FailedInstruments : result.Data.EnrolledInstruments);
    }

    [Theory]
    [InlineData(Spot, "")]
    [InlineData("", Perp)]
    [InlineData(Spot, Spot)]
    [InlineData(Spot + "," + Spot, "")]
    [InlineData("", Perp + "," + Perp)]
    [InlineData(Spot + "," + Perp, Perp)]
    [InlineData(Spot, """{"instType":"PERP","instId":"ETH-USDT"}""")]
    [InlineData(Spot, """{"instType":"PERP","instId":"btc-usdt"}""")]
    [InlineData(Spot + "," + Perp, """{"instType":"SPOT","instId":"ETH-USDT"}""")]
    public async Task Enrollment_RequiresEachRequestedPairExactlyOnce(string enrolled, string failed)
    {
        var json = $$$"""{"code":"0","data":{"enrolledInsts":[{{{enrolled}}}],"failedInsts":[{{{failed}}}]}}""";
        using var server = new LocalOkxRestServer(new() { [EnrollRoute] = json });
        var result = await Client(server, raw: true).Account.EnrollGlpCInstrumentsAsync([Btc("SPOT"), Btc("PERP")]);

        Assert.Single(server.Requests);
        Assert.False(result.Success);
        Assert.Null(result.Error?.Code);
        Assert.Equal(json, result.Raw);
        Assert.NotNull(result.Data);
        Assert.Equal(JArray.Parse($"[{enrolled}]").Count, result.Data.EnrolledInstruments.Count);
        Assert.Equal(JArray.Parse($"[{failed}]").Count, result.Data.FailedInstruments.Count);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("false")]
    [InlineData("{}")]
    [InlineData("""{"instType":"PERP"}""")]
    [InlineData("""{"instId":"BTC-USDT"}""")]
    [InlineData("""{"instType":"SWAP","instId":"BTC-USDT"}""")]
    [InlineData("""{"instType":"PERP","instId":" "}""")]
    [InlineData("""{"instType":"PERP","instId":null}""")]
    [InlineData("""{"instType":"PERP","instId":{}}""")]
    [InlineData("""{"instType":"PERP","instId":123}""")]
    public async Task Enrollment_MalformedRowsDoNotHideEitherList(string invalid)
    {
        var json = $$$"""{"code":"0","data":{"enrolledInsts":[{{{invalid}}},{{{Spot}}}],"failedInsts":[{{{Perp}}}]}}""";
        using var server = new LocalOkxRestServer(new() { [EnrollRoute] = json });
        var result = await Client(server).Account.EnrollGlpCInstrumentsAsync([Btc("SPOT"), Btc("PERP")]);
        Assert.Single(server.Requests);
        Assert.False(result.Success);
        Assert.True(string.IsNullOrEmpty(result.Raw));
        Assert.Equal(Btc("SPOT"), Assert.Single(result.Data.EnrolledInstruments));
        Assert.Equal(Btc("PERP"), Assert.Single(result.Data.FailedInstruments));
    }

    [Theory]
    [InlineData("", "", null)]
    [InlineData("\"code\":false,", "", null)]
    [InlineData("\"code\":\"00\",", "", null)]
    [InlineData("\"code\":\"2\",", "partial", 2)]
    [InlineData("\"code\":\"50030\",", "rejected", 50030)]
    public async Task Enrollment_InvalidOrRejectedEnvelopeKeepsReportedRows(string code, string message, int? errorCode)
    {
        var json = $$$"""{ {{{code}}}"msg":"{{{message}}}","data":{"enrolledInsts":[{{{Spot}}}],"failedInsts":[{{{Perp}}}]}}""";
        using var server = new LocalOkxRestServer(new() { [EnrollRoute] = json });
        var result = await Client(server).Account.EnrollGlpCInstrumentsAsync([Btc("SPOT"), Btc("PERP")]);
        Assert.Single(server.Requests);
        Assert.False(result.Success);
        Assert.Equal(errorCode, result.Error?.Code);
        if (errorCode.HasValue) Assert.Equal(message, result.Error?.Message);
        Assert.True(string.IsNullOrEmpty(result.Raw));
        Assert.Equal(Btc("SPOT"), Assert.Single(result.Data.EnrolledInstruments));
        Assert.Equal(Btc("PERP"), Assert.Single(result.Data.FailedInstruments));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Enrollment_OutOfOrderReportsCoverBothTypesWithoutReenumeration(bool enrolled)
    {
        const string reversed = "[" + Perp + "," + Spot + "]";
        var json = $$$"""{"code":"0","data":{"enrolledInsts":{{{(enrolled ? reversed : "[]")}}},"failedInsts":{{{(enrolled ? "[]" : reversed)}}}}}""";
        using var server = new LocalOkxRestServer(new() { [EnrollRoute] = json });
        var enumerations = 0;
        IEnumerable<OkxGlpCInstrument> Source()
        {
            Assert.Equal(1, ++enumerations);
            var item = Btc("SPOT");
            yield return item;
            item.InstrumentType = "PERP";
            yield return item;
        }

        var result = await Client(server).Account.EnrollGlpCInstrumentsAsync(Source());
        var request = Assert.Single(server.Requests);
        Assert.Contains("OK-ACCESS-SIGN", request.Headers.Keys);
        Assert.True(JToken.DeepEquals(JObject.Parse("""{"instsToEnroll":[""" + Spot + "," + Perp + "]}"), JObject.Parse(request.Body)));
        Assert.True(result.Success);
        Assert.Equal(new[] { Btc("PERP"), Btc("SPOT") }, enrolled ? result.Data.EnrolledInstruments : result.Data.FailedInstruments);
        Assert.Empty(enrolled ? result.Data.FailedInstruments : result.Data.EnrolledInstruments);
    }

    [Theory]
    [InlineData(200, true)]
    [InlineData(403, true)]
    [InlineData(403, false)]
    public async Task Enrollment_ServerErrorCannotConfirmAccountCalls(int status, bool raw)
    {
        const string json = """{"code":"50030","msg":"rejected","data":{"enrolledInsts":[""" + Spot + """]}}""";
        using var server = new LocalOkxRestServer(new()
        {
            [EnrollRoute] = json,
            ["GET /api/v5/users/glp-c/enroll/stats"] = json
        }, (System.Net.HttpStatusCode)status);
        var account = Client(server, raw).Account;
        var result = await account.EnrollGlpCInstrumentsAsync([Btc("SPOT")]);
        Assert.False(result.Success);
        Assert.Equal(50030, result.Error?.Code);
        Assert.Equal("rejected", result.Error?.Message);
        Assert.Equal(raw ? json : "", result.Raw);
        Assert.Equal(Btc("SPOT"), Assert.Single(result.Data.EnrolledInstruments));
        var stats = await account.GetGlpCEnrollmentStatisticsAsync("SPOT");
        Assert.False(stats.Success);
        Assert.Equal(50030, stats.Error?.Code);
        Assert.Null(stats.Data);
        Assert.Equal(2, server.Requests.Count);
    }

    [Fact]
    public async Task Enrollment_MissingErrorMessageDoesNotExposeResponseBody()
    {
        const string json = """{"code":"50030","msg":"","data":{"private":"unexpected","failedInsts":[""" + Spot + """]}}""";
        using var server = new LocalOkxRestServer(new() { [EnrollRoute] = json });
        var result = await Client(server).Account.EnrollGlpCInstrumentsAsync([Btc("SPOT")]);
        Assert.Single(server.Requests);
        Assert.False(result.Success);
        Assert.Equal("OKX error 50030", result.Error?.Message);
        Assert.Null(result.Error?.Data);
        Assert.True(string.IsNullOrEmpty(result.Raw));
        Assert.Equal(Btc("SPOT"), Assert.Single(result.Data.FailedInstruments));
    }

    [Fact]
    public async Task Enrollment_DuplicateInputRejectedBeforeSending()
    {
        using var server = new LocalOkxRestServer(new());
        var account = Client(server).Account;
        await Assert.ThrowsAsync<ArgumentException>("instruments", () =>
            account.EnrollGlpCInstrumentsAsync([Btc("SPOT"), Btc("PERP"), Btc("SPOT")]));
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task InvalidFiltersAndEnrollmentNeverReachTheServer()
    {
        using var server = new LocalOkxRestServer(new());
        var account = Client(server).Account;
        await Assert.ThrowsAnyAsync<ArgumentException>(() => account.GetGlpV2AssessmentDetailsAsync(20));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => account.GetGlpCEligibleInstrumentsAsync("SPOT", 1, 101, 1));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => account.EnrollGlpCInstrumentsAsync([]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => account.EnrollGlpCInstrumentsAsync([new() { InstrumentType = "SWAP", InstrumentId = "BTC-USDT" }]));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => account.GetGlpCMinuteAssessmentAsync(1, 2));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => account.GetGlpCHourlyAssessmentSummaryAsync(1, 2));
        Assert.Empty(server.Requests);
    }
}
