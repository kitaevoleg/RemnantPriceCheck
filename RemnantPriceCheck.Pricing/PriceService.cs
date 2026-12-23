using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RemnantPriceCheck.Pricing;

public sealed class PriceService : IDisposable
{
	private static readonly string[] Categories = new string[12]
	{
		"Currency", "Runes", "Expedition", "Verisium", "UncutGems", "Essences", "SoulCores", "Ritual", "Idols", "Fragments",
		"Breach", "Delirium"
	};

	private static readonly string BrowserUserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36";

	private readonly HttpClient _http;

	private readonly CancellationTokenSource _cts = new CancellationTokenSource();

	private Timer? _timer;

	private string _league = "Conquerors of Wraeclast";

	private IReadOnlyDictionary<string, PriceEntry> _prices = new ReadOnlyDictionary<string, PriceEntry>(new Dictionary<string, PriceEntry>());

	private int _generation;

	public static readonly TimeSpan NormalInterval = TimeSpan.FromMinutes(30L);

	public static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(30L);

	private readonly object _gate = new object();

	private long _request;

	public decimal ExaltedPerDivine { get; private set; }

    public IReadOnlyDictionary<string, PriceEntry> Prices => _prices;

	public int Generation => Volatile.Read(in _generation);

	public DateTime? LastFetchedAt { get; private set; }

	public int ItemCount => _prices.Count;

	public string League => _league;

	public event Action? PricesUpdated;

	public event Action<string>? FetchFailed;

	public PriceService(HttpClient? http = null)
	{
		_http = http ?? new HttpClient(new SocketsHttpHandler
		{
			ConnectTimeout = TimeSpan.FromSeconds(10L),
			ConnectCallback = HappyEyeballsConnectAsync,
			PooledConnectionLifetime = TimeSpan.FromMinutes(10L)
		}, disposeHandler: true)
		{
			Timeout = TimeSpan.FromSeconds(18L)
		};
		_http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", BrowserUserAgent);
	}

	private static async ValueTask<Stream> HappyEyeballsConnectAsync(SocketsHttpConnectionContext context, CancellationToken ct)
	{
		IPAddress[] array = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
		if (array.Length == 0)
		{
			throw new SocketException(11001);
		}
		List<IPAddress> list = array.OrderBy((IPAddress a) => (a.AddressFamily != AddressFamily.InterNetwork) ? 1 : 0).ToList();
		CancellationTokenSource raceCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
		try
		{
			List<Task<(Socket Socket, NetworkStream Stream)>> tasks = new List<Task<(Socket, NetworkStream)>>();
			for (int num = 0; num < list.Count; num++)
			{
				IPAddress addr = list[num];
				int delayMs = num * 200;
				tasks.Add(Task.Run(async () =>
				{
					if (delayMs > 0)
					{
						await Task.Delay(delayMs, raceCts.Token).ConfigureAwait(continueOnCapturedContext: false);
					}
					Socket socket = new Socket(addr.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
					{
						NoDelay = true
					};
					try
					{
						await socket.ConnectAsync(addr, context.DnsEndPoint.Port, raceCts.Token).ConfigureAwait(continueOnCapturedContext: false);
						return (socket: socket, new NetworkStream(socket, ownsSocket: true));
					}
					catch
					{
						socket.Dispose();
						throw;
					}
				}, raceCts.Token));
			}
			Exception ex = null;
			while (tasks.Count > 0)
			{
				Task<(Socket, NetworkStream)> task = await Task.WhenAny(tasks).ConfigureAwait(continueOnCapturedContext: false);
				tasks.Remove(task);
				try
				{
					NetworkStream item = (await task.ConfigureAwait(continueOnCapturedContext: false)).Item2;
					raceCts.Cancel();
					return item;
				}
				catch (Exception ex2)
				{
					ex = ex2;
				}
			}
			throw ex ?? new SocketException(10060);
		}
		finally
		{
			if (raceCts != null)
			{
				((IDisposable)raceCts).Dispose();
			}
		}
	}

	public async Task<List<string>> FetchLeaguesAsync(CancellationToken ct = default(CancellationToken))
	{
		_ = 1;
		try
		{
			using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
			timeoutCts.CancelAfter(TimeSpan.FromSeconds(8L));
			ct = timeoutCts.Token;
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, "https://poe.ninja/poe2/api/data/index-state");
			using HttpResponseMessage resp = await _http.SendAsync(req, ct);
			resp.EnsureSuccessStatusCode();
			using JsonDocument jsonDocument = JsonDocument.Parse(await resp.Content.ReadAsStreamAsync(ct));
			List<string> list = new List<string>();
			if (jsonDocument.RootElement.TryGetProperty("economyLeagues", out var value) && value.ValueKind == JsonValueKind.Array)
			{
				foreach (JsonElement item in value.EnumerateArray())
				{
					if (!item.TryGetProperty("isPrivate", out var value2) || value2.ValueKind != JsonValueKind.True)
					{
						string text = (item.TryGetProperty("name", out var value3) ? value3.GetString() : null);
						if (!string.IsNullOrWhiteSpace(text) && !list.Contains(text))
						{
							list.Add(text);
						}
					}
				}
			}
			if (list.Count > 0)
			{
				return list;
			}
		}
		catch (Exception)
		{
		}
		return new List<string>(4) { "Conquerors of Wraeclast", "HC Conquerors of Wraeclast", "Standard", "Hardcore" };
	}

