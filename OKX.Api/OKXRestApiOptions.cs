namespace OKX.Api;

/// <summary>
/// OKX Rest API Options
/// </summary>
public class OkxRestApiOptions : RestApiClientOptions
{
    /// <summary>
    /// Optional fail-fast Place/Amend guard. Share one instance with all REST/WS clients of the same User ID/environment.
    /// Register current instruments and account-specific lead status explicitly. Null preserves legacy throttling.
    /// </summary>
    public OkxTradeRateLimiter? TradeRateLimiter { get; set; }

    internal OkxAlgoCancelLimit AlgoCancelLimit { get; } = new();

    /// <summary>
    /// Receive Window
    /// </summary>
    public TimeSpan ReceiveWindow { get; set; }

    /// <summary>
    /// Auto Timestamp
    /// </summary>
    public bool AutoTimestamp { get; set; }

    /// <summary>
    /// Auto Timestamp Interval
    /// </summary>
    public TimeSpan AutoTimestampInterval { get; set; }

    /// <summary>
    /// Use Demo Trading Service
    /// </summary>
    public bool DemoTradingService
    {
        get
        {
            return _demoTradingService;
        }
        set
        {
            _demoTradingService = value;
            BaseAddress = value ? OkxAddress.Demo.RestApiAddress : OkxAddress.Default.RestApiAddress;
        }
    }
    private bool _demoTradingService = false;

    /// <summary>
    /// Flag for signing public requests with API credentials
    /// </summary>
    public bool SignPublicRequests { get; set; } = false;

