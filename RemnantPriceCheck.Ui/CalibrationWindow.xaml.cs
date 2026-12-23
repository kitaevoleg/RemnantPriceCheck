using System;
using System.Drawing;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace RemnantPriceCheck.Ui;

public partial class CalibrationWindow : Window, IComponentConnector
{
	private readonly Rectangle _monitor;

	private System.Windows.Point _startDip;

	private Rect _rectDip;

	private bool _dragging;

	private bool _moving;

	private System.Windows.Point _moveOffset;

	private bool _hasInitial;

	private readonly Rectangle _initialScreenRect;

	public event Action<Rectangle>? RegionConfirmed;

	public CalibrationWindow(Rectangle currentScreenRect)
		: this(currentScreenRect, DpiHelper.MonitorBounds(Rectangle.Empty))
	{
	}

	internal CalibrationWindow(Rectangle currentScreenRect, Rectangle monitor)
	{
		_monitor = monitor;
		_initialScreenRect = currentScreenRect;
		InitializeComponent();
		RootGrid.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(110, 0, 0, 0));
		Loaded += OnLoaded;
	}

	private void OnLoaded(object sender, RoutedEventArgs e)
	{
		DpiHelper.MovePhysical(this, _monitor.X, _monitor.Y, _monitor.Width, _monitor.Height);
		Activate();
		Focus();
		if (_monitor.Contains(_initialScreenRect) && _initialScreenRect.Width > 20 && _initialScreenRect.Height > 20)
		{
			double scale = DpiHelper.GetScale(this);
			int left = _monitor.Left;
			int top = _monitor.Top;
			Rect dipRect = (_rectDip = new Rect((double)(_initialScreenRect.Left - left) / scale, (double)(_initialScreenRect.Top - top) / scale, (double)_initialScreenRect.Width / scale, (double)_initialScreenRect.Height / scale));
			_hasInitial = true;
			ShowRect(dipRect);
		}
	}

	private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		System.Windows.Point position = e.GetPosition(RootGrid);
		_dragging = true;
		_moving = false;
		if (_hasInitial && _rectDip.Contains(position))
		{
			_moving = true;
			_moveOffset = new System.Windows.Point(position.X - _rectDip.Left, position.Y - _rectDip.Top);
		}
		else
		{
			_startDip = position;
			_rectDip = new Rect(position, new System.Windows.Size(0.0, 0.0));
		}
		CaptureMouse();
	}

	private void Window_MouseMove(object sender, MouseEventArgs e)
	{
		if (_dragging)
		{
			System.Windows.Point position = e.GetPosition(RootGrid);
			position.X = Math.Clamp(position.X, 0.0, RootGrid.ActualWidth);
			position.Y = Math.Clamp(position.Y, 0.0, RootGrid.ActualHeight);
			if (_moving)
			{
				_rectDip = new Rect(Math.Clamp(position.X - _moveOffset.X, 0.0, Math.Max(0.0, RootGrid.ActualWidth - _rectDip.Width)), Math.Clamp(position.Y - _moveOffset.Y, 0.0, Math.Max(0.0, RootGrid.ActualHeight - _rectDip.Height)), _rectDip.Width, _rectDip.Height);
			}
			else
			{
				double x = Math.Min(_startDip.X, position.X);
				double y = Math.Min(_startDip.Y, position.Y);
				double width = Math.Abs(position.X - _startDip.X);
				double height = Math.Abs(position.Y - _startDip.Y);
				_rectDip = new Rect(x, y, width, height);
			}
			_hasInitial = true;
			ShowRect(_rectDip);
		}
	}

	private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
	{
		_dragging = false;
		ReleaseMouseCapture();
		if (_rectDip.Width < 20.0 || _rectDip.Height < 20.0)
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
		PreviewBox.Margin = new Thickness(dipRect.Left, dipRect.Top, 0.0, 0.0);
		PreviewBox.Width = dipRect.Width;
		PreviewBox.Height = dipRect.Height;
		Rect rect = DpiHelper.DipToPhysical(this, dipRect);
		SizeText.Text = $"{(int)Math.Round(rect.Width)} × {(int)Math.Round(rect.Height)} px";
		HintText.Text = $"Размер: {(int)rect.Width}×{(int)rect.Height} · X={rect.Left:F0} Y={rect.Top:F0}";
		PreviewBox.Margin = new Thickness(dipRect.Left, dipRect.Top, 0.0, 0.0);
		PositionTag(rect.Width, rect.Height);
	}

	private void PositionTag(double w, double h)
	{
		SizeTag.Margin = new Thickness(_rectDip.Left, _rectDip.Bottom + 4.0, 0.0, 0.0);
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		if (e.Key == Key.Escape)
		{
			e.Handled = true;
			DialogResult = false;
			Close();
		}
		else if (e.Key == Key.Return)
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
		if (!(_rectDip.Width < 20.0) && !(_rectDip.Height < 20.0))
		{
			Rect rect = DpiHelper.DipToPhysical(this, _rectDip);
			RegionConfirmed?.Invoke(Rectangle.FromLTRB((int)Math.Round(rect.Left), (int)Math.Round(rect.Top), (int)Math.Round(rect.Right), (int)Math.Round(rect.Bottom)));
			DialogResult = true;
			Close();
		}
	}
}
