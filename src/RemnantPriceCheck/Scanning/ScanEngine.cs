using System.Drawing;
using System.IO;
using RemnantPriceCheck.Capture;
using RemnantPriceCheck.Game;
using RemnantPriceCheck.Ocr;
using RemnantPriceCheck.Pricing;

namespace RemnantPriceCheck.Scanning;

public sealed class ScanEngine
{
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

    private sealed class Slot
    {
        public double Y;
        public PricedRow Row = null!;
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

    private readonly List<Slot> _slots = new();
    private readonly List<FuzzyConfirm> _fuzzyConfirm = new();
    private bool _panelOpen;
    private DateTime _lastPlausibleUtc = DateTime.MinValue;

    public bool IsRunning => _loopTask is { IsCompleted: false };
    public bool DebugMode { get => _debugMode; set => _debugMode = value; }
    public string? LastStatusText { get; private set; }

    public event Action<OverlaySnapshot>? SnapshotReady;

    public ScanEngine(AppConfig config, PriceService prices, Action<string>? log = null)
    {
        _config = config;
        _prices = prices;
        _log = log ?? (_ => { });
    }

    public static void WriteActivity(string msg)
    {
        try
        {
            AppPaths.EnsureDataDir();
            File.AppendAllText(AppPaths.LogFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {msg}{Environment.NewLine}");
        }
        catch { }
    }

    public void Log(string msg)
    {
        WriteActivity(msg);
        _log(msg);
    }

    public Rectangle GetCurrentRegion()
    {
        if (_config.TrackGameWindowPosition && _config.RegionRelativeToClient &&
            _config.RefClientWidth > 0 && _config.RefClientHeight > 0)
        {
            IntPtr hwnd = GameWindow.FindGameWindow();
            var client = GameWindow.GetClientScreenRect(hwnd);
            if (client is { } rc)
            {
                double sx = Math.Clamp((double)rc.Width / _config.RefClientWidth, 0.5, 2.0);
                double sy = Math.Clamp((double)rc.Height / _config.RefClientHeight, 0.5, 2.0);
                int w = Math.Max(1, (int)Math.Round(_config.RegionWidth * sx));
                int h = Math.Max(1, (int)Math.Round(_config.RegionHeight * sy));
                int x = rc.Left + (int)Math.Round(_config.RelOffsetX * sx);
                int y = rc.Top + (int)Math.Round(_config.RelOffsetY * sy);
                return Rectangle.FromLTRB(x, y, x + w, y + h);
            }
        }
        return Rectangle.FromLTRB(_config.RegionX, _config.RegionY,
            _config.RegionX + _config.RegionWidth, _config.RegionY + _config.RegionHeight);
    }

    public void Start()
    {
        if (IsRunning) return;
        _dismissed = false;
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _loopTask = Task.Run(() => RunLoopAsync(token), token);
    }

    public void Stop()
    {
        _cts?.Cancel();
        _panelOpen = false;
        _slots.Clear();
        _fuzzyConfirm.Clear();
        SnapshotReady?.Invoke(new OverlaySnapshot(false, false, false, [], [], 0, "Остановлено"));
    }

    public void RequestDismiss()
    {
        _dismissed = true;
    }

    public void SaveDebugOcrImage(string path)
    {
        var img = _lastPreparedImage;
        if (img is not null) ImageProcessor.SavePng(img, path);
    }

    public bool HasDebugImage => _lastPreparedImage is not null;

    private async Task RunLoopAsync(CancellationToken ct)
    {
        Log($"Сканирование запущено (лига: {_prices.League})");
        string? pauseReasonLogged = null;

        while (!ct.IsCancellationRequested)
        {
            int delayMs = _panelOpen ? 150 : 300;
            try
            {
                IntPtr gameHwnd = GameWindow.FindGameWindow();
                if (_config.OnlyWhenGameForeground && gameHwnd != IntPtr.Zero && !GameWindow.IsForeground(gameHwnd))
                {
                    if (pauseReasonLogged != "fg")
                    {
                        pauseReasonLogged = "fg";
                        Log("Пауза: окно игры не в фокусе");
                    }
                    _panelOpen = false;
                    _slots.Clear();
                    SnapshotReady?.Invoke(new OverlaySnapshot(false, false, false, [], [], 0, "Пауза: PoE2 не в фокусе"));
                    await Task.Delay(350, ct);
                    continue;
                }

                Rectangle region = GetCurrentRegion();
                if (region.Width < 40 || region.Height < 40)
                {
                    LastStatusText = "Область не откалибрована — нажми F4";
                    SnapshotReady?.Invoke(new OverlaySnapshot(false, false, false, [], [], 0, LastStatusText));
                    await Task.Delay(500, ct);
                    continue;
                }

                pauseReasonLogged = null;
                if (_ocr is null || _ocrTag != _config.GameLanguageTag)
                {
                    _ocr = new OcrService(_config.GameLanguageTag);
                    _ocrTag = _config.GameLanguageTag;
                    Log($"OCR движок: {_ocr.ActiveLanguageTag} (доступны: {string.Join(", ", OcrService.GetInstalledLanguageTags())})");
                }

                if (_matcher is null || _matcherGen != _prices.Generation)
                {
                    _matcher = new PriceMatcher(_prices.Prices);
                    _matcherGen = _prices.Generation;
                    _fuzzyConfirm.Clear();
                }

                var raw = ScreenCapture.Capture(region.Left, region.Top, region.Width, region.Height);
                double brightness = ImageProcessor.MeanBrightness(raw);

                var (lines, prepared) = await _ocr.ScanRegionAsync(
                    raw, _config.LeftCropFraction, _config.RightTrimFraction, _config.InvertBeforeOcr, ct);
                _lastPreparedImage = prepared;

                var parsed = new List<ParsedRow>();
                foreach (var l in lines)
                {
                    var p = RowParser.ParseLine(l, _config.UseBracketCountAsQuantity);
                    if (p is not null) parsed.Add(p);
                }
                parsed = parsed.OrderBy(p => p.CenterY).ToList();

                var accepted = new List<PricedRow>();
                foreach (var p in parsed)
                {
                    var (entry, exact) = _matcher.Resolve(p.NormalizedName);
                    if (entry is null) continue;

                    if (!exact && entry.HasMarketData)
                    {
                        var nowUtc = DateTime.UtcNow;
                        var fc = _fuzzyConfirm.FirstOrDefault(c =>
                            Math.Abs(c.Y - p.CenterY) <= 18 && c.Key == entry.Name && (nowUtc - c.LastSeenUtc).TotalSeconds < 3);
                        if (fc is null)
                        {
                            _fuzzyConfirm.Add(new FuzzyConfirm { Y = p.CenterY, Key = entry.Name, Count = 1, LastSeenUtc = nowUtc });
                            continue; // first fuzzy read: confirm next pass before showing
                        }
                        fc.Count++;
                        fc.Y = p.CenterY;
                        fc.LastSeenUtc = nowUtc;
                    }

                    accepted.Add(new PricedRow(
                        p.CenterY, p.RawText, entry.Name,
                        entry.Exalted, entry.Divine, entry.HasMarketData,
                        exact, p.Multiplier, p.MultiplierExplicit));
                }

                var now = DateTime.UtcNow;
                _fuzzyConfirm.RemoveAll(c => (now - c.LastSeenUtc).TotalSeconds > 3);

                bool plausibleList = parsed.Count >= 2 && brightness < 145;
                if (!_panelOpen)
                {
                    bool canOpen = plausibleList && _prices.ItemCount > 0 && accepted.Count >= 1;
                    if (canOpen)
                    {
                        _panelOpen = true;
                        _lastPlausibleUtc = now;
                        Log($"Панель обнаружена: строк OCR={parsed.Count}, с ценой={accepted.Count}, яркость={brightness:F0}");
                    }
                }
                else
                {
                    if (accepted.Count >= 1)
                        _lastPlausibleUtc = now;

                    if ((now - _lastPlausibleUtc).TotalSeconds > 1.4)
                    {
                        _panelOpen = false;
                        _dismissed = false; // re-arm after panel closes so next open shows prices
                        _slots.Clear();
                        _fuzzyConfirm.Clear();
                        Log("Панель закрыта");
                    }
                }

                List<PricedRow> visibleRows = new();
                if (_panelOpen)
                {
                    var usedSlots = new HashSet<Slot>();
                    foreach (var row in accepted.OrderBy(r => r.CenterY))
                    {
                        Slot? slot = _slots.FirstOrDefault(s =>
                            !usedSlots.Contains(s) && Math.Abs(s.Y - row.CenterY) <= 16);
                        if (slot is null)
                        {
                            slot = new Slot { Y = row.CenterY, Row = row, LastSeenUtc = now };
                            _slots.Add(slot);
                        }
                        else
                        {
                            if (slot.Row.MatchedName != row.MatchedName)
                            {
                                slot.RememberedMult = 1;
                                slot.MultRememberedUntilUtc = DateTime.MinValue;
                            }
                            int mult = row.Multiplier;
                            bool multExplicit = row.MultiplierExplicit;
                            if (multExplicit && mult > 1)
                            {
                                slot.RememberedMult = mult;
                                slot.MultRememberedUntilUtc = now.AddSeconds(4);
                            }
                            else if (!multExplicit && now < slot.MultRememberedUntilUtc)
                            {
                                mult = slot.RememberedMult;
                                multExplicit = true;
                            }
                            slot.Row = row with
                            {
                                Multiplier = mult,
                                MultiplierExplicit = multExplicit,
                            };
                            slot.Y = Math.Round(slot.Y * 0.5 + row.CenterY * 0.5);
                            slot.LastSeenUtc = now;
                        }
                        usedSlots.Add(slot);
                    }
                    _slots.RemoveAll(s => (now - s.LastSeenUtc).TotalMilliseconds > 650);
                    visibleRows = _slots.OrderBy(s => s.Y)
                        .Select(s => s.Row with { CenterY = (int)Math.Round(s.Y) })
                        .ToList();
                }

                bool visible = _panelOpen && !_dismissed;
                bool reading = visible && visibleRows.Count == 0;
                string status = _dismissed && _panelOpen ? "Скрыто (F6) до закрытия панели"
                    : reading ? "Чтение наград…"
                    : _panelOpen ? $"Строк с ценой: {visibleRows.Count}"
                    : $"Ожидание панели Remnant (OCR: {parsed.Count}, ярк: {brightness:F0})";
                LastStatusText = status;

                SnapshotReady?.Invoke(new OverlaySnapshot(
                    visible, _panelOpen, reading, visibleRows,
                    _debugMode ? lines : [], brightness, status));
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                Log($"Ошибка сканирования: {ex.GetType().Name}: {ex.Message}");
                _panelOpen = false;
                _slots.Clear();
                SnapshotReady?.Invoke(new OverlaySnapshot(false, false, false, [], [], 0, "Ошибка: " + ex.Message));
                delayMs = 1000;
            }

            try { await Task.Delay(delayMs, ct); }
            catch (OperationCanceledException) { break; }
        }
        Log("Сканирование остановлено");
    }
}
