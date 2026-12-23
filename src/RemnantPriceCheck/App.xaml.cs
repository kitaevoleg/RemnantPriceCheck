using System.IO;
using System.Windows;
using System.Windows.Threading;
using RemnantPriceCheck.Pricing;
using RemnantPriceCheck.Scanning;
using RemnantPriceCheck.Ui;

namespace RemnantPriceCheck;

public partial class App : Application
{
    private Mutex? _mutex;
    private ScanEngine? _engine;
    private PriceService? _prices;

    protected override void OnStartup(StartupEventArgs e)
    {
        bool isDemo = e.Args.Any(a => a.Equals("--demo", StringComparison.OrdinalIgnoreCase) ||
                                      a.Equals("--selftest", StringComparison.OrdinalIgnoreCase));
        bool isSelfTest = e.Args.Any(a => a.Equals("--selftest", StringComparison.OrdinalIgnoreCase));

        _mutex = new Mutex(true, "Local\\RemnantPriceCheck_SingleInstance", out bool isNew);
        if (!isNew && !isDemo)
        {
            MessageBox.Show("Remnant Price Check уже запущен (проверь панель задач).", "Remnant Price Check");
            Shutdown();
            return;
        }

        AppPaths.EnsureDataDir();
        var config = AppConfig.Load();
        if (isDemo)
        {
            config.OnlyWhenGameForeground = false;
        }

        _prices = new PriceService();
        MainWindow? mainWindow = null;
        _engine = new ScanEngine(config, _prices, msg => mainWindow?.AppendLog(msg));

        var overlay = new OverlayWindow(config);

        DispatcherUnhandledException += (_, args) =>
        {
            ScanEngine.WriteActivity($"UNHANDLED UI: {args.Exception}");
            MessageBox.Show("Ошибка интерфейса: " + args.Exception.Message, "Remnant Price Check");
            args.Handled = true;
        };

        mainWindow = new MainWindow(config, _prices, _engine, overlay);
        MainWindow = mainWindow;
        mainWindow.Show();

        _engine.Start();

        if (isDemo)
        {
            mainWindow.Dispatcher.InvokeAsync(async () =>
            {
                mainWindow.WindowState = WindowState.Minimized;
                await mainWindow.OpenDemoAndBindAsync();
                if (isSelfTest) RunSelfTestReporter(mainWindow);
            }, DispatcherPriority.Loaded);
        }

        base.OnStartup(e);
    }

    private void RunSelfTestReporter(MainWindow mainWindow)
    {
        var timer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) =>
        {
            try
            {
                var snap = mainWindow.LastSnapshot;
                var report = new
                {
                    Time = DateTime.Now.ToString("HH:mm:ss.fff"),
                    PricesInfo = mainWindow.PricesInfoText,
                    Snapshot = snap,
                    Region = mainWindow.GetCurrentRegionPublic(),
                };
                string path = Path.Combine(Path.GetTempPath(), "rpc_selftest_status.json");
                File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(report, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex)
            {
                ScanEngine.WriteActivity("selftest report error: " + ex.Message);
            }
        }, mainWindow.Dispatcher);
        timer.Start();

        DispatcherTimer? shutdownTimer = null;
        shutdownTimer = new DispatcherTimer(TimeSpan.FromSeconds(28), DispatcherPriority.Normal, (_, _) =>
        {
            shutdownTimer?.Stop();
            timer.Stop();
            mainWindow.Close();
        }, mainWindow.Dispatcher);
        shutdownTimer.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _engine?.Stop();
        _prices?.Dispose();
        if (_mutex is not null)
        {
            try { _mutex.ReleaseMutex(); } catch { }
            _mutex.Dispose();
        }
        base.OnExit(e);
    }
}
