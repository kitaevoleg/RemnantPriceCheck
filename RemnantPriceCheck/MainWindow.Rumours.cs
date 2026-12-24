using System;
using System.Drawing;
using Point = System.Drawing.Point;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using RemnantPriceCheck.Capture;
using RemnantPriceCheck.Game;
using RemnantPriceCheck.Ocr;
using RemnantPriceCheck.Scanning;
using RemnantPriceCheck.Ui;

namespace RemnantPriceCheck;

public partial class MainWindow
{
    private readonly CancellationTokenSource _rumourStop = new();
    private OverlayWindow? _rumourWindow;
    private int _surveyVersion;
    private void ConfigureAreaKey()
    {
        if (_hotkeys?.EnableAreaKey(_config.RumoursEnabled) == false)
            RumoursInfo.Text = "F7 занята. Используйте кнопку «Новая область».";
    }
    private void NewArea(object sender, RoutedEventArgs e) => ResetSurvey();
    private void ResetSurvey()
    {
        Interlocked.Increment(ref _surveyVersion);
        _rumourWindow?.Hide();
        RumoursInfo.Text = "История очищена. Наведите на новую область.";
    }
    private void ShowIslands(object sender, RoutedEventArgs e) =>
        new IslandWindow { Owner = this }.ShowDialog();

    private async void RefreshRumours_Click(object sender, RoutedEventArgs e)
    {
        RefreshRumours.IsEnabled = false;
        RumoursInfo.Text = "Загрузка…";
        try
        {
            int count = await Rumours.Refresh();
            ResetSurvey();
            RumoursInfo.Text = $"Островов — {count}. Оценки обновлены, история очищена.";
        }
        catch (Exception ex)
        {
            RumoursInfo.Text = "Ошибка обновления. Сохранены прежние оценки.";
            ScanEngine.WriteActivity("Rumours: " + ex.Message);
        }
        finally { RefreshRumours.IsEnabled = true; }
    }

    private bool CanReadRumours() => _config.RumoursEnabled && _engine.IsRunning &&
        !_engine.DemoActive && !_calibrating && GameWindow.IsForeground(GameWindow.FindGameWindow());