	public Task<bool> FetchNowAsync(string league, CancellationToken ct = default(CancellationToken))
	{
		lock (_gate)
		{
			if (_cts.IsCancellationRequested)
			{
				return Task.FromResult(result: false);
			}
			_timer?.Dispose();
			if (_league != league)
			{
				_league = league;
				_prices = new Dictionary<string, PriceEntry>();
				LastFetchedAt = null;
                ExaltedPerDivine = 0;
				Interlocked.Increment(ref _generation);
			}
			return FetchAndPublishAsync(league, ++_request, ct);
		}
	}

	private async Task<bool> FetchAndPublishAsync(string league, long request, CancellationToken token)
	{
		using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(token, _cts.Token);
		CancellationToken ct = linked.Token;
		bool complete = false;
		try
		{
			string slug = league.Replace(" ", "").ToLowerInvariant();
			List<Task<(Dictionary<string, PriceEntry> Items, decimal ExaltedPerDivine)>> tasks = Categories.Select((string c) => FetchCategoryAsync(league, slug, c, ct)).ToList();
			try
			{
				await Task.WhenAll(tasks);
			}
			catch when (!ct.IsCancellationRequested && tasks.Any((Task<(Dictionary<string, PriceEntry> Items, decimal ExaltedPerDivine)> t) => t.IsCompletedSuccessfully))
			{
			}
			ct.ThrowIfCancellationRequested();
			List<(Dictionary<string, PriceEntry>, decimal)> list = (from t in tasks
				where t.IsCompletedSuccessfully
				select t.Result).ToList();
			Dictionary<string, PriceEntry> dictionary = new Dictionary<string, PriceEntry>(StringComparer.Ordinal);
			decimal exaltedPerDivine = 0m;
			foreach (var item in list)
			{
				if (item.Item2 > 0m)
				{
					exaltedPerDivine = item.Item2;
				}
				foreach (var (key, priceEntry2) in item.Item1)
				{
					if (!dictionary.TryGetValue(key, out var value) || (!value.HasMarketData && priceEntry2.HasMarketData))
					{
						dictionary[key] = priceEntry2;
					}
				}
			}
			if (dictionary.Count == 0)
			{
				throw new InvalidOperationException("Нет цен для лиги " + league);
			}
			if (dictionary.TryGetValue("divine orb", out var divine) && divine.Exalted > 0) exaltedPerDivine = divine.Exalted;
            ApplyCustomOverrides(dictionary, exaltedPerDivine);
			lock (_gate)
			{
				if (request != _request || ct.IsCancellationRequested)
				{
					return false;
				}
				ExaltedPerDivine = exaltedPerDivine;
                _prices = new ReadOnlyDictionary<string, PriceEntry>(dictionary);
				Interlocked.Increment(ref _generation);
				LastFetchedAt = DateTime.Now;
				complete = list.Count == tasks.Count;
			}
			if (complete)
			{
				PricesUpdated?.Invoke();
			}
			else
			{
				FetchFailed?.Invoke($"Загружено категорий: {list.Count}/{tasks.Count}. Повтор через 30 с.");
			}
			return complete;
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
			return false;
		}
		catch (Exception ex2)
		{
			if (request != Interlocked.Read(in _request))
			{
				return false;
			}
			FetchFailed?.Invoke("Ошибка загрузки цен poe.ninja: " + ex2.Message);
			return false;
		}
		finally
		{
			lock (_gate)
			{
				if (request == _request && !_cts.IsCancellationRequested)
				{
					_timer = new Timer((object? state) =>
					{
						lock (_gate)
						{
							if (request == _request)
							{
								FetchNowAsync(league);
							}
						}
					}, null, complete ? NormalInterval : RetryInterval, Timeout.InfiniteTimeSpan);
				}
			}
		}
	}

