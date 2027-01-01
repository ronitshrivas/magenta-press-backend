using System.Text.Json;
using Microsoft.Extensions.Options;

namespace MagentaPress.Services;

/// <summary>
/// Supplies a live foreign-exchange rate (units of INR per 1 unit of a foreign currency),
/// used to convert a non-INR order total into INR before it is sent to CCAvenue, whose
/// Indian merchant account only processes INR.
///
/// The rate is fetched from a free, no-key FX API (European Central Bank data via
/// frankfurter.app) and cached in-memory for <see cref="CcavenueOptions.FxCacheHours"/>.
/// If the API is unreachable or returns something unusable, the configured
/// <see cref="CcavenueOptions.FxFallbackInrPerUsd"/> is used so that checkout never fails
/// just because the FX service is down. A slightly stale rate is always preferable to a
/// blocked payment.
/// </summary>
public interface IExchangeRateService
{
    /// <summary>
    /// Returns how many INR one unit of <paramref name="fromCurrency"/> is worth.
    /// For "INR" this is 1. On any failure it returns the configured fallback (and logs).
    /// </summary>
    Task<decimal> GetInrRateAsync(string fromCurrency, CancellationToken ct = default);
}

public class ExchangeRateService : IExchangeRateService
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly CcavenueOptions _opt;
    private readonly ILogger<ExchangeRateService> _log;

    // Simple process-wide cache: currency -> (rate, fetchedAtUtc). This service is registered
    // as a singleton so the cache is shared across requests.
    private readonly Dictionary<string, (decimal Rate, DateTime FetchedUtc)> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();

    public ExchangeRateService(IHttpClientFactory httpFactory, IOptions<CcavenueOptions> opt, ILogger<ExchangeRateService> log)
    {
        _httpFactory = httpFactory;
        _opt = opt.Value;
        _log = log;
    }

    public async Task<decimal> GetInrRateAsync(string fromCurrency, CancellationToken ct = default)
    {
        var cur = (fromCurrency ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(cur) || cur == "INR") return 1m;

        // Serve a fresh-enough cached value without touching the network.
        lock (_gate)
        {
            if (_cache.TryGetValue(cur, out var hit)
                && DateTime.UtcNow - hit.FetchedUtc < TimeSpan.FromHours(Math.Max(1, _opt.FxCacheHours)))
            {
                return hit.Rate;
            }
        }

        var rate = await FetchRateAsync(cur, ct);
        if (rate is > 0)
        {
            lock (_gate) { _cache[cur] = (rate.Value, DateTime.UtcNow); }
            return rate.Value;
        }

        // Network/parse failure: fall back. We only have a fallback for USD (the currency this
        // store uses for all international orders); for anything else, reuse it as a last resort.
        var fallback = _opt.FxFallbackInrPerUsd > 0 ? _opt.FxFallbackInrPerUsd : 83m;
        _log.LogWarning("FX rate for {Currency} unavailable; using fallback {Fallback} INR.", cur, fallback);
        return fallback;
    }

    private async Task<decimal?> FetchRateAsync(string cur, CancellationToken ct)
    {
        try
        {
            var client = _httpFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(_opt.FxTimeoutSeconds, 2, 20));
            // frankfurter.app: ECB reference rates, free, no API key.
            // e.g. https://api.frankfurter.app/latest?from=USD&to=INR  ->  {"rates":{"INR":83.1}}
            var url = $"https://api.frankfurter.app/latest?from={Uri.EscapeDataString(cur)}&to=INR";
            using var resp = await client.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _log.LogWarning("FX API returned {Status} for {Currency}.", (int)resp.StatusCode, cur);
                return null;
            }
            var json = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("rates", out var rates)
                && rates.TryGetProperty("INR", out var inr)
                && inr.TryGetDecimal(out var value)
                && value > 0)
            {
                return value;
            }
            _log.LogWarning("FX API response for {Currency} did not contain an INR rate.", cur);
            return null;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "FX API call for {Currency} failed.", cur);
            return null;
        }
    }
}
