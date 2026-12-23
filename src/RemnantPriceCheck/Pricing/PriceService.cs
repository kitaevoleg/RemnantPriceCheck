using System.Collections.ObjectModel;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;

namespace RemnantPriceCheck.Pricing;

public sealed class PriceService : IDisposable
{
    private static readonly string[] Categories =
    [
        "Currency", "Runes", "Expedition", "Verisium", "UncutGems",
        "Essences", "SoulCores", "Ritual", "Idols", "Fragments", "Breach", "Delirium"
    ];

    private static readonly string BrowserUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36";

    private readonly HttpClient _http;
    private readonly CancellationTokenSource _cts = new();
    private Timer? _timer;
    private string _league = "Conquerors of Wraeclast";
    private IReadOnlyDictionary<string, PriceEntry> _prices =
        new ReadOnlyDictionary<string, PriceEntry>(new Dictionary<string, PriceEntry>());
    private int _generation;

    public static readonly TimeSpan NormalInterval = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(30);

    public IReadOnlyDictionary<string, PriceEntry> Prices => _prices;
    public int Generation => Volatile.Read(ref _generation);
    public DateTime? LastFetchedAt { get; private set; }
    public int ItemCount => _prices.Count;
    public string League => _league;

    public event Action? PricesUpdated;
    public event Action<string>? FetchFailed;

    public PriceService(HttpClient? http = null)
    {
        _http = http ?? new HttpClient(new SocketsHttpHandler
        {
            ConnectTimeout = TimeSpan.FromSeconds(10),
            ConnectCallback = HappyEyeballsConnectAsync,
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        }, disposeHandler: true)
        { Timeout = TimeSpan.FromSeconds(18) };
        _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", BrowserUserAgent);
    }