    private void StartRumours()
    {
        var token = _rumourStop.Token;
        _ = Task.Run(async () =>
        {
            OcrService? ocr = null;
            var history = new RumourHistory();
            var survey = new IslandSurvey();
            int version = 0;
            string lastError = "";
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(900, token);
                    if (version != Volatile.Read(ref _surveyVersion))
                    {
                        version = Volatile.Read(ref _surveyVersion);
                        survey = new();
                        history = new();
                    }
                    Rectangle area = default;
                    RumourPanel? panel = null;
                    if (CanReadRumours() && GameWindow.GetClientScreenRect(GameWindow.FindGameWindow()) is { Width: > 300, Height: > 240 } game)
                    {
                        ocr ??= new OcrService("en-US");
                        area = game;
                        var raw = await ReadAtlas(ocr, game, token);
                        panel = survey.Observe(raw,history.Update(raw));
                    }
                    else
                    {
                        history = new RumourHistory();
                        survey.Observe(null,null);
                    }
                    token.ThrowIfCancellationRequested();
                    await Dispatcher.InvokeAsync(() =>
                    {
                        if (token.IsCancellationRequested || version != _surveyVersion) return;
                        if (panel == null || !CanReadRumours()) _rumourWindow?.Hide();
                        else
                        {
                            _rumourWindow ??= new OverlayWindow(_config);
                            _rumourWindow.RenderRumours(panel, area);
                        }
                    });
                    lastError = "";
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
                catch (Exception e)
                {
                    if (token.IsCancellationRequested) break;
                    if (lastError != e.Message) ScanEngine.WriteActivity("Rumours: " + e.Message);
                    lastError = e.Message;
                    await Dispatcher.InvokeAsync(() => _rumourWindow?.Hide());
                }
            }
        }, token);
    }

    private static async Task<RumourPanel?> ReadAtlas(OcrService ocr, Rectangle game, CancellationToken token)
    {
        int width = Math.Min(game.Width, game.Height * 2 / 9);
        foreach (int w in new[] { width, game.Width / 4 }.Distinct())
        {
            var title = ScreenCapture.Capture(game.Left + (game.Width-w)/2, game.Top, w, game.Height/8);
            var gate = await ocr.ScanRegionAsync(title, 0, 0, true, token);
            if (!gate.Lines.Any(l => Rumours.Atlas(l.Text))) continue;
            if (!GameWindow.IsForeground(GameWindow.FindGameWindow())) return null;
            if (GetCursorPos(out var cursor) && game.Contains(cursor))
            {
                var focus = CursorArea(game,cursor);
                var nearby = await ReadTooltip(ocr,focus,true,token);
                if (nearby != null)
                    return nearby with { Left=nearby.Left+focus.Left-game.Left, Right=nearby.Right+focus.Left-game.Left,
                        Top=nearby.Top+focus.Top-game.Top, Bounds=null };
            }
            if (!GameWindow.IsForeground(GameWindow.FindGameWindow())) return null;
            return await ReadTooltip(ocr,game,false,token);
        }
        return null;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    internal static Rectangle CursorArea(Rectangle game, Point cursor)
    {
        int side = Math.Min(game.Height,game.Width);
        return new Rectangle(Math.Clamp(cursor.X-side/2,game.Left,game.Right-side),
            Math.Clamp(cursor.Y-side/2,game.Top,game.Bottom-side),side,side);
    }

    private static async Task<RumourPanel?> ReadTooltip(OcrService ocr, Rectangle game, bool nearby, CancellationToken token)
    {
            var frame = ScreenCapture.Capture(game.Left,game.Top,game.Width,game.Height);
            double scale = Math.Min(nearby ? 2 : 1.5, Math.Min(3200, (double)Windows.Media.Ocr.OcrEngine.MaxImageDimension) /
                Math.Max(game.Width,game.Height));
            if (!nearby) ImageProcessor.Invert(frame);
            var lines = await ocr.RecognizeAsync(scale == 1 ? frame : ImageProcessor.Scale(frame,scale), scale, 0, token);
            if (nearby) ImageProcessor.Invert(frame);
            var strips = await RumourStripReader.Read(ocr,frame,lines,token);
            if (strips != null) return strips;
            var panel = Rumours.Detect(lines, maps:true);
            if (panel?.Bounds != null)
                await RetryRumourRows(ocr,frame,panel,token);
            return panel;
    }

    internal static async Task RetryRumourRows(OcrService ocr, BgraImage inverted, RumourPanel panel, CancellationToken token)
    {
        // Use the original pixels, with dark lettering on light paper, for a second OCR pass.
        if (panel.Bounds == null) return;
        for (int i=0; i<panel.Rows.Length && i<3; i++)
        {
            if (panel.Rows[i].Rating != "?") continue;
            var line = panel.Bounds[i];
            int pad = Math.Max(3,(int)(line.Height*.32));
            int x = Math.Max(0,(int)line.Left-2*pad);
            int y = Math.Max(0,(int)line.Top-pad);
            int w = Math.Min(inverted.Width,(int)Math.Ceiling(line.Right)+2*pad)-x;
            int h = Math.Min(inverted.Height,(int)Math.Ceiling(line.Bottom)+pad)-y;
            if (w<=0 || h<=0) continue;
            var crop = ImageProcessor.Crop(inverted,x,y,w,h);
            var retry = await ocr.ScanRegionAsync(crop,0,0,true,token);
            string retryText = string.Join(" ",retry.Lines.OrderBy(l=>l.Left).Select(l=>l.Text));
            var candidate = RumourStripReader.Combine([line.Text,retryText]);
            if (candidate.Rating=="?")
            {
                var colour = ImageProcessor.Crop(inverted,x,y,w,h);
                ImageProcessor.Invert(colour);
                double scale = Math.Min(2,(double)Windows.Media.Ocr.OcrEngine.MaxImageDimension/Math.Max(w,h));
                var second = await ocr.RecognizeAsync(ImageProcessor.Scale(colour,scale),scale,0,token);
                candidate = RumourStripReader.Combine([line.Text,retryText,
                    string.Join(" ",second.OrderBy(l=>l.Left).Select(l=>l.Text))]);
            }
            if (candidate.Rating != "?" && !panel.Rows.Contains(candidate)) panel.Rows[i] = candidate;
        }
    }
}
