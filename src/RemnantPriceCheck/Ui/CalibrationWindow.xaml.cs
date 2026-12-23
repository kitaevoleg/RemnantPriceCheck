using System.Runtime.InteropServices;
using Color = System.Windows.Media.Color;
using Rectangle = System.Drawing.Rectangle;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace RemnantPriceCheck.Ui;

public partial class CalibrationWindow : Window
{
    private Point _startDip;
    private Rect _rectDip;
    private bool _dragging;
    private bool _moving;
    private Point _moveOffset;
    private bool _hasInitial;
    private readonly Rectangle _initialScreenRect;

    public event Action<Rectangle>? RegionConfirmed;

    public CalibrationWindow(Rectangle currentScreenRect)
    {
        _initialScreenRect = currentScreenRect;
        InitializeComponent();
        RootGrid.Background = new SolidColorBrush(Color.FromArgb(110, 0, 0, 0));
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        DpiHelper.MovePhysical(this, (int)SystemParameters.VirtualScreenLeft, (int)SystemParameters.VirtualScreenTop,
            (int)SystemParameters.VirtualScreenWidth, (int)SystemParameters.VirtualScreenHeight);
        Activate();
        Focus();

        if (_initialScreenRect.Width > 20 && _initialScreenRect.Height > 20)
        {
            double s = DpiHelper.GetScale(this);
            int vx = (int)SystemParameters.VirtualScreenLeft;
            int vy = (int)SystemParameters.VirtualScreenTop;
            var dipRect = new Rect(
                (_initialScreenRect.Left - vx) / s,
                (_initialScreenRect.Top - vy) / s,
                _initialScreenRect.Width / s,
                _initialScreenRect.Height / s);
            _rectDip = dipRect;
            _hasInitial = true;
            ShowRect(dipRect);
        }
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var p = e.GetPosition(RootGrid);
        _dragging = true;
        _moving = false;
        if (_hasInitial && _rectDip.Contains(p))
        {
            _moving = true;
            _moveOffset = new Point(p.X - _rectDip.Left, p.Y - _rectDip.Top);
        }
        else
        {
            _startDip = p;
            _rectDip = new Rect(p, new Size(0, 0));
        }
        CaptureMouse();
    }

    private void Window_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging) return;
        var p = e.GetPosition(RootGrid);
        if (_moving)
        {
            _rectDip = new Rect(p.X - _moveOffset.X, p.Y - _moveOffset.Y, _rectDip.Width, _rectDip.Height);
        }
        else
        {
            double x = Math.Min(_startDip.X, p.X);
            double y = Math.Min(_startDip.Y, p.Y);
            double w = Math.Abs(p.X - _startDip.X);
            double h = Math.Abs(p.Y - _startDip.Y);
            _rectDip = new Rect(x, y, w, h);
        }
        _hasInitial = true;
        ShowRect(_rectDip);
    }

    private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _dragging = false;
        ReleaseMouseCapture();
        if (_rectDip.Width < 20 || _rectDip.Height < 20)
        {
            _hasInitial = false;
            PreviewBox.Visibility = Visibility.Collapsed;
            SizeTag.Visibility = Visibility.Collapsed;
        }
    }

    private void ShowRect(Rect dipRect)
    {
        PreviewBox.Visibility = Visibility.Visible;
        SizeTag.Visibility = Visibility.Visible;
        PreviewBox.Margin = new Thickness(dipRect.Left, dipRect.Top, 0, 0);
        PreviewBox.Width = dipRect.Width;
        PreviewBox.Height = dipRect.Height;

        var phys = DpiHelper.DipToPhysical(this, dipRect);
        SizeText.Text = $"{(int)Math.Round(phys.Width)} × {(int)Math.Round(phys.Height)} px";
        HintText.Text = $"Размер: {(int)phys.Width}×{(int)phys.Height} · X={phys.Left:F0} Y={phys.Top:F0}";
        PreviewBox.Margin = new Thickness(dipRect.Left, dipRect.Top, 0, 0);
        // Position tags via explicit Canvas-like placement using a TranslateTransform-free Grid alignment.
        PositionTag(phys.Width, phys.Height);
    }

    private void PositionTag(double w, double h)
    {
        // SizeTag placed just below PreviewBox using Margin relative to top-left
        SizeTag.Margin = new Thickness(_rectDip.Left, _rectDip.Bottom + 4, 0, 0);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            DialogResult = false;
            Close();
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = true;
            Confirm();
        }
        else if (e.Key == Key.F4)
        {
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnMouseDoubleClick(MouseButtonEventArgs e)
    {
        e.Handled = true;
        Confirm();
    }

    private void Confirm()
    {
        if (_rectDip.Width < 20 || _rectDip.Height < 20) return;
        var phys = DpiHelper.DipToPhysical(this, _rectDip);
        RegionConfirmed?.Invoke(Rectangle.FromLTRB(
            (int)Math.Round(phys.Left), (int)Math.Round(phys.Top),
            (int)Math.Round(phys.Right), (int)Math.Round(phys.Bottom)));
        DialogResult = true;
        Close();
    }
}
