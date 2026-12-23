using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RemnantPriceCheck.Capture;
using RemnantPriceCheck.Game;
using RemnantPriceCheck.Ocr;
using RemnantPriceCheck.Pricing;

namespace RemnantPriceCheck.Scanning;

public sealed class ScanEngine
{
	private sealed class Slot
	{
		public double Y;

		public PricedRow Row;

		public DateTime LastSeenUtc;

		public int RememberedMult = 1;

		public DateTime MultRememberedUntilUtc;
	}

	private sealed class FuzzyConfirm
	{
		public int Y;

		public string Key = "";

		public int Count;

		public DateTime LastSeenUtc;
	}

	private readonly AppConfig _config;

	private readonly PriceService _prices;

	private readonly Action<string> _log;

	private CancellationTokenSource? _cts;

	private Task? _loopTask;

	private OcrService? _ocr;

	private string _ocrTag = "";

	private PriceMatcher? _matcher;

	private int _matcherGen = -1;

	private volatile bool _dismissed;

	private volatile bool _debugMode;

	private BgraImage? _lastPreparedImage;

	private readonly List<Slot> _slots = new List<Slot>();

	private readonly List<FuzzyConfirm> _fuzzyConfirm = new List<FuzzyConfirm>();

	public volatile bool DemoActive;
    private bool _panelOpen;

	private DateTime _lastPlausibleUtc = DateTime.MinValue;

	public bool IsRunning
	{
		get
		{
			Task loopTask = _loopTask;
			if (loopTask != null)
			{
				return !loopTask.IsCompleted;
			}
			return false;
		}
	}

	public bool DebugMode
	{
		get
		{
			return _debugMode;
		}
		set
		{
			_debugMode = value;
		}
	}

	public string? LastStatusText { get; private set; }

	public bool HasDebugImage => (object)_lastPreparedImage != null;

	public event Action<OverlaySnapshot>? SnapshotReady;

	public ScanEngine(AppConfig config, PriceService prices, Action<string>? log = null)
	{
		_config = config;
		_prices = prices;
		_log = log ?? ((Action<string>)((string _) =>
		{
		}));
	}

