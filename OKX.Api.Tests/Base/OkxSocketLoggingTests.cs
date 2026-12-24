using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using ApiSharp.Models;
using ApiSharp.WebSocket;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json.Linq;
using OKX.Api.Base;
using OKX.Api.Spread;

namespace OKX.Api.Tests.Base;

public class OkxSocketLoggingTests
{
    private sealed class Capture : ILogger
    {
        public List<string> Entries { get; } = [];
        public bool Fail { get; set; }
        public bool IsEnabled(LogLevel logLevel) => true;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var fields = state is IEnumerable<KeyValuePair<string, object?>> values ? string.Join(" ", values) : state?.ToString();
            Entries.Add($"{level}: {formatter(state, exception)} {fields} {exception}");
            if (Fail) throw new InvalidOperationException("Log provider unavailable");
        }
    }

    // The SDK still creates the connection and dispatches the frames. Only the wire is replaced.
    private sealed class Transport(ILogger logger, WebSocketParameters parameters) : WebSocketClient(logger, parameters)
    {
        public List<string> Sent { get; } = [];
        public string? Reply { get; set; }

        public override void Send(string data)
        {
            Sent.Add(data);
            if (Reply != null) Receive(Reply);
        }

        public void Receive(string frame) => TriggerOnMessage(Parameters.DataInterpreterString?.Invoke(frame) ?? frame);
        public void Fail() => TriggerOnError(new InvalidOperationException("privateTransportError"));
    }

    private sealed class Client(Capture capture, bool raw = false)
        : OkxWebSocketApiClient(capture, new OkxWebSocketApiOptions { RawResponse = raw })
    {
        public Transport Wire { get; private set; } = null!;
        private WebSocketConnection _connection = null!;
        protected override WebSocketClient CreateWebSocket(string address)
            => Wire = new Transport(_logger, GetWebSocketParameters(address));

        public async Task OpenOffline()
        {
            SetApiCredentials("privateApiKey", "privateSecret", "privatePassphrase");
            _connection = (await GetWebSocketConnectionAsync("wss://localhost/privatePath", true)).Data;
        }

        public Task<CallResult<bool>> Login(string reply)
        {
            Wire.Reply = reply;
            return AuthenticateAsync(_connection);
        }

        public bool Send(string data) => _connection.Send(data);
        public bool Match<T>(object request, string reply)
            => HandleQueryResponse<T>(_connection, request, JObject.Parse(reply), out _);
        public void Subscribe(Action<WebSocketDataEvent<JObject>> callback)
            => AddSubscription(new OkxSocketRequest(OkxSocketOperation.Subscribe, new OkxSocketRequestArgument("account")),
                "", true, _connection, callback, true);
        public void CloseOffline() => _connection.Dispose();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Login_ProtectsOutgoingAndIncomingDataAtTrace(bool raw)
    {
        var capture = new Capture();
        using var client = new Client(capture, raw);
        await client.OpenOffline();
        var result = await client.Login("""{"event":"login","code":"0","msg":"","connId":"privateConnection"}""");
        client.CloseOffline();

        Assert.True(result.Success);
        Assert.True(client.IsAuthendicated);
        var request = JObject.Parse(Assert.Single(client.Wire.Sent));
        Assert.Equal("login", (string?)request["op"]);
        var credentials = Assert.Single(request["args"]!);
        Assert.Equal("privateApiKey", (string?)credentials["apiKey"]);
        Assert.Equal("privatePassphrase", (string?)credentials["passphrase"]);
        var signature = Assert.IsType<string>(credentials["sign"]!.Value<string>());
        Assert.NotEmpty(signature);
        Assert.Same(capture, client.Logger);
        var logs = string.Join("\n", capture.Entries);
        Assert.DoesNotContain(signature, logs);
        Assert.DoesNotContain("private", logs);
        Assert.Contains("Debug", logs);
    }

    [Fact]
    public async Task LoginRejection_KeepsDetailsInResultButNotInLogs()
    {
        var capture = new Capture();
        using var client = new Client(capture, true);
        await client.OpenOffline();
        var result = await client.Login("""{"event":"error","code":"60009","msg":"privateRejection","connId":"privateConnection"}""");
        client.CloseOffline();

        Assert.False(result.Success);
        Assert.Equal(60009, result.Error!.Code);
        Assert.Equal("privateRejection", result.Error.Message);
        Assert.Contains("privateConnection", result.Raw);
        var logs = string.Join("\n", capture.Entries);
        Assert.DoesNotContain("private", logs);
        Assert.Contains("Warning", logs);
    }

    [Fact]
    public async Task CommandsUnknownMessagesAndTransportFailures_DoNotExposeData()
    {
        var capture = new Capture();
        using var client = new Client(capture);
        await client.OpenOffline();
        Assert.True(client.Send("""{"op":"order","args":[{"clOrdId":"privateOrder"}]}"""));
        client.Wire.Receive("""{"event":"error","code":"60012","msg":"privateReply"}""");
        client.Wire.Fail();
        client.CloseOffline();

        Assert.Contains("privateOrder", Assert.Single(client.Wire.Sent));
        Assert.DoesNotContain("private", string.Join("\n", capture.Entries));
    }

    [Theory]
    [InlineData("{\"bad\":\"privateTruncatedFrame")]
    [InlineData("{\"bad\":\"privateTruncatedFrame\"")]
    [InlineData("{\"nested\":{\"id\":\"privateTruncatedFrame\"}")]
    [InlineData("{\"ok\":true}{\"bad\":\"privateTruncatedFrame\"}")]
    public async Task MalformedFrame_DoesNotReachProcessTrace(string payload)
    {
        var capture = new Capture();
        using var client = new Client(capture);
        await client.OpenOffline();
        using var writer = new StringWriter();
        using var listener = new TextWriterTraceListener(writer);
        Trace.Listeners.Add(listener);
        try
        {
            client.Wire.Receive(payload);
        }
        finally
        {
            Trace.Listeners.Remove(listener);
            client.CloseOffline();
        }

        Assert.DoesNotContain("privateTruncatedFrame", writer.ToString());
        Assert.DoesNotContain("private", string.Join("\n", capture.Entries));
        Assert.Contains(capture.Entries, entry => entry.StartsWith("Warning", StringComparison.Ordinal));
    }

    [Fact]
    public async Task NoticesAcksAndSubscriberExceptions_KeepOnlySafeDiagnostics()
    {
        var capture = new Capture();
        using var client = new Client(capture, true);
        await client.OpenOffline();
        OkxSocketServiceUpgradeNotice? notice = null;
        OkxSocketChannelConnectionCount? count = null;
        client.ServiceUpgradeNotice += _ => throw new InvalidOperationException("privateHandlerFailure");
        client.ServiceUpgradeNotice += value => notice = value;
        client.ChannelConnectionCount += _ => throw new InvalidOperationException("privateHandlerFailure");
        client.ChannelConnectionCount += value => count = value;

        client.Wire.Receive("""{"event":"subscribe","id":"privateId","arg":{"channel":"orders","instId":"privateInstrument"}}""");
        client.Wire.Receive("""{"event":"notice","connId":"privateId","msg":"privateMessage","code":"64008"}""");
        client.Wire.Receive("""{"event":"channel-conn-count-error","channel":"privateChannel","connCount":"30","connId":"privateId"}""");
        client.CloseOffline();

        Assert.Equal("privateMessage", notice?.Message);
        Assert.Equal("privateChannel", count?.Channel);
        Assert.Equal(30, count?.ConnectionCount);
        var logs = string.Join("\n", capture.Entries);
        Assert.DoesNotContain("private", logs);
        Assert.Contains("Debug", logs);
        Assert.Contains("Warning", logs);
        Assert.Contains("Error", logs);
    }

    [Fact]
    public async Task InvalidModelAndAuthenticationData_DoNotExposeParserDetails()
    {
        var capture = new Capture();
        using var client = new Client(capture);
        await client.OpenOffline();
        client.Wire.Receive("""{"event":"channel-conn-count","connCount":"privateText"}""");
        client.Wire.Receive("""{"event":"notice","code":"64008","msg":{"invalid":"privateNotice"}}""");
        var result = await client.Login("""{"event":"login","code":{"bad":"privateCode"}}""");
        client.CloseOffline();
        Assert.False(result.Success);
        var logs = string.Join("\n", capture.Entries);
        Assert.DoesNotContain("private", logs);
        Assert.Contains("Warning", logs);
    }

    [Fact]
    public async Task FailingLogger_DoesNotChangeLoginOrStopOtherSubscribers()
    {
        var capture = new Capture();
        using var client = new Client(capture);
        await client.OpenOffline();
        var called = false;
        client.PortRetirementNotice += _ => throw new InvalidOperationException("privateHandlerFailure");
        client.PortRetirementNotice += _ => called = true;
        capture.Fail = true;
        var result = await client.Login("""{"event":"login","code":"0","connId":"privateId"}""");
        client.Wire.Receive("""{"event":"notice","code":"64010","msg":"privateMessage"}""");
        capture.Fail = false;
        client.CloseOffline();

        Assert.True(result.Success);
        Assert.True(client.IsAuthendicated);
        Assert.True(called);
        Assert.Single(client.Wire.Sent);
        Assert.DoesNotContain("private", string.Join("\n", capture.Entries));
    }

    [Fact]
    public async Task CompressedUpdatesAndPong_ArePreservedWithoutLogging()
    {
        var capture = new Capture();
        using var client = new Client(capture, true);
        await client.OpenOffline();
        var parameters = client.Wire.Parameters;
        var frame = """  {"arg":{"channel":"orders"},"data":[{"clOrdId":"privateOrder","px":"0.0001"}]}  """;
        using var buffer = new MemoryStream();
        using (var writer = new DeflateStream(buffer, CompressionMode.Compress, leaveOpen: true))
            writer.Write(Encoding.UTF8.GetBytes(frame));
        var decoded = parameters.DataInterpreterBytes!(buffer.ToArray());
        Assert.Equal(frame, parameters.DataInterpreterString!(decoded));
        Assert.Equal("pong", parameters.DataInterpreterString("pong"));

        client.Wire.Receive("pong");
        client.Wire.Receive(decoded);
        client.CloseOffline();
        Assert.Empty(capture.Entries);
    }

    [Fact]
    public async Task QueryParseFailures_EmitWarningsWithoutInputOrExceptionDetails()
    {
        var capture = new Capture();
        using var client = new Client(capture);
        await client.OpenOffline();
        var order = new OkxSocketRequest<OkxSpreadOrderPlaceRequest>("11", OkxSocketOperation.SpreadOrder,
            [new OkxSpreadOrderPlaceRequest()]);
        Assert.False(client.Match<OkxSpreadOrderPlace>(order,
            """{"id":"11","op":"sprd-order","code":"0","data":[{"ordId":"privateOrder"}]}"""));
        Assert.False(client.Match<OkxSocketResponse>(new OkxSocketAuthRequest(OkxSocketOperation.Login),
            """{"event":"login","code":{"bad":"privateCode"}}"""));
        client.CloseOffline();
        Assert.Equal(2, capture.Entries.Count);
        Assert.All(capture.Entries, entry =>
        {
            Assert.StartsWith("Warning", entry);
            Assert.DoesNotContain("private", entry);
        });
    }

    [Fact]
    public async Task AccountPush_PreservesDataAndIsolatesSdkCallbackFailure()
    {
        var capture = new Capture();
        using var client = new Client(capture, true);
        await client.OpenOffline();
        string? account = null;
        client.Subscribe(update =>
        {
            account = (string?)update.Data["data"]![0]!["uid"];
            throw new InvalidOperationException("privateCallback");
        });
        client.Wire.Receive("""{"arg":{"channel":"account"},"data":[{"uid":"privateAccount"}]}""");
        client.CloseOffline();
        Assert.Equal("privateAccount", account);
        Assert.DoesNotContain("private", string.Join("\n", capture.Entries));
    }
}
