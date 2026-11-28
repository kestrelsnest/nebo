using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Nebo.Client.Core.Event;
using Nebo.Client.Event;
using Nebo.Client.Map;

namespace Nebo.Client.Panels;

/// <summary>The Event tab's panel. A mission maker opens a mission (.miz), keeps or leaves out
/// its flights, objects and zones (ticks; on the map: click, Ctrl+click, Ctrl+drag box, Del),
/// draws zones of their own, puts flights in packages 1–6 (Ctrl+Z undoes) and saves an event
/// file; the event's controllers open that file read-only and put its flights into their own
/// packages (kept per file). The mission's kneeboard pages open in a viewer. Sections fold.</summary>
public sealed class EventPanel : UserControl
{
    private static Brush Back => Themes.ThemeBrush.Get("Nebo.Panel");
    private static Brush HeaderBack => Themes.ThemeBrush.Get("Nebo.PanelAlt");
    private static Brush Line => Themes.ThemeBrush.Get("Nebo.Border");
    private static Brush Text => Themes.ThemeBrush.Get("Nebo.Text");
    private static Brush Dim => Themes.ThemeBrush.Get("Nebo.TextDim");
    private static Brush Warn => Themes.ThemeBrush.Get("Nebo.Warn");
    private static Brush Picked => Themes.ThemeBrush.Get("Nebo.AccentSoft");

    /// <summary>Folded sections by key; kept while the app runs. Objects start folded.</summary>
    private static readonly Dictionary<string, bool> Folded = [];