	private async Task<(Dictionary<string, PriceEntry> Items, decimal ExaltedPerDivine)> FetchCategoryAsync(string league, string slug, string category, CancellationToken ct)
	{
		string requestUri = "https://poe.ninja/poe2/api/economy/exchange/current/overview?league=" + Uri.EscapeDataString(league) + "&type=" + category;
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, requestUri);
		req.Headers.TryAddWithoutValidation("Referer", "https://poe.ninja/poe2/economy/" + slug + "/" + category.ToLowerInvariant());
		using HttpResponseMessage resp = await _http.SendAsync(req, ct);
		if (!resp.IsSuccessStatusCode)
		{
			throw new HttpRequestException($"{category}: HTTP {(int)resp.StatusCode}");
		}
		return ParseOverview(await resp.Content.ReadAsStringAsync(ct));
	}

	public static (Dictionary<string, PriceEntry> Items, decimal ExaltedPerDivine) ParseOverview(string json)
	{
		Dictionary<string, PriceEntry> dictionary = new Dictionary<string, PriceEntry>(StringComparer.Ordinal);
		using JsonDocument jsonDocument = JsonDocument.Parse(json);
		JsonElement rootElement = jsonDocument.RootElement;
		Dictionary<string, string> dictionary2 = new Dictionary<string, string>(StringComparer.Ordinal);
		if (rootElement.TryGetProperty("items", out var value) && value.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement item2 in value.EnumerateArray())
			{
				string text = (item2.TryGetProperty("id", out var value2) ? value2.GetString() : null);
				string text2 = (item2.TryGetProperty("name", out var value3) ? value3.GetString() : null);
				if (text != null && text2 != null)
				{
					dictionary2[text] = text2;
				}
			}
		}
		string text3 = "divine";
		decimal num = 0m;
		decimal num2 = 0m;
		if (rootElement.TryGetProperty("core", out var value4) && value4.ValueKind == JsonValueKind.Object)
		{
			if (value4.TryGetProperty("primary", out var value5) && value5.ValueKind == JsonValueKind.String)
			{
				text3 = value5.GetString() ?? "divine";
			}
			if (value4.TryGetProperty("rates", out var value6) && value6.ValueKind == JsonValueKind.Object)
			{
				if (value6.TryGetProperty("exalted", out var value7))
				{
					num = value7.GetDecimal();
				}
				if (value6.TryGetProperty("divine", out var value8))
				{
					num2 = value8.GetDecimal();
				}
			}
		}
		decimal num3 = 0m;
		decimal num4 = 0m;
		if (rootElement.TryGetProperty("lines", out var value9) && value9.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement item3 in value9.EnumerateArray())
			{
				string? obj = (item3.TryGetProperty("id", out var value10) ? value10.GetString() : null);
				decimal num5 = ((item3.TryGetProperty("primaryValue", out var value11) && value11.ValueKind == JsonValueKind.Number) ? value11.GetDecimal() : 0m);
				if (obj == "exalted")
				{
					num3 = num5;
				}
				if (obj == "divine")
				{
					num4 = num5;
				}
			}
		}
		decimal num6;
		decimal num7;
		if (text3 == "exalted")
		{
			num6 = 1m;
			num7 = ((num2 > 0m) ? num2 : num4);
		}
		else if (text3 == "divine")
		{
			num7 = 1m;
			if (num > 0m)
			{
				num6 = num;
			}
			else
			{
				num6 = ((num3 > 0m) ? (1m / num3) : 0m);
			}
		}
		else
		{
			num7 = num2;
			num6 = num;
		}
		if (rootElement.TryGetProperty("lines", out var value12) && value12.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement item4 in value12.EnumerateArray())
			{
				string text4 = (item4.TryGetProperty("id", out var value13) ? value13.GetString() : null);
				if (text4 == null || !dictionary2.TryGetValue(text4, out var value14))
				{
					continue;
				}
				string text5 = NameNormalizer.Normalize(value14);
				if (text5.Length == 0)
				{
					continue;
				}
				if (!item4.TryGetProperty("primaryValue", out var value15) || value15.ValueKind != JsonValueKind.Number)
				{
					if (!dictionary.ContainsKey(text5))
					{
						dictionary[text5] = new PriceEntry(value14, 0m, 0m, HasMarketData: false);
					}
				}
				else
				{
					decimal num8 = value15.GetDecimal();
					decimal exalted = num8 * num6;
					decimal divine = num8 * num7;
					dictionary[text5] = new PriceEntry(value14, exalted, divine);
				}
			}
		}
		decimal item = ((num6 > 0m && num7 > 0m) ? (num6 / num7) : 0m);
		return (Items: dictionary, ExaltedPerDivine: item);
	}

	private static void ApplyCustomOverrides(Dictionary<string, PriceEntry> dict, decimal exaltedPerDivine)
	{
		try
		{
			if (!File.Exists(AppPaths.CustomPricesFile))
			{
				return;
			}
			using JsonDocument jsonDocument = JsonDocument.Parse(File.ReadAllText(AppPaths.CustomPricesFile), new JsonDocumentOptions
			{
				CommentHandling = JsonCommentHandling.Skip,
				AllowTrailingCommas = true
			});
			if (jsonDocument.RootElement.ValueKind != JsonValueKind.Object)
			{
				return;
			}
			foreach (JsonProperty item in jsonDocument.RootElement.EnumerateObject())
			{
				string text = NameNormalizer.Normalize(item.Name);
				if (text.Length == 0)
				{
					continue;
				}
				decimal num = 0m;
				decimal num2 = 0m;
				if (item.Value.ValueKind == JsonValueKind.Number)
				{
					num = item.Value.GetDecimal();
					num2 = ((exaltedPerDivine > 0m) ? (num / exaltedPerDivine) : 0m);
				}
				else if (item.Value.ValueKind == JsonValueKind.Object)
				{
					if (item.Value.TryGetProperty("exalted", out var value))
					{
						num = value.GetDecimal();
					}
					if (item.Value.TryGetProperty("divine", out var value2))
					{
						num2 = value2.GetDecimal();
					}
					if (num2 == 0m && exaltedPerDivine > 0m)
					{
						num2 = num / exaltedPerDivine;
					}
					if (num == 0m && exaltedPerDivine > 0m)
					{
						num = num2 * exaltedPerDivine;
					}
				}
				dict[text] = new PriceEntry(item.Name, num, num2, num > 0m || num2 > 0m);
			}
		}
		catch
		{
		}
	}

	public static void EnsureCustomPricesTemplate()
	{
		AppPaths.EnsureDataDir();
		if (!File.Exists(AppPaths.CustomPricesFile))
		{
			File.WriteAllText(AppPaths.CustomPricesFile, "{\r\n  // Пример ручной цены (в Exalted или в виде { \"exalted\": ..., \"divine\": ... }):\r\n  // \"Mirror of Kalandra\": 150000\r\n}\r\n");
		}
	}

	public void Dispose()
	{
		_cts.Cancel();
		lock (_gate)
		{
			_timer?.Dispose();
		}
		_http.Dispose();
	}
}