    /// <summary>
    /// Constructor
    /// </summary>
    public OkxRestApiOptions() : this(null)
    {
    }

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="credentials">OkxApiCredentials</param>
    public OkxRestApiOptions(OkxApiCredentials? credentials)
    {
        // API Credentials
        ApiCredentials = credentials;

        // Api Addresses
        BaseAddress = OkxAddress.Default.RestApiAddress;

        // Rate Limiters
#pragma warning disable CS0612 // Type or member is obsolete
        RateLimiters =
        [
            new RateLimiter()
            .AddTotalRateLimit(20, TimeSpan.FromSeconds(2), false)
            .AddPartialEndpointLimit("/api/v5/public/delivery-exercise-history", 40, TimeSpan.FromSeconds(2), null, true, true)
            .AddPartialEndpointLimit("/api/v5/public/estimated-price", 10, TimeSpan.FromSeconds(2), null, true, true)
            .AddPartialEndpointLimit("/api/v5/public/discount-rate-interest-free-quota", 2, TimeSpan.FromSeconds(2), null, true, true)
            .AddPartialEndpointLimit("/api/v5/public/time", 10, TimeSpan.FromSeconds(2), null, true, true)
            .AddPartialEndpointLimit("/api/v5/public/liquidation-orders", 40, TimeSpan.FromSeconds(2), null, true, true)
            .AddPartialEndpointLimit("/api/v5/public/mark-price", 10, TimeSpan.FromSeconds(2), null, true, true)
            .AddPartialEndpointLimit("/api/v5/public/position-tiers", 10, TimeSpan.FromSeconds(2), null, true, true)
            .AddPartialEndpointLimit("/api/v5/public/interest-rate-loan-quota", 2, TimeSpan.FromSeconds(2), null, true, true)
            .AddPartialEndpointLimit("/api/v5/public/vip-interest-rate-loan-quota", 2, TimeSpan.FromSeconds(2), null, true, true)
            .AddPartialEndpointLimit("/api/v5/public/insurance-fund", 10, TimeSpan.FromSeconds(2), null, true, true)
            .AddPartialEndpointLimit("/api/v5/public/convert-contract-coin", 10, TimeSpan.FromSeconds(2), null, true, true)
            .AddEndpointLimit("/api/v5/public/event-contract/series", 10, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/public/event-contract/markets", 10, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/public/mm-instrument-types", 5, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/public/delta-hedge-currencies", 20, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/public/market-data-history", 5, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/market/books-rpi", 20, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/market/trades", 100, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/trade/account-rate-limit", 1, TimeSpan.FromSeconds(1), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/account/trade-fee", 5, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/account/activate-feature", 5, TimeSpan.FromSeconds(2), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/account/mmp-reset", 5, TimeSpan.FromSeconds(2), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/account/move-positions", 1, TimeSpan.FromSeconds(1), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/account/set-auto-loan", 5, TimeSpan.FromSeconds(2), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/account/set-auto-repay", 5, TimeSpan.FromSeconds(2), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/trade/mass-cancel", 5, TimeSpan.FromSeconds(2), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/sprd/mass-cancel", 10, TimeSpan.FromSeconds(2), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/rfq/execute-quote", 2, TimeSpan.FromSeconds(3), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/rfq/maker-instrument-settings", 5, TimeSpan.FromSeconds(2), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/copytrading/amend-profit-sharing-ratio", 5, TimeSpan.FromSeconds(2), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/copytrading/first-copy-settings", 5, TimeSpan.FromSeconds(2), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/copytrading/amend-copy-settings", 5, TimeSpan.FromSeconds(2), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/copytrading/stop-copy-trading", 5, TimeSpan.FromSeconds(2), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/trade/order", 60, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/trade/orders-pending", 60, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/trade/orders-history", 40, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/trade/orders-history-archive", 20, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/trade/fills", 60, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/trade/fills-history", 10, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/trade/order-precheck", 5, TimeSpan.FromSeconds(2), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/tradingBot/dca/orders/manual-buy", 20, TimeSpan.FromSeconds(2), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/affiliate/invitee/relation", 3, TimeSpan.FromSeconds(1), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/account/config", 5, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/account/max-size", 20, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/account/max-avail-size", 20, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/account/adjust-leverage-info", 5, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/account/auto-earn-info", 5, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/account/liquidity-booster-budget", 10, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/asset/exchange-list", 6, TimeSpan.FromSeconds(1), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/asset/travel-rule/get-locked", 3, TimeSpan.FromSeconds(1), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/asset/travel-rule/unlock", 3, TimeSpan.FromSeconds(1), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/public/corporate-actions", 1, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/users/glp/v2/overview", 5, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/users/glp/v2/details", 5, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/users/glp/v2/history/performance", 5, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/users/glp-c/instruments", 5, TimeSpan.FromSeconds(1), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/users/glp-c/enroll-instruments", 5, TimeSpan.FromSeconds(1), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/users/glp-c/enroll/stats", 5, TimeSpan.FromSeconds(1), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/users/glp-c/quote-assessment/minute", 5, TimeSpan.FromSeconds(1), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/users/glp-c/quote-assessment/hour/instrument", 5, TimeSpan.FromSeconds(1), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/users/glp-c/quote-assessment/hour/summary", 5, TimeSpan.FromSeconds(1), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/finance/okusd/limits", 2, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/finance/okusd/subscribe", 1, TimeSpan.FromSeconds(2), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/finance/okusd/redeem", 1, TimeSpan.FromSeconds(2), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/users/glp/today-performance", 5, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/users/glp/historical-performance", 5, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/affiliate/performance/summary", 3, TimeSpan.FromSeconds(1), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/affiliate/invitee/detail", 3, TimeSpan.FromSeconds(1), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/affiliate/invitee/list", 3, TimeSpan.FromSeconds(1), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/affiliate/link/list", 3, TimeSpan.FromSeconds(1), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/affiliate/co-inviter/list", 3, TimeSpan.FromSeconds(1), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/affiliate/sub-affiliate/list", 3, TimeSpan.FromSeconds(1), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/trade/order-algo", 20, TimeSpan.FromSeconds(2), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/trade/amend-algos", 20, TimeSpan.FromSeconds(2), HttpMethod.Post, true)
            .AddEndpointLimit("/api/v5/trade/order-algo", 20, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/trade/orders-algo-pending", 20, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/trade/orders-algo-history", 20, TimeSpan.FromSeconds(2), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/asset/bills", 6, TimeSpan.FromSeconds(1), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/asset/bills-history", 1, TimeSpan.FromSeconds(1), HttpMethod.Get, true)
            .AddEndpointLimit("/api/v5/account/bills-history-archive", 10, TimeSpan.FromSeconds(2), HttpMethod.Get, true),
            new BillApplicationLimit()
        ];
#pragma warning restore CS0612 // Type or member is obsolete

        // Receive Window
        ReceiveWindow = TimeSpan.FromSeconds(5);

        // Auto Timestamp
        AutoTimestamp = true;
        AutoTimestampInterval = TimeSpan.FromHours(1);

        // Http Options
        HttpOptions = new HttpOptions
        {
            UserAgent = RestApiConstants.USER_AGENT,
            AcceptMimeType = RestApiConstants.JSON_CONTENT_HEADER,
            RequestTimeout = TimeSpan.FromSeconds(30),
            EncodeQueryString = true,
        };
    }

    // Never queue a bill application for up to a day under the SDK's default Wait policy.
    private sealed class BillApplicationLimit : IRateLimiter
    {
        private const string Endpoint = "/api/v5/account/bills-history-archive";
        private readonly RateLimiter _limit = new RateLimiter()
            .AddEndpointLimit(Endpoint, 12, TimeSpan.FromDays(1), HttpMethod.Post, true);

        public Task<CallResult<int>> LimitRequestAsync(ILogger logger, string endpoint, HttpMethod method, bool signed,
            SensitiveString? apikey, RateLimitingBehavior limitBehaviour, int requestWeight, CancellationToken ct)
            => method == HttpMethod.Post && endpoint == Endpoint
                ? _limit.LimitRequestAsync(logger, endpoint, method, signed, apikey, RateLimitingBehavior.Fail, requestWeight, ct)
                : Task.FromResult(new CallResult<int>(0));
    }
}
