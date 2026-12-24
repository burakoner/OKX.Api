namespace OKX.Api;

internal class OkxAuthenticationProvider : AuthenticationProvider
{
    public OkxAuthenticationProvider(OkxApiCredentials credentials) : base(credentials ?? new OkxApiCredentials("", "", ""))
    {
    }

    public override void AuthenticateRestApi(RestApiClient apiClient, Uri uri, HttpMethod method, bool signed, ArraySerialization serialization, SortedDictionary<string, object> query, SortedDictionary<string, object> body, string bodyContent, SortedDictionary<string, string> headers)
    {
        // Options
        var options = (OkxRestApiOptions)apiClient.ClientOptions;

        // Demo Trading Flag
        if (options.DemoTradingService)
            headers.Add("x-simulated-trading", "1");

        // Check Point
        if (!signed && !options.SignPublicRequests)
            return;

        // Check Point
        if (Credentials is null || Credentials.Key is null || Credentials.Secret is null || ((OkxApiCredentials)Credentials).PassPhrase is null
            || string.IsNullOrEmpty(Credentials.Key.GetString()))
            throw new ArgumentException("No valid API credentials provided. Key/Secret/PassPhrase needed.");

        // Set Uri
        uri = uri.SetParameters(query, serialization);

        // Signature
        var time = GetTimestamp(apiClient).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        var signtext = time + method.Method.ToUpperInvariant() + uri.PathAndQuery + bodyContent;
        // HMAC instances carry mutable state. Parallel requests must not share one.
        using var encryptor = new HMACSHA256(Encoding.UTF8.GetBytes(Credentials.Secret.GetString()));
        var signature = Base64Encode(encryptor.ComputeHash(Encoding.UTF8.GetBytes(signtext)));

        // Headers
        headers.Add("OK-ACCESS-KEY", Credentials.Key.GetString());
        headers.Add("OK-ACCESS-SIGN", signature);
        headers.Add("OK-ACCESS-TIMESTAMP", time);
        headers.Add("OK-ACCESS-PASSPHRASE", ((OkxApiCredentials)Credentials).PassPhrase.GetString());
    }

    public static string Base64Encode(byte[] plainBytes) => Convert.ToBase64String(plainBytes);
    public static string Base64Encode(string plainText) => Convert.ToBase64String(Encoding.UTF8.GetBytes(plainText));
    public static string Base64Decode(string base64EncodedData) => Encoding.UTF8.GetString(Convert.FromBase64String(base64EncodedData));
}
