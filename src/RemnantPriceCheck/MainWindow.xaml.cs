using System.Diagnostics;
using Color = System.Windows.Media.Color;
using Rectangle = System.Drawing.Rectangle;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using RemnantPriceCheck.Game;
using RemnantPriceCheck.Hotkeys;
using RemnantPriceCheck.Pricing;
using RemnantPriceCheck.Scanning;
using RemnantPriceCheck.Ui;

namespace RemnantPriceCheck;

public partial class MainWindow : Window
{
    private readonly AppConfig _config;
    private readonly PriceService _prices;
    private readonly ScanEngine _engine;
    private readonly OverlayWindow _overlay;
    private HotkeyManager? _hotkeys;
    private DemoPanelWindow? _demo;
    private bool _uiReady;
    private bool _initialPriceFetchStarted;

    public MainWindow(AppConfig config, PriceService prices, ScanEngine engine, OverlayWindow overlay)
    {
        _config = config;
        _prices = prices;
        _engine = engine;
        _overlay = overlay;

        InitializeComponent();
        LoadConfigToUi();

        _engine.SnapshotReady += OnEngineSnapshot;
        _prices.PricesUpdated += () => UpdatePricesLabel(true);
        _prices.FetchFailed += msg => Dispatcher.BeginInvoke(() =>
        {
            PricesInfo.Text = "Цены: " + msg;
            PricesInfo.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x90, 0x90));
            AppendLog("poe.ninja: " + msg);
        });
        _engine.Log("Окно программы запущено");

        Loaded += (_, _) =>
        {
            _overlay.Show();
            _overlay.SyncBounds();
            if (!_initialPriceFetchStarted)
            {
                _initialPriceFetchStarted = true;
                _ = InitPricesAsync();
            }
        };
        SourceInitialized += (_, _) =>
        {
            _hotkeys = new HotkeyManager(this);
            _hotkeys.HotkeyPressed += OnHotkey;
        };
        Closed += (_, _) =>
        {
            _hotkeys?.Dispose();
            _engine.Stop();
            _prices.Dispose();
            _overlay.Close();
        };
    }

    private void LoadConfigToUi()
    {
        _uiReady = false;
        LeagueBox.Text = _config.LeagueName;
        foreach (ComboBoxItem item in LangBox.Items)
        {
            if ((string)item.Tag == _config.GameLanguageTag)
            {
                LangBox.SelectedItem = item;
                break;
            }
        }
        if (LangBox.SelectedItem is null) LangBox.SelectedIndex = 0;

        IconCropSlider.Value = _config.LeftCropFraction * 100;
        IconCropLabel.Text = $"Пропуск иконок слева: {_config.LeftCropFraction * 100:0}%";
        OffsetSlider.Value = _config.OverlayOffsetX;
        OffsetLabel.Text = $"Отступ цен от края: {_config.OverlayOffsetX} px";
        InsideChk.IsChecked = _config.DrawInsideRegion;
        NamesChk.IsChecked = _config.ShowMatchedNames;
        OnlyFgChk.IsChecked = _config.OnlyWhenGameForeground;
        TrackChk.IsChecked = _config.TrackGameWindowPosition;
        BracketQtyChk.IsChecked = _config.UseBracketCountAsQuantity;
        DebugChk.IsChecked = _engine.DebugMode;
        UpdateRegionInfo();
        _uiReady = true;
    }

    private void UpdateRegionInfo()
    {
        if (_config.RegionWidth > 0)
        {
            var r = _engine.GetCurrentRegion();
            RegionInfo.Text = $"Область: X={r.X}, Y={r.Y}, размер {r.Width}×{r.Height}" +
                (_config.RegionRelativeToClient && _config.TrackGameWindowPosition ? " (относительно окна игры)" : " (экранные координаты)");
        }
        else RegionInfo.Text = "Область не откалибрована — нажми F4 или открой демо-окно";
    }

    private async Task InitPricesAsync()
    {
        try
        {
            PricesInfo.Text = "Загрузка цен с poe.ninja…";
            string current = _config.LeagueName;
            var leaguesTask = _prices.FetchLeaguesAsync();
            bool ok = await _prices.FetchNowAsync(current);
            UpdatePricesLabel(ok);
            _prices.StartAutoRefresh(current);

            var leagues = await leaguesTask;
            if (!_uiReady) return;
            LeagueBox.ItemsSource = null;
            LeagueBox.ItemsSource = leagues;
            LeagueBox.Text = current;
        }
        catch (Exception ex)
        {
            PricesInfo.Text = "Ошибка инициализации цен: " + ex.Message;
        }
    }

    private void UpdatePricesLabel(bool ok)
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.Invoke(() => UpdatePricesLabel(ok)); return; }
        PricesInfo.Text = _prices.ItemCount > 0
            ? $"Цен загружено: {_prices.ItemCount} · обновлено: {_prices.LastFetchedAt:HH:mm:ss} · лига: {_prices.League} · автообновление каждые 30 мин"
            : "Цены пока не загружены. Проверь название лиги и соединение (или нажми «Обновить цены»).";
        PricesInfo.Foreground = new SolidColorBrush(_prices.ItemCount > 0 ? Color.FromRgb(0x9A, 0xD2, 0x9A) : Color.FromRgb(0xFF, 0x90, 0x90));
    }

    public OverlaySnapshot? LastSnapshot { get; private set; }
    public string PricesInfoText => PricesInfo.Text;
    public Rectangle GetCurrentRegionPublic() => _engine.GetCurrentRegion();

    private void OnEngineSnapshot(OverlaySnapshot snap)
    {
        LastSnapshot = snap;
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(() => OnEngineSnapshot(snap)));
            return;
        }
        var region = _engine.GetCurrentRegion();
        _overlay.DebugModeActive = _engine.DebugMode;
        _overlay.Render(snap, region);

        StatusText.Text = _engine.IsRunning ? $"Сканирование: {snap.StatusText}" : "Остановлено (F5 — запуск)";
        RunDot.Fill = new SolidColorBrush(
            !_engine.IsRunning ? Color.FromRgb(0x88, 0x88, 0x88) :
            snap.Visible ? Color.FromRgb(0x3C, 0xE8, 0x68) : Color.FromRgb(0xE8, 0xC8, 0x40));
    }

    public void AppendLog(string line)
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action<string>(AppendLog), line); return; }
        LogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {line}\n");
        if (LogBox.Text.Length > 12000) LogBox.Text = LogBox.Text[^8000..];
        LogBox.ScrollToEnd();
    }

    private void OnHotkey(int id)
    {
        switch (id)
        {
            case HotkeyManager.IdCalibrate: StartCalibration(); break;
            case HotkeyManager.IdToggleScan: ToggleScanning(); break;
            case HotkeyManager.IdDebug: ToggleDebug(); break;
            case HotkeyManager.IdDismiss:
                _engine.RequestDismiss();
                AppendLog("Оверлей скрыт до закрытия меню (F6)");
                break;
        }
    }

    private bool _calibrating;

    public void StartCalibration()
    {
        if (_calibrating) return;
        _calibrating = true;
        if (_overlay.IsVisible) _overlay.Hide();
        Rectangle initial = _config.RegionWidth > 0
            ? _engine.GetCurrentRegion()
            : Rectangle.FromLTRB(200, 150, 760, 700);

        var cal = new CalibrationWindow(initial) { Owner = this };
        cal.RegionConfirmed += rect =>
        {
            _config.RegionX = rect.Left;
            _config.RegionY = rect.Top;
            _config.RegionWidth = rect.Width;
            _config.RegionHeight = rect.Height;

            IntPtr hwnd = GameWindow.FindGameWindow();
            var client = GameWindow.GetClientScreenRect(hwnd);
            if (hwnd != IntPtr.Zero && client is { } cr)
            {
                _config.RegionRelativeToClient = true;
                _config.RelOffsetX = rect.Left - cr.Left;
                _config.RelOffsetY = rect.Top - cr.Top;
                _config.RefClientWidth = cr.Width;
                _config.RefClientHeight = cr.Height;
                AppendLog($"Область привязана к окну игры ({GameWindow.CachedProcessName}, клиент {cr.Width}×{cr.Height})");
            }
            else
            {
                _config.RegionRelativeToClient = false;
                AppendLog("Окно игры не найдено — область сохранена в экранных координатах");
            }
            _config.Save();
            UpdateRegionInfo();
            if (!_engine.IsRunning) _engine.Start();
        };
        cal.Closed += (_, _) =>
        {
            _calibrating = false;
            if (!_overlay.IsVisible) _overlay.Show();
            _overlay.SyncBounds();
        };
        cal.ShowDialog();
    }

    private void ToggleScanning()
    {
        if (_engine.IsRunning)
        {
            _engine.Stop();
            StatusText.Text = "Остановлено (F5 — запуск)";
            RunDot.Fill = Brushes.Gray;
        }
        else
        {
            _engine.Start();
        }
    }

    private void ToggleDebug()
    {
        _engine.DebugMode = !_engine.DebugMode;
        DebugChk.IsChecked = _engine.DebugMode;
        AppendLog(_engine.DebugMode ? "Режим отладки включён (F3)" : "Режим отладки выключен");
    }

    private void CalibrateBtn_Click(object sender, RoutedEventArgs e) => StartCalibration();
    private void ToggleBtn_Click(object sender, RoutedEventArgs e) => ToggleScanning();
    private void DismissBtn_Click(object sender, RoutedEventArgs e) => _engine.RequestDismiss();
    private void DebugBtn_Click(object sender, RoutedEventArgs e) => ToggleDebug();
    private void DebugChk_Changed(object sender, RoutedEventArgs e)
    {
        if (!_uiReady) return;
        _engine.DebugMode = DebugChk.IsChecked == true;
    }

    private async void LeagueBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_uiReady || LeagueBox.SelectedItem is not string league || string.IsNullOrWhiteSpace(league)) return;
        _config.LeagueName = league;
        _config.Save();
        LeagueBox.IsEnabled = false;
        try
        {
            PricesInfo.Text = $"Загрузка цен для лиги {league}…";
            bool ok = await _prices.FetchNowAsync(league);
            UpdatePricesLabel(ok);
            _prices.StartAutoRefresh(league);
        }
        finally { LeagueBox.IsEnabled = true; }
    }

    private void LangBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_uiReady || LangBox.SelectedItem is not ComboBoxItem item) return;
        string tag = (string)item.Tag;
        _config.GameLanguageTag = tag;
        _config.Save();
        AppendLog($"Язык OCR переключён на {tag}");
    }

    private async void RefreshBtn_Click(object sender, RoutedEventArgs e)
    {
        string league = LeagueBox.Text.Trim();
        if (league.Length == 0) return;
        _config.LeagueName = league;
        _config.Save();
        RefreshBtn.IsEnabled = false;
        try
        {
            PricesInfo.Text = "Обновление цен…";
            bool ok = await _prices.FetchNowAsync(league);
            UpdatePricesLabel(ok);
        }
        finally { RefreshBtn.IsEnabled = true; }
    }

    private void IconCropSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_uiReady) return;
        _config.LeftCropFraction = IconCropSlider.Value / 100.0;
        IconCropLabel.Text = $"Пропуск иконок слева: {IconCropSlider.Value:0}%";
        _config.Save();
    }

    private void OffsetSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_uiReady) return;
        _config.OverlayOffsetX = (int)OffsetSlider.Value;
        OffsetLabel.Text = $"Отступ цен от края: {_config.OverlayOffsetX} px";
        _config.Save();
    }

    private void UiOption_Changed(object sender, RoutedEventArgs e)
    {
        if (!_uiReady) return;
        _config.DrawInsideRegion = InsideChk.IsChecked == true;
        _config.ShowMatchedNames = NamesChk.IsChecked == true;
        _config.OnlyWhenGameForeground = OnlyFgChk.IsChecked == true;
        _config.TrackGameWindowPosition = TrackChk.IsChecked == true;
        _config.UseBracketCountAsQuantity = BracketQtyChk.IsChecked == true;
        _config.Save();
    }

    private async void DemoBtn_Click(object sender, RoutedEventArgs e) => await OpenDemoAndBindAsync();

    public async Task OpenDemoAndBindAsync()
    {
        if (_demo is null || !_demo.IsLoaded)
        {
            _demo = new DemoPanelWindow { Owner = null };
            var createdDemo = _demo;
            _demo.Closed += (_, _) => { if (ReferenceEquals(_demo, createdDemo)) _demo = null; };
            _demo.Show();
            await Task.Delay(500);
            if (!ReferenceEquals(_demo, createdDemo) || !createdDemo.IsLoaded) return;
            createdDemo.PlaceAtTopLeftWithoutFocus();
            var rect = createdDemo.GetListScreenRectPhysical();
            if (rect.Width < 100) return;
            _config.RegionX = rect.Left;
            _config.RegionY = rect.Top;
            _config.RegionWidth = rect.Width;
            _config.RegionHeight = rect.Height;
            _config.RegionRelativeToClient = false;
            _config.OnlyWhenGameForeground = false;
            OnlyFgChk.IsChecked = false;
            _config.Save();
            UpdateRegionInfo();
            if (!_engine.IsRunning) _engine.Start();
            AppendLog($"Демо-окно открыто, область привязана к нему: {rect.Width}×{rect.Height} at {rect.Left},{rect.Top}");
        }
        else
        {
            _demo.PlaceAtTopLeftWithoutFocus();
        }
    }

    private void SaveOcrBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!_engine.HasDebugImage)
        {
            MessageBox.Show("Сканирование ещё не сделало ни одного кадра. Запусти сканирование (F5).", "Remnant Price Check");
            return;
        }
        _engine.SaveDebugOcrImage(AppPaths.DebugOcrImage);
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{AppPaths.DebugOcrImage}\"") { UseShellExecute = true });
    }

    private void CustomPricesBtn_Click(object sender, RoutedEventArgs e)
    {
        PriceService.EnsureCustomPricesTemplate();
        Process.Start(new ProcessStartInfo(AppPaths.CustomPricesFile) { UseShellExecute = true });
    }

    private void OpenDataDirBtn_Click(object sender, RoutedEventArgs e)
    {
        AppPaths.EnsureDataDir();
        Process.Start(new ProcessStartInfo("explorer.exe", AppPaths.DataDir) { UseShellExecute = true });
    }
}
