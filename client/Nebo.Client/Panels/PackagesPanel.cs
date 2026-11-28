using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Nebo.Client.Core;
using Nebo.Client.Map;

namespace Nebo.Client.Panels;

/// <summary>The controller's six packages: each with its colour (picked from the palette; on the
/// maps it wins over a controller's colour), a name, a frequency, the SRS channel the controller
/// gave it in the SRS tab (if any), a JUMP button that sets that channel to the package's
/// frequency and makes it the one that transmits, and its aircraft (✕ takes one out).
/// Aircraft go in by right-clicking them on a map or in Objects. While the ATC tab shows a
/// carrier, Inbound puts the whole package into that carrier's stack (its runway queue).</summary>
public sealed class PackagesPanel : UserControl
{
    // The theme's brushes, read when the cards are built (rebuilt when the theme changes).
    private static Brush Back => Themes.ThemeBrush.Get("Nebo.Panel");
    private static Brush Card => Themes.ThemeBrush.Get("Nebo.PanelAlt");
    private static Brush Text => Themes.ThemeBrush.Get("Nebo.Text");
    private static Brush Dim => Themes.ThemeBrush.Get("Nebo.TextDim");

    private (Package Package, Button Jump, WrapPanel Members, TextBox Mhz, TextBox Name, Button Inbound, TextBlock Channel, Button Route)[] _cards = [];
    /// <summary>The colours the cards were built with: a new pick rebuilds them.</summary>
    private string _builtColours = "";

    public PackagesPanel()
    {
        Build();
        Loaded += (_, _) =>
        {
            AppState.Store.Changed += Refresh;
            AppState.Packages.Changed += Refresh;
            AppState.Channels.Changed += Refresh;
            Event.EventSession.Instance.Changed += Refresh;
            AppState.Queues.Changed += Refresh;
            AppState.AtcQueueKeyChanged += Refresh;
            Themes.ThemeManager.Changed += Rebuild;
            Refresh();
        };
        Unloaded += (_, _) =>
        {
            AppState.Store.Changed -= Refresh;
            AppState.Packages.Changed -= Refresh;
            AppState.Channels.Changed -= Refresh;
            Event.EventSession.Instance.Changed -= Refresh;
            AppState.Queues.Changed -= Refresh;
            AppState.AtcQueueKeyChanged -= Refresh;
            Themes.ThemeManager.Changed -= Rebuild;
        };
    }

    private void Build()
    {
        Background = Back;
        var stack = new StackPanel { Margin = new Thickness(6) };
        stack.Children.Add(new TextBlock
        {
            Text = "Right-click an own aircraft on a map or in Objects → Add to package. Give a package a channel in the SRS tab; JUMP tunes that channel to the package's frequency and transmits on it at once. A package's colour wins over a controller's on every map.",
            Foreground = Dim, FontSize = 10.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 0, 2, 6),
        });
        _cards = AppState.Packages.All.Select(p => BuildCard(p, stack)).ToArray();
        _builtColours = Colours();
        Content = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private void Rebuild()
    {
        Build();
        Refresh();
    }

    private static string Colours() => string.Join(",", AppState.Packages.All.Select(p => p.Color));

    private (Package, Button, WrapPanel, TextBox, TextBox, Button, TextBlock, Button) BuildCard(Package p, Panel parent)
    {
        var colour = PackageColors.Brush(p.Number);
        var card = new Border { Background = Card, BorderBrush = colour, BorderThickness = new Thickness(5, 1, 1, 1), CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 3, 0, 3), Padding = new Thickness(6, 4, 6, 6) };
        var body = new StackPanel();
        card.Child = body;

        // Tag, name, frequency, channel.
        var head = new DockPanel { LastChildFill = true };
        // The tag is also the colour picker: a click opens the palette.
        var tag = new Border
        {
            Background = colour, CornerRadius = new CornerRadius(2), Padding = new Thickness(5, 0, 5, 0), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
            Cursor = System.Windows.Input.Cursors.Hand, ToolTip = "Click to change the package's colour",
        };
        tag.Child = new TextBlock { Text = p.Tag + " ▾", FontWeight = FontWeights.Bold, Foreground = Brushes.Black, FontSize = 13 };
        tag.MouseLeftButtonUp += (_, _) => OpenPalette(p, tag);
        DockPanel.SetDock(tag, Dock.Left);
        head.Children.Add(tag);