    private static async ValueTask<Stream> HappyEyeballsConnectAsync(SocketsHttpConnectionContext context, CancellationToken ct)
    {
        var addresses = await System.Net.Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
        if (addresses.Length == 0) throw new SocketException((int)SocketError.HostNotFound);

        // IPv4 first, IPv6 second with a short stagger: a dead IPv6 route must never stall poe.ninja.
        var ordered = addresses
            .OrderBy(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? 0 : 1)
            .ToList();

        using var raceCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var tasks = new List<Task<(Socket Socket, NetworkStream Stream)>>();
        for (int i = 0; i < ordered.Count; i++)
        {
            var addr = ordered[i];
            int delayMs = i * 200;
            tasks.Add(Task.Run(async () =>
            {
                if (delayMs > 0)
                    await Task.Delay(delayMs, raceCts.Token).ConfigureAwait(false);
                var socket = new Socket(addr.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
                {
                    NoDelay = true,
                };
                try
                {
                    await socket.ConnectAsync(addr, context.DnsEndPoint.Port, raceCts.Token).ConfigureAwait(false);
                    return (socket, new NetworkStream(socket, ownsSocket: true));
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }, raceCts.Token));
        }

        Exception? lastError = null;
        while (tasks.Count > 0)
        {
            var done = await Task.WhenAny(tasks).ConfigureAwait(false);
            tasks.Remove(done);
            try
            {
                var (sock, stream) = await done.ConfigureAwait(false);
                raceCts.Cancel();
                return stream;
            }
            catch (Exception ex)
            {
                lastError = ex;
            }
        }

        throw lastError ?? new SocketException((int)SocketError.TimedOut);
    }

    public async Task<List<string>> FetchLeaguesAsync(CancellationToken ct = default)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(8));
            ct = timeoutCts.Token;
            using var req = new HttpRequestMessage(HttpMethod.Get, "https://poe.ninja/poe2/api/data/index-state");
            using var resp = await _http.SendAsync(req, ct);
            resp.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStreamAsync(ct));
            var names = new List<string>();
            if (doc.RootElement.TryGetProperty("economyLeagues", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in arr.EnumerateArray())
                {
                    if (el.TryGetProperty("isPrivate", out var priv) && priv.ValueKind == JsonValueKind.True) continue;
                    var name = el.TryGetProperty("name", out var n) ? n.GetString() : null;
                    if (!string.IsNullOrWhiteSpace(name) && !names.Contains(name)) names.Add(name);
                }
            }
            if (names.Count > 0) return names;
        }
        catch (Exception)
        {
            // League dropdown list is non-critical; fall back to defaults without alarming price fetch.
        }
        return ["Conquerors of Wraeclast", "HC Conquerors of Wraeclast", "Standard", "Hardcore"];
    }

    public async Task<bool> FetchNowAsync(string league, CancellationToken ct = default)
    {
        _league = league;
        return await FetchAndPublishAsync(league, ct);
    }

    public void StartAutoRefresh(string league)
    {
        _league = league;
        _timer?.Dispose();
        _timer = new Timer(_ =>
        {
            if (_cts.IsCancellationRequested) return;
            _ = Task.Run(async () =>
            {
                bool ok = await FetchAndPublishAsync(_league, _cts.Token).ConfigureAwait(false);
                try { _timer?.Change(ok ? NormalInterval : RetryInterval, Timeout.InfiniteTimeSpan); }
                catch (ObjectDisposedException) { }
            }, _cts.Token);
        }, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    private async Task<bool> FetchAndPublishAsync(string league, CancellationToken ct)
    {
        try
        {
            string slug = league.Replace(" ", "").ToLowerInvariant();
            var tasks = Categories.Select(c => FetchCategoryAsync(league, slug, c, ct)).ToList();
            var results = await Task.WhenAll(tasks);

            var merged = new Dictionary<string, PriceEntry>(StringComparer.Ordinal);
            decimal exaltedPerDivine = 0m;
            foreach (var part in results)
            {
                if (part.ExaltedPerDivine > 0) exaltedPerDivine = part.ExaltedPerDivine;
                foreach (var (key, entry) in part.Items)
                {
                    if (!merged.TryGetValue(key, out var existing) || !existing.HasMarketData || !entry.HasMarketData)
                        merged[key] = entry;
                }
            }

            ApplyCustomOverrides(merged, exaltedPerDivine);

            if (merged.Count == 0)
            {
                FetchFailed?.Invoke($"poe.ninja вернул 0 цен для лиги '{league}'. Проверь название лиги или соединение.");
                return false;
            }

            _prices = new ReadOnlyDictionary<string, PriceEntry>(merged);
            Interlocked.Increment(ref _generation);
            LastFetchedAt = DateTime.Now;
            PricesUpdated?.Invoke();
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception ex)
        {
            FetchFailed?.Invoke($"Ошибка загрузки цен poe.ninja: {ex.Message}");
            return false;
        }
    }

    private async Task<(Dictionary<string, PriceEntry> Items, decimal ExaltedPerDivine)> FetchCategoryAsync(
        string league, string slug, string category, CancellationToken ct)
    {
        string url = $"https://poe.ninja/poe2/api/economy/exchange/current/overview?league={Uri.EscapeDataString(league)}&type={category}";
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.TryAddWithoutValidation("Referer", $"https://poe.ninja/poe2/economy/{slug}/{category.ToLowerInvariant()}");
        using var resp = await _http.SendAsync(req, ct);
        if (!resp.IsSuccessStatusCode)
            throw new HttpRequestException($"{category}: HTTP {(int)resp.StatusCode}");

        var json = await resp.Content.ReadAsStringAsync(ct);
        return ParseOverview(json);
    }

    public static (Dictionary<string, PriceEntry> Items, decimal ExaltedPerDivine) ParseOverview(string json)
    {
        var result = new Dictionary<string, PriceEntry>(StringComparer.Ordinal);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        if (root.TryGetProperty("items", out var itemsEl) && itemsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var it in itemsEl.EnumerateArray())
            {
                string? id = it.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                string? name = it.TryGetProperty("name", out var nameEl) ? nameEl.GetString() : null;
                if (id is not null && name is not null) names[id] = name;
            }
        }

        string primary = "divine";
        decimal ratesExalted = 0m, ratesDivine = 0m;
        if (root.TryGetProperty("core", out var core) && core.ValueKind == JsonValueKind.Object)
        {
            if (core.TryGetProperty("primary", out var pEl) && pEl.ValueKind == JsonValueKind.String)
                primary = pEl.GetString() ?? "divine";
            if (core.TryGetProperty("rates", out var rEl) && rEl.ValueKind == JsonValueKind.Object)
            {
                if (rEl.TryGetProperty("exalted", out var re)) ratesExalted = re.GetDecimal();
                if (rEl.TryGetProperty("divine", out var rd)) ratesDivine = rd.GetDecimal();
            }
        }

        decimal exaltedLinePrimary = 0m, divineLinePrimary = 0m;
        if (root.TryGetProperty("lines", out var linesEl) && linesEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var ln in linesEl.EnumerateArray())
            {
                string? id = ln.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                decimal pv = ln.TryGetProperty("primaryValue", out var pvEl) && pvEl.ValueKind == JsonValueKind.Number
                    ? pvEl.GetDecimal() : 0m;
                if (id == "exalted") exaltedLinePrimary = pv;
                if (id == "divine") divineLinePrimary = pv;
            }
        }

        decimal divinePerPrimary, exaltedPerPrimary;
        if (primary == "exalted")
        {
            exaltedPerPrimary = 1m;
            divinePerPrimary = ratesDivine > 0 ? ratesDivine : divineLinePrimary;
        }
        else if (primary == "divine")
        {
            divinePerPrimary = 1m;
            exaltedPerPrimary = ratesExalted > 0 ? ratesExalted
                : exaltedLinePrimary > 0 ? 1m / exaltedLinePrimary : 0m;
        }
        else
        {
            divinePerPrimary = ratesDivine;
            exaltedPerPrimary = ratesExalted;
        }

        if (root.TryGetProperty("lines", out var lines) && lines.ValueKind == JsonValueKind.Array)
        {
            foreach (var ln in lines.EnumerateArray())
            {
                string? id = ln.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                if (id is null || !names.TryGetValue(id, out var name)) continue;
                string key = NameNormalizer.Normalize(name);
                if (key.Length == 0) continue;

                if (!ln.TryGetProperty("primaryValue", out var pvEl) || pvEl.ValueKind != JsonValueKind.Number)
                {
                    if (!result.ContainsKey(key))
                        result[key] = new PriceEntry(name, 0m, 0m, HasMarketData: false);
                    continue;
                }

                decimal pvVal = pvEl.GetDecimal();
                decimal exalted = Math.Round(pvVal * exaltedPerPrimary, 2);
                decimal divine = Math.Round(pvVal * divinePerPrimary, 4);
                result[key] = new PriceEntry(name, exalted, divine, HasMarketData: true);
            }
        }

        decimal exaltedPerDivine = exaltedPerPrimary > 0 && divinePerPrimary > 0
            ? exaltedPerPrimary / divinePerPrimary
            : 0m;
        return (result, exaltedPerDivine);
    }

    private static void ApplyCustomOverrides(Dictionary<string, PriceEntry> dict, decimal exaltedPerDivine)
    {
        try
        {
            if (!File.Exists(AppPaths.CustomPricesFile)) return;
            using var doc = JsonDocument.Parse(File.ReadAllText(AppPaths.CustomPricesFile),
                new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return;

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                string key = NameNormalizer.Normalize(prop.Name);
                if (key.Length == 0) continue;

                decimal ex = 0m, div = 0m;
                if (prop.Value.ValueKind == JsonValueKind.Number)
                {
                    ex = prop.Value.GetDecimal();
                    div = exaltedPerDivine > 0 ? ex / exaltedPerDivine : 0m;
                }
                else if (prop.Value.ValueKind == JsonValueKind.Object)
                {
                    if (prop.Value.TryGetProperty("exalted", out var exEl)) ex = exEl.GetDecimal();
                    if (prop.Value.TryGetProperty("divine", out var dEl)) div = dEl.GetDecimal();
                    if (div == 0m && exaltedPerDivine > 0) div = ex / exaltedPerDivine;
                    if (ex == 0m && exaltedPerDivine > 0) ex = div * exaltedPerDivine;
                }
                dict[key] = new PriceEntry(prop.Name, ex, div, ex > 0 || div > 0);
            }
        }
        catch
        {
            // Invalid custom override file should never break normal prices.
        }
    }

    public static void EnsureCustomPricesTemplate()
    {
        AppPaths.EnsureDataDir();
        if (!File.Exists(AppPaths.CustomPricesFile))
        {
            File.WriteAllText(AppPaths.CustomPricesFile,
                "{\r\n  // Пример ручной цены (в Exalted или в виде { \"exalted\": ..., \"divine\": ... }):\r\n  // \"Mirror of Kalandra\": 150000\r\n}\r\n");
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _timer?.Dispose();
        _http.Dispose();
    }
}