	public static void WriteActivity(string msg)
	{
		try
		{
			AppPaths.EnsureDataDir();
			File.AppendAllText(AppPaths.LogFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {msg}{Environment.NewLine}");
		}
		catch
		{
		}
	}

	public void Log(string msg)
	{
		WriteActivity(msg);
		_log(msg);
	}

	public Rectangle GetCurrentRegion()
	{
		if (_config.TrackGameWindowPosition && _config.RegionRelativeToClient && _config.RefClientWidth > 0 && _config.RefClientHeight > 0)
		{
			Rectangle? clientScreenRect = GameWindow.GetClientScreenRect(GameWindow.FindGameWindow());
			if (clientScreenRect.HasValue)
			{
				Rectangle valueOrDefault = clientScreenRect.GetValueOrDefault();
				double num = Math.Clamp((double)valueOrDefault.Width / (double)_config.RefClientWidth, 0.5, 2.0);
				double num2 = Math.Clamp((double)valueOrDefault.Height / (double)_config.RefClientHeight, 0.5, 2.0);
				int num3 = Math.Max(1, (int)Math.Round((double)_config.RegionWidth * num));
				int num4 = Math.Max(1, (int)Math.Round((double)_config.RegionHeight * num2));
				int num5 = valueOrDefault.Left + (int)Math.Round((double)_config.RelOffsetX * num);
				int num6 = valueOrDefault.Top + (int)Math.Round((double)_config.RelOffsetY * num2);
				return Rectangle.FromLTRB(num5, num6, num5 + num3, num6 + num4);
			}
		}
		return Rectangle.FromLTRB(_config.RegionX, _config.RegionY, _config.RegionX + _config.RegionWidth, _config.RegionY + _config.RegionHeight);
	}

	public void Start()
	{
		if (!IsRunning)
		{
			_dismissed = false;
			_cts?.Dispose();
			_cts = new CancellationTokenSource();
			CancellationToken token = _cts.Token;
			_loopTask = Task.Run(() => RunLoopAsync(token), token);
		}
	}

	public void Stop()
	{
		_cts?.Cancel();
		_panelOpen = false;
		_slots.Clear();
		_fuzzyConfirm.Clear();
		SnapshotReady?.Invoke(new OverlaySnapshot(Visible: false, PanelOpen: false, Reading: false, Array.Empty<PricedRow>(), Array.Empty<OcrLineBox>(), 0.0, "Остановлено"));
	}

	public void RequestDismiss()
	{
		_dismissed = true;
	}

	public void SaveDebugOcrImage(string path)
	{
		BgraImage lastPreparedImage = _lastPreparedImage;
		if ((object)lastPreparedImage != null)
		{
			ImageProcessor.SavePng(lastPreparedImage, path);
		}
	}

	private async Task RunLoopAsync(CancellationToken ct)
	{
		Log("Сканирование запущено (лига: " + _prices.League + ")");
		string pauseReasonLogged = null;
		while (!ct.IsCancellationRequested)
		{
			int delayMs = (_panelOpen ? 150 : 300);
			try
			{
				nint num = GameWindow.FindGameWindow();
				if (_config.OnlyWhenGameForeground && num != IntPtr.Zero && !GameWindow.IsForeground(num))
				{
					if (pauseReasonLogged != "fg")
					{
						pauseReasonLogged = "fg";
						Log("Пауза: окно игры не в фокусе");
					}
					_panelOpen = false;
					_slots.Clear();
					SnapshotReady?.Invoke(new OverlaySnapshot(Visible: false, PanelOpen: false, Reading: false, Array.Empty<PricedRow>(), Array.Empty<OcrLineBox>(), 0.0, "Пауза: PoE2 не в фокусе"));
					await Task.Delay(350, ct);
					continue;
				}
				Rectangle currentRegion = GetCurrentRegion();
				if (currentRegion.Width < 40 || currentRegion.Height < 40)
				{
					LastStatusText = "Область не откалибрована — нажми F4";
					SnapshotReady?.Invoke(new OverlaySnapshot(Visible: false, PanelOpen: false, Reading: false, Array.Empty<PricedRow>(), Array.Empty<OcrLineBox>(), 0.0, LastStatusText));
					await Task.Delay(500, ct);
					continue;
				}
				pauseReasonLogged = null;
				if (_ocr == null || _ocrTag != _config.GameLanguageTag)
				{
					_ocr = new OcrService(_config.GameLanguageTag);
					_ocrTag = _config.GameLanguageTag;
					Log($"OCR движок: {_ocr.ActiveLanguageTag} (доступны: {string.Join(", ", OcrService.GetInstalledLanguageTags())})");
				}
				if (_matcher == null || _matcherGen != _prices.Generation)
				{
					_matcherGen = _prices.Generation;
					_matcher = new PriceMatcher(_prices.Prices);
					_slots.Clear();
					_fuzzyConfirm.Clear();
				}
				BgraImage bgraImage = ScreenCapture.Capture(currentRegion.Left, currentRegion.Top, currentRegion.Width, currentRegion.Height);
				double brightness = ImageProcessor.MeanBrightness(bgraImage);
                bool demo = DemoActive;
                var bands = RewardPanel.Rows(bgraImage);
                if (!demo && bands.Count == 0)
                {
                    _panelOpen = _dismissed = false;
                    _slots.Clear();
                    _fuzzyConfirm.Clear();
                    LastStatusText = "Ожидание окна выбора наград";
                    SnapshotReady?.Invoke(new OverlaySnapshot(false, false, false, Array.Empty<PricedRow>(), Array.Empty<OcrLineBox>(), brightness, LastStatusText));
                    goto IL_0cde;
                }
				(IReadOnlyList<OcrLineBox>, BgraImage) tuple = await _ocr.ScanRegionAsync(bgraImage, _config.LeftCropFraction, _config.RightTrimFraction, _config.InvertBeforeOcr, ct);
				IReadOnlyList<OcrLineBox> item = tuple.Item1;
				BgraImage item2 = tuple.Item2;
				_lastPreparedImage = item2;
				List<ParsedRow> list = new List<ParsedRow>();
				foreach (OcrLineBox item3 in item)
				{
					if (!demo && !bands.Any(b => item3.CenterY >= b.Top && item3.CenterY <= b.Bottom)) continue;
                    ParsedRow parsedRow = RowParser.ParseLine(item3, _config.UseBracketCountAsQuantity);
					if ((object)parsedRow != null)
					{
						if (!demo && bands.Count == 1 && (!parsedRow.MultiplierExplicit || item3.CenterY < (bands[0].Top + bands[0].Bottom)/2.0)) continue;
                        list.Add(parsedRow);
					}
				}
				list = list.OrderBy((ParsedRow parsedRow2) => parsedRow2.CenterY).ToList();
				List<PricedRow> list2 = new List<PricedRow>();
				foreach (ParsedRow p in list)
				{
					var (entry, flag) = _matcher.Resolve(p.NormalizedName);
					if ((object)entry == null)
					{
						continue;
					}
					if (!flag && entry.HasMarketData)
					{
						DateTime nowUtc = DateTime.UtcNow;
						FuzzyConfirm fuzzyConfirm = _fuzzyConfirm.FirstOrDefault((FuzzyConfirm c) => Math.Abs(c.Y - p.CenterY) <= 18 && c.Key == entry.Name && (nowUtc - c.LastSeenUtc).TotalSeconds < 3.0);
						if (fuzzyConfirm == null)
						{
							_fuzzyConfirm.Add(new FuzzyConfirm
							{
								Y = p.CenterY,
								Key = entry.Name,
								Count = 1,
								LastSeenUtc = nowUtc
							});
							continue;
						}
						fuzzyConfirm.Count++;
						fuzzyConfirm.Y = p.CenterY;
						fuzzyConfirm.LastSeenUtc = nowUtc;
					}
					list2.Add(new PricedRow(p.CenterY, p.RawText, entry.Name, entry.Exalted, entry.Divine, entry.HasMarketData, flag, p.Multiplier, p.MultiplierExplicit));
				}
				DateTime now = DateTime.UtcNow;
				_fuzzyConfirm.RemoveAll((FuzzyConfirm c) => (now - c.LastSeenUtc).TotalSeconds > 3.0);
				bool flag2 = list2.Any(r => r.HasPrice);
				if (!_panelOpen)
				{
					if (flag2 && _prices.ItemCount > 0 && list2.Count >= 1)
					{
						_panelOpen = true;
						_lastPlausibleUtc = now;
						Log($"Панель обнаружена: строк OCR={list.Count}, с ценой={list2.Count}, яркость={brightness:F0}");
					}
				}
				else
				{
					if (list2.Count >= 1)
					{
						_lastPlausibleUtc = now;
					}
					if ((now - _lastPlausibleUtc).TotalSeconds > 1.4)
					{
						_panelOpen = false;
						_dismissed = false;
						_slots.Clear();
						_fuzzyConfirm.Clear();
						Log("Панель закрыта");
					}
				}
				List<PricedRow> list3 = new List<PricedRow>();
				if (_panelOpen)
				{
					HashSet<Slot> usedSlots = new HashSet<Slot>();
					foreach (PricedRow row in list2.OrderBy((PricedRow r) => r.CenterY))
					{
						Slot slot = _slots.FirstOrDefault((Slot s) => !usedSlots.Contains(s) && Math.Abs(s.Y - (double)row.CenterY) <= 16.0);
						if (slot == null)
						{
							slot = new Slot
							{
								Y = row.CenterY,
								Row = row,
								LastSeenUtc = now
							};
							if (row.MultiplierExplicit)
							{
								slot.RememberedMult = row.Multiplier;
								slot.MultRememberedUntilUtc = now.AddMilliseconds(600.0);
							}
							_slots.Add(slot);
						}
						else
						{
							if (slot.Row.MatchedName != row.MatchedName)
							{
								slot.RememberedMult = 1;
								slot.MultRememberedUntilUtc = DateTime.MinValue;
							}
							int num2 = row.Multiplier;
							bool flag3 = row.MultiplierExplicit;
							if (flag3)
							{
								slot.RememberedMult = num2;
								slot.MultRememberedUntilUtc = now.AddMilliseconds(600.0);
							}
							else if (!flag3 && now < slot.MultRememberedUntilUtc)
							{
								num2 = slot.RememberedMult;
								flag3 = true;
							}
							slot.Row = row with
							{
								Multiplier = num2,
								MultiplierExplicit = flag3
							};
							slot.Y = Math.Round(slot.Y * 0.5 + (double)row.CenterY * 0.5);
							slot.LastSeenUtc = now;
						}
						usedSlots.Add(slot);
					}
					_slots.RemoveAll((Slot s) => (now - s.LastSeenUtc).TotalMilliseconds > 650.0);
					list3 = (from s in _slots
						orderby s.Y
						select s.Row with
						{
							CenterY = (int)Math.Round(s.Y)
						}).ToList();
				}
				if (_matcherGen != _prices.Generation)
				{
					continue;
				}
				bool flag4 = _panelOpen && !_dismissed;
				bool flag5 = flag4 && list3.Count == 0;
				string statusText = (LastStatusText = ((_dismissed && _panelOpen) ? "Скрыто (F6) до закрытия панели" : (flag5 ? "Чтение наград…" : (_panelOpen ? $"Строк с ценой: {list3.Count}" : $"Ожидание панели Remnant (OCR: {list.Count}, ярк: {brightness:F0})"))));
				Action<OverlaySnapshot>? action = SnapshotReady;
				if (action != null)
				{
					bool visible = flag4;
					bool panelOpen = _panelOpen;
					bool reading = flag5;
					List<PricedRow> rows = list3;
					IReadOnlyList<OcrLineBox> debugLines;
					if (!_debugMode)
					{
						IReadOnlyList<OcrLineBox> readOnlyList = Array.Empty<OcrLineBox>();
						debugLines = readOnlyList;
					}
					else
					{
						debugLines = item;
					}
					action(new OverlaySnapshot(visible, panelOpen, reading, rows, debugLines, brightness, statusText));
				}
				goto IL_0cde;
			}
			catch (OperationCanceledException) when (ct.IsCancellationRequested)
			{
				break;
			}
			catch (Exception ex2)
			{
				Log("Ошибка сканирования: " + ex2.GetType().Name + ": " + ex2.Message);
				_panelOpen = false;
				_slots.Clear();
				SnapshotReady?.Invoke(new OverlaySnapshot(Visible: false, PanelOpen: false, Reading: false, Array.Empty<PricedRow>(), Array.Empty<OcrLineBox>(), 0.0, "Ошибка: " + ex2.Message));
				delayMs = 1000;
				goto IL_0cde;
			}
			IL_0cde:
			try
			{
				await Task.Delay(delayMs, ct);
			}
			catch (OperationCanceledException)
			{
				break;
			}
		}
		Log("Сканирование остановлено");
	}
}


