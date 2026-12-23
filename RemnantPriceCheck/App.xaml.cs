using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using RemnantPriceCheck.Pricing;
using RemnantPriceCheck.Scanning;
using RemnantPriceCheck.Ui;

namespace RemnantPriceCheck;

public partial class App : Application
{
	private Mutex? _mutex;

	private EventWaitHandle? _activate;

	private RegisteredWaitHandle? _listener;

	private ScanEngine? _engine;

	private PriceService? _prices;

	protected override void OnStartup(StartupEventArgs e)
	{
		bool flag = e.Args.Any((string a) => a.Equals("--demo", StringComparison.OrdinalIgnoreCase) || a.Equals("--selftest", StringComparison.OrdinalIgnoreCase));
		bool isSelfTest = e.Args.Any((string a) => a.Equals("--selftest", StringComparison.OrdinalIgnoreCase));
		_mutex = new Mutex(initiallyOwned: true, "Local\\RemnantPriceCheck_SingleInstance", out var createdNew);
		if (!createdNew && !flag)
		{
			if (EventWaitHandle.TryOpenExisting("Local\\RemnantPriceCheck_Activate", out EventWaitHandle result))
			{
				using (result)
				{
					result.Set();
				}
			}
			Shutdown();
			return;
		}
		if (createdNew)
		{
			_activate = new EventWaitHandle(initialState: false, EventResetMode.AutoReset, "Local\\RemnantPriceCheck_Activate");
		}
		AppPaths.EnsureDataDir();
		AppConfig appConfig = AppConfig.Load();
		if (flag)
		{
			appConfig.OnlyWhenGameForeground = false;
		}
		_prices = new PriceService();
		MainWindow mainWindow = null;
		_engine = new ScanEngine(appConfig, _prices, (string msg) =>
		{
			mainWindow?.AppendLog(msg);
		});
		OverlayWindow overlay = new OverlayWindow(appConfig);
		DispatcherUnhandledException += (object _, DispatcherUnhandledExceptionEventArgs args) =>
		{
			ScanEngine.WriteActivity($"UNHANDLED UI: {args.Exception}");
			MessageBox.Show("Ошибка интерфейса: " + args.Exception.Message, "Remnant Price Check");
			args.Handled = true;
			if (mainWindow == null || !mainWindow.IsVisible)
			{
				Shutdown(1);
			}
		};
		mainWindow = new MainWindow(appConfig, _prices, _engine, overlay);
		MainWindow = mainWindow;
		mainWindow.Show();
		if (_activate != null)
		{
			_listener = ThreadPool.RegisterWaitForSingleObject(_activate, (object? _, bool _) =>
			{
				Dispatcher.InvokeAsync(() =>
				{
					if (mainWindow.WindowState == WindowState.Minimized)
					{
						mainWindow.WindowState = WindowState.Normal;
					}
					mainWindow.Show();
					mainWindow.Activate();
				});
			}, null, -1, executeOnlyOnce: false);
		}
		_engine.Start();
		if (flag)
		{
			mainWindow.Dispatcher.InvokeAsync((Func<Task>)(async () =>
			{
				mainWindow.WindowState = WindowState.Minimized;
				await mainWindow.OpenDemoAndBindAsync();
				if (isSelfTest)
				{
					RunSelfTestReporter(mainWindow);
				}
			}), DispatcherPriority.Loaded);
		}
		base.OnStartup(e);
	}

	private void RunSelfTestReporter(MainWindow mainWindow)
	{
		DispatcherTimer timer = new DispatcherTimer(TimeSpan.FromSeconds(1L), DispatcherPriority.Background, (object? _, EventArgs _) =>
		{
			try
			{
				OverlaySnapshot lastSnapshot = mainWindow.LastSnapshot;
				var value = new
				{
					Time = DateTime.Now.ToString("HH:mm:ss.fff"),
					PricesInfo = mainWindow.PricesInfoText,
					Snapshot = lastSnapshot,
					Region = mainWindow.GetCurrentRegionPublic()
				};
				File.WriteAllText(Path.Combine(Path.GetTempPath(), "rpc_selftest_status.json"), JsonSerializer.Serialize(value, new JsonSerializerOptions
				{
					WriteIndented = true
				}));
			}
			catch (Exception ex)
			{
				ScanEngine.WriteActivity("selftest report error: " + ex.Message);
			}
		}, mainWindow.Dispatcher);
		timer.Start();
		DispatcherTimer shutdownTimer = null;
		shutdownTimer = new DispatcherTimer(TimeSpan.FromSeconds(28L), DispatcherPriority.Normal, (object? _, EventArgs _) =>
		{
			shutdownTimer?.Stop();
			timer.Stop();
			mainWindow.Close();
		}, mainWindow.Dispatcher);
		shutdownTimer.Start();
	}

	protected override void OnExit(ExitEventArgs e)
	{
		_listener?.Unregister(null);
		_activate?.Dispose();
		_engine?.Stop();
		_prices?.Dispose();
		if (_mutex != null)
		{
			try
			{
				_mutex.ReleaseMutex();
			}
			catch
			{
			}
			_mutex.Dispose();
		}
		base.OnExit(e);
	}
}
