namespace OKX.Api.Base;

/// <summary>
/// WebSocket service upgrade or port retirement notice.
/// </summary>
public record OkxSocketServiceUpgradeNotice
{
    /// <summary>
    /// Event type. The service upgrade notice value is <c>notice</c>.
    /// </summary>
    [JsonProperty("event")]
    public string Event { get; set; } = string.Empty;

    /// <summary>
    /// Code 64008 warns of a disconnect. Code 64010 warns about port 8443 and leaves the connection open.
    /// </summary>
    [JsonProperty("code")]
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Notice message.
    /// </summary>
    [JsonProperty("msg")]
    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// Connection identifier.
    /// </summary>
    [JsonProperty("connId")]
    public string ConnectionId { get; set; } = string.Empty;
}
