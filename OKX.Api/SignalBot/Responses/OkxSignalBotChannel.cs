namespace OKX.Api.SignalBot;

/// <summary>
/// OKX SignalBot Signal
/// </summary>
public record OkxSignalBotChannel
{
    /// <summary>Exclude the signal token from diagnostic text.</summary>
    public override string ToString() => $"{nameof(OkxSignalBotChannel)} {{ SignalChannelId = {SignalChannelId} }}";

    /// <summary>
    /// Signal Channel Id
    /// </summary>
    [JsonProperty("signalChanId")]
    public long SignalChannelId { get; set; }

    /// <summary>
    /// User identify when placing orders via signal
    /// </summary>
    [JsonProperty("signalChanToken")]
    public string SignalChannelToken { get; set; } = string.Empty;
}