    private readonly StackPanel _body = new() { Margin = new Thickness(8) };
    private readonly TextBlock _title = new() { FontWeight = FontWeights.Bold, FontSize = 14, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _info = new() { FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 3) };
    private readonly TextBlock _problem = new() { FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 4) };
    private readonly Border _selection = new() { Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 6, 0, 4), CornerRadius = new CornerRadius(3) };
    private readonly TextBlock _selectionText = new() { VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _hint = new() { FontSize = 10.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 6) };
    private readonly StackPanel _lists = new();
    private readonly Button _save = Bar("Save", "Save what is kept (ticked) as an event file for the event's ATC/GCI");
    private readonly Button _saveAs = Bar("Save as…", "Save the event file under another name");
    private readonly Button _close = Bar("Close", null);
    private readonly Button _undo = Bar("Undo", "Undo the last edit (Ctrl+Z)");
    private readonly WrapPanel _zoneTools = new() { Margin = new Thickness(0, 2, 0, 2) };
    private readonly Button _circle = Bar("New circle zone", "Press on the map at the centre and drag to the edge (a click: 5 NM)");
    private readonly Button _polygon = Bar("New polygon zone", "Click the corners on the map; click the first corner, double-click or Enter to close");
    private readonly TextBlock _drawing = new() { FontSize = 11, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) };
    private readonly Button _hide = Bar("Hide", null);
    private readonly WrapPanel _packageLine = new() { Margin = new Thickness(0, 5, 0, 0) };
    private readonly DockPanel _nameLine = new() { Margin = new Thickness(0, 5, 0, 0) };
    private readonly TextBox _zoneName = new() { MinWidth = 120, Padding = new Thickness(3, 1, 3, 1), VerticalContentAlignment = VerticalAlignment.Center };
    private readonly WrapPanel _colourLine = new() { Margin = new Thickness(0, 5, 0, 0) };
    /// <summary>The zone the name box edits, and whether this round of typing is kept for undo.</summary>
    private EventZone? _nameZone;
    private bool _nameKept;

    public EventPanel()
    {
        var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        var open = Bar("Open mission (.miz)…", "Read a DCS mission: its flights, routes, units and zones on the Event map");
        open.FontWeight = FontWeights.SemiBold;
        var openEvent = Bar("Open event file…", "Open an event file a mission maker shared (read-only)");
        open.Click += (_, _) => OpenMission();
        openEvent.Click += (_, _) => OpenEvent();
        _save.Click += (_, _) => SaveEvent(ask: false);
        _saveAs.Click += (_, _) => SaveEvent(ask: true);
        _close.Click += (_, _) => { if (KeepChanges()) CloseEvent(); };
        _undo.Click += (_, _) => EventSession.Instance.Undo();
        foreach (var b in new[] { open, openEvent, _save, _saveAs, _undo, _close }) bar.Children.Add(b);
        _body.Children.Add(bar);
        _body.Children.Add(_title);
        _body.Children.Add(_info);
        _body.Children.Add(_problem);

        _circle.Click += (_, _) => ToggleTool(EventSession.ZoneTool.Circle);
        _polygon.Click += (_, _) => ToggleTool(EventSession.ZoneTool.Polygon);
        _zoneTools.Children.Add(_circle);
        _zoneTools.Children.Add(_polygon);
        _body.Children.Add(_zoneTools);
        _body.Children.Add(_drawing);

        var selBar = new DockPanel();
        var clear = Bar("Clear", "Clear the selection (Esc)");
        _hide.Click += (_, _) => EventSession.Instance.HideSelected();
        clear.Click += (_, _) => EventSession.Instance.ClearSelection();
        DockPanel.SetDock(clear, Dock.Right);
        DockPanel.SetDock(_hide, Dock.Right);
        selBar.Children.Add(clear);
        selBar.Children.Add(_hide);
        selBar.Children.Add(_selectionText);

        // A selected zone: its name (typed in place) and colour; selected flights: their package.
        var nameLabel = new TextBlock { Text = "Name", Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(nameLabel, Dock.Left);
        _nameLine.Children.Add(nameLabel);
        _nameLine.Children.Add(_zoneName);
        _zoneName.GotKeyboardFocus += (_, _) => _nameKept = false;
        _zoneName.TextChanged += (_, _) => NameTyped();
        _zoneName.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Escape)) return;
            Keyboard.ClearFocus();  // the map's keys work again
            e.Handled = true;
        };
        var selStack = new StackPanel();
        selStack.Children.Add(selBar);
        selStack.Children.Add(_nameLine);
        selStack.Children.Add(_colourLine);
        selStack.Children.Add(_packageLine);
        _selection.Child = selStack;
        _body.Children.Add(_selection);
        _body.Children.Add(_hint);
        _body.Children.Add(_lists);
        Content = new ScrollViewer { Content = _body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Loaded += (_, _) =>
        {
            EventSession.Instance.Changed += Rebuild;
            Themes.ThemeManager.Changed += Rebuild;
            Rebuild();
        };
        Unloaded += (_, _) =>
        {
            EventSession.Instance.Changed -= Rebuild;
            Themes.ThemeManager.Changed -= Rebuild;
        };
    }

    private static Button Bar(string text, string? tip) =>
        new() { Content = text, Padding = new Thickness(9, 2, 9, 2), Margin = new Thickness(0, 0, 5, 4), ToolTip = tip };

    private static readonly Dictionary<string, Brush> ZoneBrushes = ZoneColors.All.ToDictionary(
        c => c.Name, c => (Brush)Frozen(new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B))));

    private static Brush Frozen(SolidColorBrush b)
    {
        b.Freeze();
        return b;
    }

    public static Brush ZoneBrush(EventZone z) => ZoneBrushes[ZoneColors.Normal(z.Color)];

    private static void ToggleTool(EventSession.ZoneTool tool)
    {
        var s = EventSession.Instance;
        if (s.Tool == tool) s.CancelZone();
        else s.StartZone(tool);
    }

    /// <summary>The name box: each keystroke names the zone (kept for undo once per round of typing).</summary>
    private void NameTyped()
    {
        var s = EventSession.Instance;
        if (_nameZone is not { } z || !s.Editable || _zoneName.Text == z.Name) return;
        if (!_nameKept)
        {
            s.Snapshot();
            _nameKept = true;
        }
        z.Name = _zoneName.Text;
        s.Edited();
    }

    /// <summary>The selection bar's editors: name and colour for zones, package for flights.</summary>
    private void FillEditors(EventSession s)
    {
        var single = s.SingleZone;
        if (!ReferenceEquals(single, _nameZone))
        {
            _nameZone = single;
            _nameKept = false;
            _zoneName.Text = single?.Name ?? "";
        }
        _nameLine.Visibility = single is null ? Visibility.Collapsed : Visibility.Visible;
        _zoneName.Background = Back;
        _zoneName.Foreground = Text;
        _zoneName.BorderBrush = Line;
        if (single is not null && ReferenceEquals(s.NewZone, single))
        {
            s.NewZone = null;
            Dispatcher.BeginInvoke(() =>
            {
                _zoneName.Focus();
                _zoneName.SelectAll();
            }, System.Windows.Threading.DispatcherPriority.Input);
        }

        _colourLine.Children.Clear();
        var zones = s.SelectedZones.ToList();
        _colourLine.Visibility = zones.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (zones.Count > 0)
        {
            _colourLine.Children.Add(new TextBlock { Text = "Colour", Foreground = Text, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
            foreach (var name in ZoneColors.Names)
            {
                var on = zones.All(z => ZoneColors.Normal(z.Color) == name);
                var swatch = new Border
                {
                    Width = 18, Height = 18, Margin = new Thickness(0, 0, 5, 0), CornerRadius = new CornerRadius(9),
                    Background = ZoneBrushes[name], BorderBrush = on ? Text : Line, BorderThickness = new Thickness(on ? 2.5 : 1),
                    Cursor = Cursors.Hand, ToolTip = name,
                };
                var colour = name;
                swatch.MouseLeftButtonUp += (_, e) =>
                {
                    e.Handled = true;
                    if (zones.All(z => z.Color == colour)) return;
                    s.Edit(() => { foreach (var z in zones) z.Color = colour; });
                };
                _colourLine.Children.Add(swatch);
            }
        }

        _packageLine.Children.Clear();
        var flights = s.SelectedFlights;
        _packageLine.Visibility = flights.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (flights.Count > 0)
        {
            _packageLine.Children.Add(new TextBlock { Text = "Package", Foreground = Text, Margin = new Thickness(0, 0, 8, 4), VerticalAlignment = VerticalAlignment.Center });
            for (var n = 0; n <= Core.PackageBook.Count; n++)
            {
                var on = flights.All(g => g.Package == n);
                var b = Bar(n == 0 ? "None" : $"P{n}", n == 0 ? "Not in a package" : $"Put the selected flights in package {n}");
                b.FontWeight = on ? FontWeights.Bold : FontWeights.Normal;
                if (n > 0) b.Foreground = PackageColors.Brush(n);
                b.BorderBrush = on ? Text : Line;
                b.BorderThickness = new Thickness(on ? 2 : 1);
                var package = n;
                b.Click += (_, _) => s.SetPackage(flights, package);
                _packageLine.Children.Add(b);
            }
        }
    }

    private static string? Folder => AppState.Settings.EventFolder is { } d && System.IO.Directory.Exists(d) ? d : null;

    private static void Remember(string file) => AppState.Settings.EventFolder = System.IO.Path.GetDirectoryName(file);

    private static void CloseEvent()
    {
        Event.KneeboardWindow.CloseIfOpen();
        EventSession.Instance.Close();
    }

    /// <summary>Unsaved edits: asks to save them first. False: the controller cancelled.</summary>
    private bool KeepChanges()
    {
        var s = EventSession.Instance;
        if (!s.Editable || !s.Dirty) return true;
        var answer = MessageBox.Show(Window.GetWindow(this), "Save the changes to this event first?", "Event",
            MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        return answer switch
        {
            MessageBoxResult.Yes => SaveEvent(ask: false),
            MessageBoxResult.No => true,
            _ => false,
        };
    }

    private void OpenMission()
    {
        if (!KeepChanges()) return;
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "DCS mission (*.miz)|*.miz", Title = "Open a mission for the event", InitialDirectory = Folder };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        Remember(dialog.FileName);
        Event.KneeboardWindow.CloseIfOpen();
        Try("Open mission", () => EventSession.Instance.OpenMission(dialog.FileName));
    }

    private void OpenEvent()
    {
        if (!KeepChanges()) return;
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = $"NEBO event (*{EventFile.Extension})|*{EventFile.Extension}", Title = "Open an event file", InitialDirectory = Folder };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        Remember(dialog.FileName);
        Event.KneeboardWindow.CloseIfOpen();
        Try("Open event file", () => EventSession.Instance.OpenEvent(dialog.FileName));
    }

    /// <summary>Save: to the file it was saved to before, without asking; Save as (or never saved):
    /// asks where. True when saved.</summary>
    private bool SaveEvent(bool ask)
    {
        var s = EventSession.Instance;
        if (s.Plan is not { } plan || !s.Editable) return false;
        var file = ask ? null : s.SavedPath;
        if (file is null)
        {
            var name = string.Concat(plan.Name.Split(System.IO.Path.GetInvalidFileNameChars())).Trim();
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = $"NEBO event (*{EventFile.Extension})|*{EventFile.Extension}", Title = "Save the event for ATC/GCI",
                FileName = (name.Length > 0 ? name : "event") + EventFile.Extension, DefaultExt = EventFile.Extension,
                InitialDirectory = s.SavedPath is { } was ? System.IO.Path.GetDirectoryName(was) : Folder,
            };
            if (dialog.ShowDialog(Window.GetWindow(this)) != true) return false;
            file = dialog.FileName;
            Remember(file);
        }
        var saved = false;
        Try("Save event file", () =>
        {
            s.SaveEvent(file);
            saved = true;
            var flights = plan.Groups.Count(g => g.IsFlight && g.Visible);
            var objects = plan.Groups.Count(g => !g.IsFlight && g.Visible);
            MessageTray.Info($"Event saved: {System.IO.Path.GetFileName(file)}",
                $"{flights} flights, {objects} object groups, {plan.Zones.Count(z => z.Visible)} zones; share the file with the event's controllers");
        });
        return saved;
    }

    private void Try(string title, Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException or FormatException)
        {
            MessageBox.Show(Window.GetWindow(this), ex.Message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // Rebuilt whole on every change: the lists are a few hundred rows at most.
    private void Rebuild()
    {
        using var perf = RenderStats.Measure("panel: event");
        Background = Back;
        _title.Foreground = Text;
        _info.Foreground = Dim;
        _problem.Foreground = Warn;
        _hint.Foreground = Dim;
        _selectionText.Foreground = Text;
        _selection.Background = Picked;
        _lists.Children.Clear();
        var s = EventSession.Instance;
        _close.Visibility = s.Plan is null ? Visibility.Collapsed : Visibility.Visible;
        _save.Visibility = _saveAs.Visibility = _undo.Visibility = _zoneTools.Visibility = s.Editable ? Visibility.Visible : Visibility.Collapsed;
        _undo.IsEnabled = s.CanUndo;
        _circle.IsEnabled = _polygon.IsEnabled = s.Theatre is not null;
        _circle.FontWeight = s.Tool == EventSession.ZoneTool.Circle ? FontWeights.Bold : FontWeights.Normal;
        _polygon.FontWeight = s.Tool == EventSession.ZoneTool.Polygon ? FontWeights.Bold : FontWeights.Normal;
        _drawing.Foreground = Warn;
        _drawing.Text = s.Tool switch
        {
            EventSession.ZoneTool.Circle => "Drawing a circle: press at the centre, drag to the edge (a click makes 5 NM) · Esc cancels",
            EventSession.ZoneTool.Polygon => $"Drawing a polygon ({s.Draft.Count} corner{Plural(s.Draft.Count)}): click the corners · click the first one, double-click or Enter closes · Esc cancels",
            _ => "",
        };
        _drawing.Visibility = s.Tool == EventSession.ZoneTool.None ? Visibility.Collapsed : Visibility.Visible;
        _selection.Visibility = s.Editable && s.HasSelection ? Visibility.Visible : Visibility.Collapsed;
        var ownZones = s.SelectedZones.Any(z => !z.FromMission);
        _hide.Content = ownZones ? "Hide / delete" : "Hide";
        _hide.ToolTip = ownZones ? "Leave the selected out of the event; zones you drew are deleted (Del)" : "Leave the selected out of the event (Del)";
        FillEditors(s);
        if (s.Plan is not { } plan)
        {
            _title.Text = "No event open";
            _info.Text = "Mission maker: open the DCS mission (.miz), untick what the event's controllers should not see, " +
                         "then save an event file and share it. ATC/GCI: open the event file you were given.";
            _problem.Visibility = Visibility.Collapsed;
            _hint.Visibility = Visibility.Collapsed;
            return;
        }
        _title.Text = (s.Dirty ? "● " : "") + plan.Name;
        _title.ToolTip = s.Dirty ? "Changed since it was opened or saved" : s.SavedPath is { } sp ? $"Saved to {sp}" : null;
        var flights = plan.Groups.Count(g => g.IsFlight);
        var from = s.Editable ? s.SavedPath is { } saved ? $" · saved to {System.IO.Path.GetFileName(saved)}" : ""
            : " · event file" + (plan.Author is { } a ? $" from {a}" : "") + (plan.SavedAt is { } at ? $", saved {at.ToLocalTime():yyyy-MM-dd HH:mm}" : "") +
              " · read-only: put its flights into your packages";
        _info.Text = $"{plan.Theatre} · {plan.Date:yyyy-MM-dd} {plan.StartText} · {flights} flights, {plan.Groups.Count - flights} object groups, " +
                     $"{plan.Zones.Count} zones, {plan.Kneeboards.Count} kneeboard pages{from}";
        _problem.Text = s.TheatreProblem ?? "";
        _problem.Visibility = s.TheatreProblem is null ? Visibility.Collapsed : Visibility.Visible;
        _hint.Visibility = s.Editable ? Visibility.Visible : Visibility.Collapsed;
        _hint.Text = "Map: click a group or zone to select it · Ctrl+click adds or removes · Ctrl+drag a box · drag a selected zone to move it, " +
                     "its white handles to resize · Del hides the selection · Esc clears · Ctrl+Z undoes";
        if (s.HasSelection)
        {
            var groups = plan.Groups.Count(g => g.Units.Any(s.SelectedUnits.Contains));
            _selectionText.Text = $"Selected: {s.SelectedUnits.Count} unit{Plural(s.SelectedUnits.Count)} in {groups} group{Plural(groups)}" +
                                  (s.SelectedZones.Count > 0 ? $", {s.SelectedZones.Count} zone{Plural(s.SelectedZones.Count)}" : "");
        }

        foreach (var side in new[] { "blue", "red", "neutrals" })
        {
            var groups = plan.Groups.Where(g => g.Coalition == side).ToList();
            if (groups.Count == 0) continue;
            var sideName = side.ToUpperInvariant();
            var flightGroups = groups.Where(g => g.IsFlight).OrderBy(g => g.Callsign).ToList();
            if (flightGroups.Count > 0)
            {
                var rows = Section($"{side}:flights", $"{sideName} · FLIGHTS", flightGroups, s.Editable, foldedAtFirst: false);
                foreach (var g in flightGroups)
                {
                    var detail = $"{g.Types}{(g.FrequencyText.Length > 0 ? " · " + g.FrequencyText : "")} · {g.Route.Count} point{Plural(g.Route.Count)}{(g.HasPlayers ? " · players" : "")}";
                    GroupRow(rows, g, (g.Package > 0 ? $"P{g.Package} " : "") + g.Callsign, detail, s);
                }
            }
            // Objects by kind, each kind with a tick for all its groups at once.
            var kinds = new (string Key, string Label, Func<EventGroup, bool> Is)[]
            {
                ("sam", "SAM / AAA", g => g.IsAirDefence),
                ("vehicle", "GROUND", g => g.Category == "vehicle" && !g.IsAirDefence),
                ("ship", "SHIPS", g => g.Category == "ship"),
                ("static", "STATICS", g => g.Category == "static"),
            };
            foreach (var (key, label, isKind) in kinds)
            {
                var objects = groups.Where(isKind).OrderBy(g => g.Name).ToList();
                if (objects.Count == 0) continue;
                var rows = Section($"{side}:{key}", $"{sideName} · {label}", objects, s.Editable, foldedAtFirst: true);
                foreach (var g in objects) GroupRow(rows, g, g.Name, g.Types + (key == "sam" && SamRangeNm(g) is { } nm ? $" · ring {nm:0} NM" : ""), s);
            }
        }
        if (plan.Zones.Count > 0)
        {
            var visible = plan.Zones.Count(z => z.Visible);
            var rows = Header("zones", "ZONES", plan.Zones.Count, visible == plan.Zones.Count ? true : visible > 0 ? null : false, s.Editable, false,
                v => { foreach (var z in plan.Zones) z.Visible = v; });
            // Zones the mission maker drew first, then the mission's by name.
            foreach (var z in plan.Zones.OrderBy(z => z.FromMission).ThenBy(z => z.Name))
            {
                var tick = Tick(z.Visible, s.Editable, v => z.Visible = v);
                var shape = (z.IsPolygon ? $"polygon, {z.Verts!.Count} points" : $"circle {z.Radius / 1852:0.0} NM") + (z.FromMission ? "" : " · drawn");
                var row = Row(tick, z.Name.Length > 0 ? z.Name : "(no name)", shape, ZoneBrush(z), s.SelectedZones.Contains(z));
                if (s.Editable)
                    row.MouseLeftButtonUp += (_, _) =>
                    {
                        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) s.Toggle([], z);
                        else s.Select([], [z], add: false);
                    };
                rows.Children.Add(row);
            }
        }
        Kneeboards(plan);
    }

    /// <summary>The mission's kneeboard pages by folder (all aircraft, per type, per unit); a click opens the viewer.</summary>
    private void Kneeboards(EventPlan plan)
    {
        if (plan.Kneeboards.Count == 0) return;
        var rows = Header("kneeboards", "KNEEBOARDS", plan.Kneeboards.Count, null, editable: false, foldedAtFirst: true, _ => { });
        foreach (var folder in plan.Kneeboards.GroupBy(k => Event.KneeboardWindow.Label(k).Split(" · ") is { Length: > 1 } parts ? parts[0] : "All aircraft"))
        {
            rows.Children.Add(new TextBlock { Text = folder.Key, FontWeight = FontWeights.SemiBold, FontSize = 11, Foreground = Dim, Margin = new Thickness(0, 4, 0, 1) });
            foreach (var page in folder)
            {
                var link = new TextBlock
                {
                    Text = System.IO.Path.GetFileName(page), Foreground = Text, Cursor = Cursors.Hand, Margin = new Thickness(8, 1, 0, 1),
                    TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = "Open the page",
                };
                link.MouseLeftButtonUp += (_, _) => Event.KneeboardWindow.Show(Window.GetWindow(this), plan.Kneeboards, page);
                rows.Children.Add(link);
            }
        }
    }

    private static string Plural(int n) => n == 1 ? "" : "s";

    /// <summary>The longest threat ring of a SAM group, NM.</summary>
    private static double? SamRangeNm(EventGroup g) =>
        g.Units.Select(u => Core.ThreatRanges.MetersFor(u.Type)).Max() is { } m ? m / 1852 : null;

    /// <summary>A section of groups: its header (fold arrow, tick for all, name, count) and the
    /// panel its rows go in.</summary>
    private StackPanel Section(string key, string text, IReadOnlyList<EventGroup> groups, bool editable, bool foldedAtFirst)
    {
        var units = groups.SelectMany(g => g.Units).ToList();
        var on = units.All(u => u.Visible) ? true : units.Any(u => u.Visible) ? (bool?)null : false;
        return Header(key, text, groups.Count, on, editable, foldedAtFirst, v => { foreach (var u in units) u.Visible = v; });
    }

    private StackPanel Header(string key, string text, int count, bool? on, bool editable, bool foldedAtFirst, Action<bool> set)
    {
        var folded = Folded.TryGetValue(key, out var f) ? f : foldedAtFirst;
        var rows = new StackPanel { Margin = new Thickness(6, 4, 0, 2), Visibility = folded ? Visibility.Collapsed : Visibility.Visible };
        var arrow = new TextBlock { Text = folded ? "▸" : "▾", Width = 14, FontSize = 12, Foreground = Dim, VerticalAlignment = VerticalAlignment.Center };
        var tick = Tick(on, editable, set);
        tick.Margin = new Thickness(0, 0, 6, 0);
        tick.VerticalAlignment = VerticalAlignment.Center;
        tick.ToolTip = editable ? "All of them: keep in the event, or leave out" : null;
        var name = new TextBlock { Text = text, FontWeight = FontWeights.Bold, FontSize = 11.5, Foreground = Text, VerticalAlignment = VerticalAlignment.Center };
        var n = new TextBlock { Text = count.ToString(), FontSize = 11, Foreground = Dim, VerticalAlignment = VerticalAlignment.Center };
        var line = new DockPanel();
        DockPanel.SetDock(arrow, Dock.Left);
        DockPanel.SetDock(tick, Dock.Left);
        DockPanel.SetDock(n, Dock.Right);
        line.Children.Add(arrow);
        line.Children.Add(tick);
        line.Children.Add(n);
        line.Children.Add(name);
        var header = new Border
        {
            Child = line, Background = HeaderBack, BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(6, 5, 8, 5), Margin = new Thickness(0, 10, 0, 0), Cursor = Cursors.Hand,
            ToolTip = "Click to fold or unfold",
        };
        // The tick marks its clicks handled (Tick), so a click here is a fold.
        header.MouseLeftButtonUp += (_, _) =>
        {
            var now = rows.Visibility == Visibility.Visible;
            Folded[key] = now;
            rows.Visibility = now ? Visibility.Collapsed : Visibility.Visible;
            arrow.Text = now ? "▸" : "▾";
        };
        _lists.Children.Add(header);
        _lists.Children.Add(rows);
        return rows;
    }

    private static void GroupRow(StackPanel rows, EventGroup g, string name, string detail, EventSession s)
    {
        // The group's tick shows and hides all its units.
        var all = g.Units.All(u => u.Visible);
        var tick = Tick(all ? true : g.Visible ? null : false, s.Editable, v =>
        {
            foreach (var u in g.Units) u.Visible = v;
        });
        var row = Row(tick, name, detail, g.Package > 0 ? PackageColors.Brush(g.Package) : null, g.Units.Any(s.SelectedUnits.Contains));
        if (g.IsFlight) ((DockPanel)row.Child).Children.Insert(0, PackagePicker(g, s));
        // A click on the row selects the group (Ctrl: adds or removes it), as on the map.
        if (s.Editable)
            row.MouseLeftButtonUp += (_, _) =>
            {
                var units = g.Units.Where(u => u.Visible).ToList();
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) s.Toggle(units, null);
                else s.Select(units, [], add: false);
            };
        rows.Children.Add(row);
    }

    /// <summary>A flight's package: none or P1–P6 (the controller's packages, in their colours).
    /// Several flights selected with this one: all of them go.</summary>
    private static ComboBox PackagePicker(EventGroup g, EventSession s)
    {
        var pick = new ComboBox { Width = 92, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 11,
            ToolTip = s.Editable ? "Package (saved in the event file)" : "Put this flight into one of your packages (kept for this event file)" };
        pick.Items.Add(new ComboBoxItem { Content = "No package", Tag = 0 });
        foreach (var p in AppState.Packages.All)
            pick.Items.Add(new ComboBoxItem { Content = $"{p.Tag} {p.Name}", Tag = p.Number, Foreground = PackageColors.Brush(p.Number), FontWeight = FontWeights.SemiBold });
        pick.SelectedIndex = Math.Clamp(g.Package, 0, Core.PackageBook.Count);
        pick.SelectionChanged += (_, _) =>
        {
            if (pick.SelectedItem is not ComboBoxItem { Tag: int n } || n == g.Package) return;
            var selected = s.SelectedFlights;
            s.AssignPackage(selected.Contains(g) ? selected : [g], n);
        };
        pick.MouseLeftButtonUp += (_, e) => e.Handled = true;  // not a row click
        DockPanel.SetDock(pick, Dock.Right);
        return pick;
    }

    private static CheckBox Tick(bool? on, bool editable, Action<bool> set)
    {
        var box = new CheckBox { IsChecked = on, IsEnabled = editable, IsThreeState = false, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 8, 0),
            ToolTip = editable ? "Keep in the event (unticked: not on the map, left out of the event file)" : null };
        box.Click += (_, _) => EventSession.Instance.Edit(() => set(box.IsChecked == true));
        // Its row or header under it neither selects nor folds.
        box.MouseLeftButtonUp += (_, e) => e.Handled = true;
        return box;
    }

    private static Border Row(CheckBox tick, string name, string detail, Brush? tag, bool picked)
    {
        var row = new DockPanel();
        DockPanel.SetDock(tick, Dock.Left);
        row.Children.Add(tick);
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, Foreground = tag ?? Text, TextTrimming = TextTrimming.CharacterEllipsis });
        text.Children.Add(new TextBlock { Text = detail, FontSize = 10.5, Foreground = Dim, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0) });
        row.Children.Add(text);
        return new Border
        {
            Child = row, Padding = new Thickness(4, 4, 4, 4), Margin = new Thickness(0, 1, 0, 1), CornerRadius = new CornerRadius(2),
            Background = picked ? Picked : Brushes.Transparent, Cursor = Cursors.Hand,
        };
    }
}
