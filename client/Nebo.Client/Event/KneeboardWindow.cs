using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Nebo.Client.Event;

/// <summary>The event's kneeboard pages, one at a time: ← / → (or the buttons) for the previous
/// and next page, the mouse wheel zooms, dragging pans, 0 or "Fit" fits the page, Esc closes.
/// One window, reused: opening another page brings it to the front on that page.</summary>
public sealed class KneeboardWindow : Window
{
    private static KneeboardWindow? _open;

    private readonly Image _image = new() { Stretch = Stretch.Uniform };
    private readonly ScrollViewer _scroll = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly TextBlock _caption = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly ScaleTransform _zoom = new(1, 1);
    private IReadOnlyList<string> _pages = [];
    private int _index;
    private bool _fit = true;
    private Point? _dragFrom;

    /// <summary>Shows <paramref name="page"/> of the open event's kneeboard pages.</summary>
    public static void Show(Window? owner, IReadOnlyList<string> pages, string page)
    {
        if (_open is null)
        {
            _open = new KneeboardWindow { Owner = owner };
            _open.Closed += (_, _) => _open = null;
            _open.Show();
        }
        _open._pages = pages;
        _open.Go(Math.Max(0, pages.ToList().IndexOf(page)));
        _open.Activate();
    }

    /// <summary>Snapshot aid: what the viewer shows (caption and image size), or null when closed.</summary>
    public static string? DebugState => _open is null ? null
        : _open._caption.Text + (_open._image.Source is BitmapSource b ? $" [{b.PixelWidth}x{b.PixelHeight}]" : " [no image]");

    /// <summary>Closes the viewer (the event was closed or another opened).</summary>
    public static void CloseIfOpen() => _open?.Close();

    private KneeboardWindow()
    {
        Title = "Kneeboard";
        Width = 620;
        Height = 860;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "Nebo.Panel");
        SetResourceReference(ForegroundProperty, "Nebo.Text");

        var prev = new Button { Content = "◀", Padding = new Thickness(10, 2, 10, 2), ToolTip = "Previous page (←)" };
        var next = new Button { Content = "▶", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(4, 0, 0, 0), ToolTip = "Next page (→)" };
        var fit = new Button { Content = "Fit", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(4, 0, 0, 0), ToolTip = "Fit the page in the window (0)" };
        prev.Click += (_, _) => Go(_index - 1);
        next.Click += (_, _) => Go(_index + 1);
        fit.Click += (_, _) => Fit();
        _caption.SetResourceReference(TextBlock.ForegroundProperty, "Nebo.Text");
        var bar = new DockPanel { Margin = new Thickness(8, 6, 8, 6) };
        foreach (var b in new UIElement[] { prev, next, fit }) { DockPanel.SetDock(b, Dock.Left); bar.Children.Add(b); }
        bar.Children.Add(_caption);

        _image.LayoutTransform = _zoom;
        _scroll.Content = _image;
        _scroll.PreviewMouseWheel += (_, e) =>
        {
            _fit = false;
            var factor = e.Delta > 0 ? 1.15 : 1 / 1.15;
            var s = Math.Clamp(_zoom.ScaleX * factor, 0.1, 8);
            _zoom.ScaleX = _zoom.ScaleY = s;
            e.Handled = true;
        };
        _scroll.PreviewMouseLeftButtonDown += (_, e) =>
        {
            _dragFrom = e.GetPosition(_scroll);
            _scroll.CaptureMouse();
        };
        _scroll.PreviewMouseMove += (_, e) =>
        {
            if (_dragFrom is not { } from) return;
            var at = e.GetPosition(_scroll);
            _scroll.ScrollToHorizontalOffset(_scroll.HorizontalOffset - (at.X - from.X));
            _scroll.ScrollToVerticalOffset(_scroll.VerticalOffset - (at.Y - from.Y));
            _dragFrom = at;
        };
        _scroll.PreviewMouseLeftButtonUp += (_, _) =>
        {
            _dragFrom = null;
            _scroll.ReleaseMouseCapture();
        };
        _scroll.SizeChanged += (_, _) => { if (_fit) Fit(); };

        var root = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top);
        root.Children.Add(bar);
        root.Children.Add(_scroll);
        Content = root;

        PreviewKeyDown += (_, e) =>
        {
            switch (e.Key)
            {
                case Key.Left or Key.PageUp: Go(_index - 1); break;
                case Key.Right or Key.PageDown or Key.Space: Go(_index + 1); break;
                case Key.D0 or Key.NumPad0: Fit(); break;
                case Key.Escape: Close(); break;
                default: return;
            }
            e.Handled = true;
        };
    }

    private void Go(int index)
    {
        if (_pages.Count == 0) return;
        _index = (index % _pages.Count + _pages.Count) % _pages.Count;  // wraps round
        var name = _pages[_index];
        _caption.Text = $"{_index + 1} / {_pages.Count}   {Label(name)}";
        _image.Source = Decode(EventSession.Instance.KneeboardPage(name));
        if (_image.Source is null) _caption.Text += "   (not an image NEBO can show)";
        _fit = true;
        Dispatcher.BeginInvoke(Fit, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    /// <summary>"KNEEBOARD/F-16C_50/IMAGES/brief.png" → "F-16C_50 · brief.png".</summary>
    public static string Label(string entry)
    {
        var parts = entry.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !p.Equals("KNEEBOARD", StringComparison.OrdinalIgnoreCase) && !p.Equals("IMAGES", StringComparison.OrdinalIgnoreCase)).ToList();
        return string.Join(" · ", parts);
    }

    private void Fit()
    {
        _fit = true;
        if (_image.Source is not BitmapSource b || b.PixelWidth == 0 || _scroll.ViewportWidth <= 0) return;
        var s = Math.Min((_scroll.ViewportWidth - 4) / b.Width, (_scroll.ViewportHeight - 4) / b.Height);
        _zoom.ScaleX = _zoom.ScaleY = Math.Max(0.05, s);
    }

    private static BitmapSource? Decode(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0) return null;
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = new MemoryStream(bytes);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or IOException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }
}
