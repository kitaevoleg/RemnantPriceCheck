using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using RemnantPriceCheck.Game;
using RemnantPriceCheck.Hotkeys;
using RemnantPriceCheck.Pricing;
using RemnantPriceCheck.Scanning;
using RemnantPriceCheck.Ui;

namespace RemnantPriceCheck;

public partial class MainWindow : Window, IComponentConnector
{
	private readonly AppConfig _config;

	private readonly PriceService _prices;

	private readonly ScanEngine _engine;

	private readonly OverlayWindow _overlay;

	private HotkeyManager? _hotkeys;

	private DemoPanelWindow? _demo;

	private bool _uiReady;

	private bool _initialPriceFetchStarted;

	private bool _calibrating;

	public OverlaySnapshot? LastSnapshot { get; private set; }

	public string PricesInfoText => PricesInfo.Text;

	public MainWindow(AppConfig config, PriceService prices, ScanEngine engine, OverlayWindow overlay)
	{
		_config = config;
		_prices = prices;
		_engine = engine;
		_overlay = overlay;
		InitializeComponent();
		LoadConfigToUi();
		_engine.SnapshotReady += OnEngineSnapshot;
		_prices.PricesUpdated += () =>
		{
			UpdatePricesLabel(ok: true);
		};
		_prices.FetchFailed += (string msg) =>
		{
			Dispatcher.BeginInvoke((Action)(() =>
			{
				PricesInfo.Text = "Цены: " + msg;
				PricesInfo.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(byte.MaxValue, 144, 144));
				AppendLog("poe.ninja: " + msg);
			}));
		};
		_engine.Log("Окно программы запущено");
		Loaded += (object _, RoutedEventArgs _) =>
		{
			_overlay.Show();
            StartRumours();
			_overlay.SyncBounds();
			if (!_initialPriceFetchStarted)
			{
				_initialPriceFetchStarted = true;
				_ = InitPricesAsync();
			}
		};
		SourceInitialized += (object? _, EventArgs _) =>
		{
			_hotkeys = new HotkeyManager(this);
            ConfigureAreaKey();
			_hotkeys.HotkeyPressed += OnHotkey;
		};
		Closed += (object? _, EventArgs _) =>
		{
			_hotkeys?.Dispose();
            _rumourStop.Cancel();
            _rumourWindow?.Close();
			_engine.Stop();
			_prices.Dispose();
			_overlay.Close();
		};
	}

	private void LoadConfigToUi()
	{
		_uiReady = false;
		LeagueBox.Text = _config.LeagueName;
		foreach (ComboBoxItem item in (IEnumerable)LangBox.Items)
		{
			if ((string)item.Tag == _config.GameLanguageTag)
			{
				LangBox.SelectedItem = item;
				break;
			}
		}
		if (LangBox.SelectedItem == null)
		{
			LangBox.SelectedIndex = 0;
		}
		IconCropSlider.Value = _config.LeftCropFraction * 100.0;
		IconCropLabel.Text = $"Пропуск иконок слева: {_config.LeftCropFraction * 100.0:0}%";
		BadgeSlider.Value = Math.Clamp(_config.BadgeFontSize, 10, 30);
        BadgeLabel.Text = $"Шрифт ценников: {BadgeSlider.Value}";
        OffsetSlider.Value = _config.OverlayOffsetX;
		OffsetLabel.Text = $"Отступ цен от края: {_config.OverlayOffsetX} px";
		InsideChk.IsChecked = _config.DrawInsideRegion;
		CurrencyIconsChk.IsChecked = _config.ShowCurrencyIcons;
            NamesChk.IsChecked = _config.ShowMatchedNames;
		OnlyFgChk.IsChecked = _config.OnlyWhenGameForeground;
		TrackChk.IsChecked = _config.TrackGameWindowPosition;
		BracketQtyChk.IsChecked = _config.UseBracketCountAsQuantity;
        RumoursChk.IsChecked = _config.RumoursEnabled;
		DebugChk.IsChecked = _engine.DebugMode;
		UpdateRegionInfo();
		_uiReady = true;
	}

	private void UpdateRegionInfo()
	{
		if (_config.RegionWidth > 0)
		{
			System.Drawing.Rectangle currentRegion = _engine.GetCurrentRegion();
			RegionInfo.Text = $"Область: X={currentRegion.X}, Y={currentRegion.Y}, размер {currentRegion.Width}×{currentRegion.Height}" + ((_config.RegionRelativeToClient && _config.TrackGameWindowPosition) ? " (относительно окна игры)" : " (экранные координаты)");
		}
		else
		{
			RegionInfo.Text = "Область не откалибрована — нажми F4 или открой демо-окно";
		}
	}

	private async Task InitPricesAsync()
	{
		_ = 1;
		try
		{
			PricesInfo.Text = "Загрузка цен с poe.ninja…";
			string leagueName = _config.LeagueName;
			Task<List<string>> leaguesTask = _prices.FetchLeaguesAsync();
			UpdatePricesLabel(await _prices.FetchNowAsync(leagueName));
			List<string> itemsSource = await leaguesTask;
			if (_uiReady)
			{
				LeagueBox.ItemsSource = null;
				LeagueBox.ItemsSource = itemsSource;
				LeagueBox.Text = _config.LeagueName;
			}
		}
		catch (Exception ex)
		{
			PricesInfo.Text = "Ошибка инициализации цен: " + ex.Message;
		}
	}

	private void UpdatePricesLabel(bool ok)
	{
		if (!Dispatcher.CheckAccess())
		{
			Dispatcher.Invoke(() =>
			{
				UpdatePricesLabel(ok);
			});
		}
		else if (!ok)
		{
			PricesInfo.Text = $"Лига: {_prices.League} · доступно цен: {_prices.ItemCount} · данные неполные или устарели, повтор через 30 с";
			PricesInfo.Foreground = System.Windows.Media.Brushes.Orange;
		}
		else
		{
			PricesInfo.Text = ((_prices.ItemCount > 0) ? $"Цен загружено: {_prices.ItemCount} · обновлено: {_prices.LastFetchedAt:HH:mm:ss} · лига: {_prices.League} · автообновление каждые 30 мин" : "Цены пока не загружены. Проверь название лиги и соединение (или нажми «Обновить цены»).");
			PricesInfo.Foreground = new SolidColorBrush((_prices.ItemCount > 0) ? System.Windows.Media.Color.FromRgb(154, 210, 154) : System.Windows.Media.Color.FromRgb(byte.MaxValue, 144, 144));
		}
	}

	public System.Drawing.Rectangle GetCurrentRegionPublic()
	{
		return _engine.GetCurrentRegion();
	}

	private void OnEngineSnapshot(OverlaySnapshot snap)
	{
		LastSnapshot = snap;
		if (!Dispatcher.CheckAccess())
		{
			Dispatcher.BeginInvoke((Action)(() =>
			{
				OnEngineSnapshot(snap);
			}));
		}
		else if (!_calibrating)
		{
			System.Drawing.Rectangle currentRegion = _engine.GetCurrentRegion();
			_overlay.DebugModeActive = _engine.DebugMode;
			_overlay.ExaltedPerDivine = _prices.ExaltedPerDivine;
            _overlay.Render(snap, currentRegion);
			StatusText.Text = (_engine.IsRunning ? ("Сканирование: " + snap.StatusText) : "Остановлено (F5 — запуск)");
			Ellipse runDot = RunDot;
			System.Windows.Media.Color color;
			if (_engine.IsRunning)
			{
				color = (snap.Visible ? System.Windows.Media.Color.FromRgb(60, 232, 104) : System.Windows.Media.Color.FromRgb(232, 200, 64));
			}
			else
			{
				color = System.Windows.Media.Color.FromRgb(136, 136, 136);
			}
			runDot.Fill = new SolidColorBrush(color);
		}
	}

	public void AppendLog(string line)
	{
		if (!Dispatcher.CheckAccess())
		{
			Dispatcher.BeginInvoke(new Action<string>(AppendLog), line);
			return;
		}
		LogBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {line}\n");
		if (LogBox.Text.Length > 12000)
		{
			TextBox logBox = LogBox;
			string text = LogBox.Text;
			logBox.Text = text.Substring(text.Length - 8000);
		}
		LogBox.ScrollToEnd();
	}

	private void OnHotkey(int id)
	{
		switch (id)
		{
        case HotkeyManager.IdNewArea:
            if (_config.RumoursEnabled) ResetSurvey();
            break;
		case 1:
			StartCalibration();
			break;
		case 2:
			ToggleScanning();
			break;
		case 3:
			ToggleDebug();
			break;
		case 4:
			_engine.RequestDismiss();
			AppendLog("Оверлей скрыт до закрытия меню (F6)");
			break;
		}
	}

	public void StartCalibration()
	{
		if (_calibrating)
		{
			return;
		}
		_calibrating = true;
		if (_overlay.IsVisible)
		{
			_overlay.Hide();
		}
		CalibrationWindow calibrationWindow = new CalibrationWindow((_config.RegionWidth > 0) ? _engine.GetCurrentRegion() : System.Drawing.Rectangle.Empty);
		calibrationWindow.Owner = this;
		calibrationWindow.RegionConfirmed += (System.Drawing.Rectangle rect) =>
		{
			_config.RegionX = rect.Left;
			_config.RegionY = rect.Top;
			_config.RegionWidth = rect.Width;
			_config.RegionHeight = rect.Height;
			nint num = GameWindow.FindGameWindow();
			System.Drawing.Rectangle? clientScreenRect = GameWindow.GetClientScreenRect(num);
			if (num != IntPtr.Zero && clientScreenRect.HasValue)
			{
				System.Drawing.Rectangle valueOrDefault = clientScreenRect.GetValueOrDefault();
				if (valueOrDefault.Contains(rect))
				{
					_config.RegionRelativeToClient = true;
					_config.RelOffsetX = rect.Left - valueOrDefault.Left;
					_config.RelOffsetY = rect.Top - valueOrDefault.Top;
					_config.RefClientWidth = valueOrDefault.Width;
					_config.RefClientHeight = valueOrDefault.Height;
					AppendLog($"Область привязана к окну игры ({GameWindow.CachedProcessName}, клиент {valueOrDefault.Width}×{valueOrDefault.Height})");
					goto IL_016b;
				}
			}
			_config.RegionRelativeToClient = false;
			AppendLog("Окно игры не найдено — область сохранена в экранных координатах");
			goto IL_016b;
			IL_016b:
			_config.Save();
			UpdateRegionInfo();
			if (!_engine.IsRunning)
			{
				_engine.Start();
			}
		};
		calibrationWindow.Closed += (object? _, EventArgs _) =>
		{
			_calibrating = false;
			if (!_overlay.IsVisible)
			{
				_overlay.Show();
			}
			_overlay.SyncBounds();
		};
		calibrationWindow.ShowDialog();
	}

	private void ToggleScanning()
	{
		if (_engine.IsRunning)
		{
			_engine.Stop();
			StatusText.Text = "Остановлено (F5 — запуск)";
			RunDot.Fill = System.Windows.Media.Brushes.Gray;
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

	private void CalibrateBtn_Click(object sender, RoutedEventArgs e)
	{
		StartCalibration();
	}

	private void ToggleBtn_Click(object sender, RoutedEventArgs e)
	{
		ToggleScanning();
	}

	private void DismissBtn_Click(object sender, RoutedEventArgs e)
	{
		_engine.RequestDismiss();
	}

	private void DebugBtn_Click(object sender, RoutedEventArgs e)
	{
		ToggleDebug();
	}

	private void DebugChk_Changed(object sender, RoutedEventArgs e)
	{
		if (_uiReady)
		{
			_engine.DebugMode = DebugChk.IsChecked == true;
		}
	}

	private async void LeagueBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (!_uiReady || !(LeagueBox.SelectedItem is string text) || text == _config.LeagueName || string.IsNullOrWhiteSpace(text))
		{
			return;
		}
		_config.LeagueName = text;
		_config.Save();
		LeagueBox.IsEnabled = false;
		try
		{
			PricesInfo.Text = "Загрузка цен для лиги " + text + "…";
			UpdatePricesLabel(await _prices.FetchNowAsync(text));
		}
		finally
		{
			LeagueBox.IsEnabled = true;
		}
	}

	private void LangBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (_uiReady && LangBox.SelectedItem is ComboBoxItem comboBoxItem)
		{
			string text = (string)comboBoxItem.Tag;
			_config.GameLanguageTag = text;
			_config.Save();
			AppendLog("Язык OCR переключён на " + text);
		}
	}

	private async void RefreshBtn_Click(object sender, RoutedEventArgs e)
	{
		string text = LeagueBox.Text.Trim();
		if (text.Length == 0)
		{
			return;
		}
		_config.LeagueName = text;
		_config.Save();
		RefreshBtn.IsEnabled = false;
		try
		{
			PricesInfo.Text = "Обновление цен…";
			UpdatePricesLabel(await _prices.FetchNowAsync(text));
		}
		finally
		{
			RefreshBtn.IsEnabled = true;
		}
	}

	private void IconCropSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		if (_uiReady)
		{
			_config.LeftCropFraction = IconCropSlider.Value / 100.0;
			IconCropLabel.Text = $"Пропуск иконок слева: {IconCropSlider.Value:0}%";
			_config.Save();
		}
	}

	private void BadgeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_uiReady) return;
        _config.BadgeFontSize = (int)e.NewValue;
        BadgeLabel.Text = $"Шрифт ценников: {_config.BadgeFontSize}";
        _config.Save();
    }

    private void OffsetSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		if (_uiReady)
		{
			_config.OverlayOffsetX = (int)OffsetSlider.Value;
			OffsetLabel.Text = $"Отступ цен от края: {_config.OverlayOffsetX} px";
			_config.Save();
		}
	}

	private void UiOption_Changed(object sender, RoutedEventArgs e)
	{
		if (_uiReady)
		{
			_config.DrawInsideRegion = InsideChk.IsChecked == true;
			_config.ShowCurrencyIcons = CurrencyIconsChk.IsChecked == true;
            _config.ShowMatchedNames = NamesChk.IsChecked == true;
			_config.OnlyWhenGameForeground = OnlyFgChk.IsChecked == true;
			_config.TrackGameWindowPosition = TrackChk.IsChecked == true;
			_config.UseBracketCountAsQuantity = BracketQtyChk.IsChecked == true;
            bool wasEnabled = _config.RumoursEnabled;
            _config.RumoursEnabled = RumoursChk.IsChecked == true;
            if (wasEnabled && !_config.RumoursEnabled) ResetSurvey();
            ConfigureAreaKey();
            if (!_config.RumoursEnabled) _rumourWindow?.Hide();
			_config.Save();
		}
	}

	private async void DemoBtn_Click(object sender, RoutedEventArgs e)
	{
		await OpenDemoAndBindAsync();
	}

	public async Task OpenDemoAndBindAsync()
	{
		if (_demo == null || !_demo.IsLoaded)
		{
			_demo = new DemoPanelWindow
			{
				Owner = null
			};
			DemoPanelWindow createdDemo = _demo;
			_demo.Closed += (object? _, EventArgs _) =>
			{
				if (_demo == createdDemo)
				{
					_engine.DemoActive = false;
                    _demo = null;
				}
			};
			_demo.Show();
			await Task.Delay(500);
			if (_demo != createdDemo || !createdDemo.IsLoaded)
			{
				return;
			}
			createdDemo.PlaceAtTopLeftWithoutFocus();
			System.Drawing.Rectangle listScreenRectPhysical = createdDemo.GetListScreenRectPhysical();
			if (listScreenRectPhysical.Width >= 100)
			{
				_engine.DemoActive = true;
                _config.RegionX = listScreenRectPhysical.Left;
				_config.RegionY = listScreenRectPhysical.Top;
				_config.RegionWidth = listScreenRectPhysical.Width;
				_config.RegionHeight = listScreenRectPhysical.Height;
				_config.RegionRelativeToClient = false;
				_config.OnlyWhenGameForeground = false;
				OnlyFgChk.IsChecked = false;
				_config.Save();
				UpdateRegionInfo();
				if (!_engine.IsRunning)
				{
					_engine.Start();
				}
				AppendLog($"Демо-окно открыто, область привязана к нему: {listScreenRectPhysical.Width}×{listScreenRectPhysical.Height} at {listScreenRectPhysical.Left},{listScreenRectPhysical.Top}");
			}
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
		Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + AppPaths.DebugOcrImage + "\"")
		{
			UseShellExecute = true
		});
	}

	private void CustomPricesBtn_Click(object sender, RoutedEventArgs e)
	{
		PriceService.EnsureCustomPricesTemplate();
		Process.Start(new ProcessStartInfo(AppPaths.CustomPricesFile)
		{
			UseShellExecute = true
		});
	}

	private void OpenDataDirBtn_Click(object sender, RoutedEventArgs e)
	{
		AppPaths.EnsureDataDir();
		Process.Start(new ProcessStartInfo("explorer.exe", AppPaths.DataDir)
		{
			UseShellExecute = true
		});
	}
}