        var channel = new TextBlock { Foreground = Text, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0), ToolTip = "Your SRS channel for this package: picked in the SRS tab" };
        DockPanel.SetDock(channel, Dock.Right);
        head.Children.Add(channel);

        // The open event's routes of this package on the live maps: shown only when it has some.
        var route = new Button { Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(4, 0, 0, 0), FontSize = 11, Visibility = Visibility.Collapsed };
        route.Click += (_, _) =>
        {
            p.ShowRoute = !p.ShowRoute;
            AppState.Packages.Edited();
        };
        DockPanel.SetDock(route, Dock.Right);
        head.Children.Add(route);

        var mhz = new TextBox { Width = 64, Margin = new Thickness(4, 0, 0, 0), ToolTip = "Frequency, MHz (e.g. 251.000)", VerticalContentAlignment = VerticalAlignment.Center };
        mhz.Text = p.Mhz is { } f ? f.ToString("0.000", CultureInfo.InvariantCulture) : "";
        mhz.LostFocus += (_, _) => SetMhz(p, mhz);
        mhz.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) SetMhz(p, mhz); };
        DockPanel.SetDock(mhz, Dock.Right);
        head.Children.Add(mhz);
        var mhzLabel = new TextBlock { Text = "MHz", Foreground = Dim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
        DockPanel.SetDock(mhzLabel, Dock.Right);
        head.Children.Add(mhzLabel);

        var name = new TextBox { Text = p.Name, FontWeight = FontWeights.SemiBold, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "Package name" };
        name.LostFocus += (_, _) =>
        {
            var n = name.Text.Trim();
            if (n.Length == 0 || n == p.Name) return;
            p.Name = n;
            AppState.Packages.Edited();
        };
        head.Children.Add(name);
        body.Children.Add(head);

        // The jump button: only for a package with a channel.
        var jump = new Button { Margin = new Thickness(0, 6, 0, 4), Padding = new Thickness(0, 4, 0, 4), FontSize = 14, FontWeight = FontWeights.Bold, Background = colour, Foreground = Brushes.Black };
        jump.Click += (_, _) =>
        {
            if (AppState.Channels.ForPackage(p.Number) is { } ch) Srs.SrsChannels.Transmit(ch);
        };
        body.Children.Add(jump);

        // Into (or out of) the stack of the carrier the ATC tab shows: shown only then.
        var inbound = new Button { Margin = new Thickness(0, 0, 0, 4), Padding = new Thickness(0, 2, 0, 2), FontWeight = FontWeights.SemiBold, Visibility = Visibility.Collapsed };
        inbound.Click += (_, _) =>
        {
            if (AppState.AtcCarrierId is not { } carrier) return;
            var key = RunwayQueues.CarrierKey(carrier);
            var queue = AppState.Queues.For(key);
            var airborne = InAir(p).ToList();
            if (airborne.Count > 0 && airborne.All(queue.Contains))
                foreach (var id in airborne) AppState.Queues.Remove(key, id);
            else
                foreach (var id in airborne.Where(id => !queue.Contains(id))) AppState.Queues.Add(key, id, QueueKind.Arrival);
        };
        body.Children.Add(inbound);

        var members = new WrapPanel();
        body.Children.Add(members);
        parent.Children.Add(card);
        return (p, jump, members, mhz, name, inbound, channel, route);
    }

    /// <summary>The palette under a package's tag: 12 colours, the package's ringed; a click picks and closes.</summary>
    private static void OpenPalette(Package p, FrameworkElement under)
    {
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 6, Margin = new Thickness(6) };
        var popup = new System.Windows.Controls.Primitives.Popup
        {
            PlacementTarget = under, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true,
            Child = new Border { Background = Card, BorderBrush = Dim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Child = grid },
        };
        foreach (var hex in PackagePalette.Colors)
        {
            var on = string.Equals(hex, p.Color, StringComparison.OrdinalIgnoreCase);
            var swatch = new Border
            {
                Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Margin = new Thickness(3), Background = PackageColors.BrushOf(hex),
                BorderBrush = on ? Text : Brushes.Transparent, BorderThickness = new Thickness(on ? 2.5 : 0), Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = AppState.Packages.All.FirstOrDefault(o => o != p && string.Equals(o.Color, hex, StringComparison.OrdinalIgnoreCase)) is { } other
                    ? $"{other.Tag} has this colour" : null,
            };
            swatch.MouseLeftButtonUp += (_, _) =>
            {
                popup.IsOpen = false;
                if (string.Equals(p.Color, hex, StringComparison.OrdinalIgnoreCase)) return;
                p.Color = hex;
                AppState.Packages.Edited();
            };
            grid.Children.Add(swatch);
        }
        popup.IsOpen = true;
    }

    private static void SetMhz(Package p, TextBox box)
    {
        var text = box.Text.Trim().Replace(',', '.');
        double? mhz = text.Length == 0 ? null
            : double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v is >= 1 and <= 1000 ? v : p.Mhz;
        box.Text = mhz is { } f ? f.ToString("0.000", CultureInfo.InvariantCulture) : "";
        if (mhz == p.Mhz) return;
        if (AppState.Channels.ForPackage(p.Number) is { } ch) Srs.SrsChannels.Set(ch, mhz);  // the package's frequency, and its channel tuned
        else
        {
            p.Mhz = mhz;
            AppState.Packages.Edited();
        }
    }

    private void Refresh()
    {
        using var perf = RenderStats.Measure("panel: packages");
        if (Colours() != _builtColours)
        {
            Rebuild();  // a colour was picked: the cards are drawn in it
            return;
        }
        var store = AppState.Store;
        var carrier = AppState.AtcCarrierId;
        var carrierName = carrier is { } cid && store.Carriers.FirstOrDefault(c => c.Id == cid) is { } ci ? CarrierGeometry.Label(ci.Type) : "";
        var plan = Event.EventSession.Instance.Plan;
        foreach (var (p, jump, members, mhzBox, nameBox, inbound, channelText, route) in _cards)
        {
            var airborne = InAir(p).ToList();
            inbound.Visibility = carrier is not null && airborne.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (carrier is { } cv)
            {
                var queue = AppState.Queues.For(RunwayQueues.CarrierKey(cv));
                var inStack = airborne.Count > 0 && airborne.All(queue.Contains);
                inbound.Content = inStack ? $"✓ In the {carrierName} stack  ·  click: out" : $"Inbound ▸ {carrierName}";
                inbound.ToolTip = inStack ? "Take the package out of the carrier's stack" : "Put the package's airborne aircraft into the carrier's stack (its runway queue) as one group";
            }
            // Edited in another window (or by code): show it here unless being typed in.
            if (!mhzBox.IsKeyboardFocusWithin) mhzBox.Text = p.Mhz is { } m ? m.ToString("0.000", CultureInfo.InvariantCulture) : "";
            if (!nameBox.IsKeyboardFocusWithin) nameBox.Text = p.Name;
            var ch = AppState.Channels.ForPackage(p.Number);
            channelText.Text = ch is { } c ? $"CH{c}" : "no CH";
            channelText.Foreground = ch is null ? Dim : Text;
            channelText.ToolTip = ch is null ? "No channel yet: give this package one in the SRS tab" : "Your SRS channel for this package (SRS tab)";
            jump.Visibility = ch is null ? Visibility.Collapsed : Visibility.Visible;
            var routes = plan?.Groups.Count(g => g.IsFlight && g.Visible && g.Package == p.Number) ?? 0;
            route.Visibility = routes > 0 ? Visibility.Visible : Visibility.Collapsed;
            route.Content = p.ShowRoute ? "Route ●" : "Route ○";
            route.Background = p.ShowRoute ? PackageColors.Brush(p.Number) : Card;
            route.Foreground = p.ShowRoute ? Brushes.Black : Dim;
            route.ToolTip = $"{(p.ShowRoute ? "Hide" : "Show")} the event's route{(routes == 1 ? "" : "s")} of this package on the maps ({routes} flight{(routes == 1 ? "" : "s")})";
            jump.Content = p.Mhz is { } f ? $"▶ JUMP  ·  CH{ch}  ·  {f:0.000}" : $"set a frequency for CH{ch}";
            jump.IsEnabled = ch is not null && p.Mhz is not null;
            members.Children.Clear();
            foreach (var id in p.Members)
            {
                if (store.Find(id)?.Unit is not { } u) continue;
                var chip = new Border { Background = Back, BorderBrush = PackageColors.Brush(p.Number), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 2, 4, 2), Padding = new Thickness(5, 1, 2, 1) };
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                var type = u.Type is null ? "" : " " + Symbology.ShortType(u.Type);
                row.Children.Add(new TextBlock { Foreground = Text, VerticalAlignment = VerticalAlignment.Center, Text = $"{Symbology.NameOf(u) ?? $"#{id}"}{type}  {(u.AltFt ?? 0) / 100:000}" });
                var remove = new Button { Content = "✕", Width = 18, Height = 18, Padding = new Thickness(0), Margin = new Thickness(4, 0, 0, 0), FontSize = 10, ToolTip = "Take out of the package" };
                remove.Click += (_, _) => AppState.Packages.Remove(id);
                row.Children.Add(remove);
                chip.Child = row;
                members.Children.Add(chip);
            }
            if (members.Children.Count == 0)
                members.Children.Add(new TextBlock { Text = "No aircraft", Foreground = Dim, FontSize = 11 });
        }
    }

    /// <summary>The package's aircraft in the air (those on a deck have no stack slot).</summary>
    private static IEnumerable<long> InAir(Package p) =>
        p.Members.Where(id => AppState.Store.Find(id)?.Unit is { } u && ((u.Spd ?? 0) >= 40 || (u.Alt ?? 0) >= 60));

    private static Brush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
