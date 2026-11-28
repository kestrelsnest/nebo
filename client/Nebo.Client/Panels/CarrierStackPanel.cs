using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Nebo.Client.Core;
using Nebo.Client.Map;
using Nebo.Client.Map.Airfields;

namespace Nebo.Client.Panels;

/// <summary>Beside the Carrier view: the marshal stack by group (a package is one entry, other
/// aircraft go by DCS group) with each group's slot, and the comms checklist for it: the calls
/// of the recovery case from the controller's template file, filled in, one tick each, and
/// Complete (ticks itself when every call is ticked; a completed group folds to one line).</summary>
public sealed class CarrierStackPanel : UserControl
{
    private static Brush Back => Themes.ThemeBrush.Get("Nebo.Panel");
    private static Brush Card => Themes.ThemeBrush.Get("Nebo.PanelAlt");
    private static Brush Text => Themes.ThemeBrush.Get("Nebo.Text");
    private static Brush Dim => Themes.ThemeBrush.Get("Nebo.TextDim");
    private static readonly Brush Done = Frozen(Color.FromRgb(0x4C, 0xB8, 0x64));

    /// <summary>Ticks per group and case ("carrier|group|case"): the calls said, and Complete.</summary>
    private static readonly Dictionary<string, HashSet<int>> Said = [];
    private static readonly HashSet<string> Completed = [];

    private static string TemplatePath => Path.Combine(AppPaths.Settings, "carrier-calls.txt");
    private static IReadOnlyDictionary<int, IReadOnlyList<CommsCall>>? _calls;
    private static DateTime _callsStamp;

    private readonly StackPanel _stack = new() { Margin = new Thickness(6) };
    private readonly TextBlock _title = new() { FontWeight = FontWeights.Bold, FontSize = 12.5 };
    private readonly TextBlock _hint = new() { FontSize = 10.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 4) };
    private readonly StackPanel _groups = new();
    private string _shape = "";
    private readonly List<(TextBlock Slot, TextBlock Members, List<TextBlock> Words)> _cards = [];

    private long? _carrier;

    public CarrierStackPanel()
    {
        Background = Back;
        var head = new DockPanel();
        var edit = new Button { Content = "Edit calls…", Padding = new Thickness(6, 0, 6, 0), ToolTip = $"Open the call templates ({TemplatePath}); NEBO reads them again when saved" };
        edit.Click += (_, _) => EditTemplates();
        DockPanel.SetDock(edit, Dock.Right);
        head.Children.Add(edit);
        head.Children.Add(_title);
        _stack.Children.Add(head);
        _stack.Children.Add(_hint);
        _stack.Children.Add(_groups);
        Content = new ScrollViewer { Content = _stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Loaded += (_, _) =>
        {
            AppState.Store.Changed += Refresh;
            AppState.Queues.Changed += Refresh;
            AppState.Packages.Changed += Refresh;
            Themes.ThemeManager.Changed += Rebuild;
            Refresh();
        };
        Unloaded += (_, _) =>
        {
            AppState.Store.Changed -= Refresh;
            AppState.Queues.Changed -= Refresh;
            AppState.Packages.Changed -= Refresh;
            Themes.ThemeManager.Changed -= Rebuild;
        };
    }

    public void Show(long carrierId)
    {
        _carrier = carrierId;
        Rebuild();
    }

    private void Rebuild()
    {
        _shape = "";
        Background = Back;
        Refresh();
    }

    /// <summary>The templates, read again when the file changed; written with the defaults when
    /// there is none.</summary>
    private static IReadOnlyDictionary<int, IReadOnlyList<CommsCall>> Calls()
    {
        try
        {
            if (!File.Exists(TemplatePath))
            {
                Directory.CreateDirectory(AppPaths.Settings);
                File.WriteAllText(TemplatePath, CarrierComms.Default.Replace("\n", "\r\n"));
            }
            var stamp = File.GetLastWriteTimeUtc(TemplatePath);
            if (_calls is null || stamp != _callsStamp)
            {
                _calls = CarrierComms.Parse(File.ReadAllText(TemplatePath));
                _callsStamp = stamp;
            }
        }
        catch (IOException) { _calls ??= CarrierComms.Parse(CarrierComms.Default); }
        catch (UnauthorizedAccessException) { _calls ??= CarrierComms.Parse(CarrierComms.Default); }
        return _calls;
    }

    private static void EditTemplates()
    {
        Calls();  // makes sure the file exists
        try { Process.Start(new ProcessStartInfo(TemplatePath) { UseShellExecute = true }); }
        catch (Exception) { Process.Start(new ProcessStartInfo("notepad.exe", $"\"{TemplatePath}\"") { UseShellExecute = true }); }
    }

    private void Refresh()
    {
        using var perf = RenderStats.Measure("panel: carrier stack");
        if (_carrier is not { } id || CarrierStack.For(id) is not { } pic)
        {
            _title.Text = "MARSHAL";
            _title.Foreground = Text;
            _hint.Text = "Select a carrier.";
            _hint.Foreground = Dim;
            _groups.Children.Clear();
            _cards.Clear();
            _shape = "";
            return;
        }
        var calls = Calls().TryGetValue(pic.Case, out var c) ? c : [];
        var roman = pic.Case switch { 1 => "I", 2 => "II", _ => "III" };
        _title.Text = $"MARSHAL — CASE {roman}";
        _title.Foreground = Text;
        _hint.Foreground = Dim;
        _hint.Text = pic.Case == 1 ? "Overhead, left-hand 5 NM circle, angels by group"
            : $"Radial {CarrierStack.Values(pic, pic.Groups.FirstOrDefault() ?? Dummy).GetValueOrDefault("radial")} · angels 6+ · DME angels+15 · push 1 min apart";

        // Rebuilt when the groups, their members, the case, the calls or the ticks change; else
        // only the moving numbers are written in.
        var shape = $"{id}|{pic.Case}|{_callsStamp.Ticks}|" + string.Join(";", pic.Groups.Select(g =>
            $"{g.Key}:{string.Join(",", g.Members.Select(m => m.Unit.Id))}:{Key(id, g, pic.Case) is var k && Completed.Contains(k)}:{string.Join(",", Said.GetValueOrDefault(k) ?? [])}"));
        if (shape != _shape)
        {
            _shape = shape;
            Build(id, pic, calls);
        }
        for (var i = 0; i < pic.Groups.Count && i < _cards.Count; i++)
        {
            var (slotText, members, words) = _cards[i];
            var g = pic.Groups[i];
            var values = CarrierStack.Values(pic, g);
            slotText.Text = SlotLine(g, values);
            members.Text = MembersLine(g);
            for (var w = 0; w < words.Count && w < calls.Count; w++) words[w].Text = CarrierComms.Fill(calls[w].Text, values);
        }
    }

    private static readonly Marshal.GroupSlot Dummy = new(0, "", "", null, [], 0, null, null);

    private static string Key(long carrier, Marshal.GroupSlot g, int rcase) => $"{carrier}|{g.Key}|{rcase}";

    private static string SlotLine(Marshal.GroupSlot g, Dictionary<string, string?> v) =>
        $"angels {g.Angels}{(g.Dme is { } d ? $" · {d} DME" : "")}{(v["push"] is { } push ? $" · push {push}" : "")} · now {g.RangeNm:0} NM";

    private static string MembersLine(Marshal.GroupSlot g) =>
        string.Join("  ", g.Members.Select(m => $"{Symbology.NameOf(m.Unit) ?? "?"} {(m.Unit.AltFt ?? 0) / 100:000}"));

    private void Build(long carrier, CarrierStack.Picture pic, IReadOnlyList<CommsCall> calls)
    {
        _groups.Children.Clear();
        _cards.Clear();
        if (pic.Groups.Count == 0)
        {
            _groups.Children.Add(new TextBlock
            {
                Text = "No inbound aircraft. Send a package with its card's Inbound button (Packages), or add aircraft from the runway queue or a map's menu. Only inbound aircraft are drawn on the carrier view.",
                Foreground = Dim, FontSize = 10.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0),
            });
            return;
        }
        foreach (var g in pic.Groups)
        {
            var key = Key(carrier, g, pic.Case);
            var said = Said.TryGetValue(key, out var s) ? s : Said[key] = [];
            var complete = Completed.Contains(key);
            var colour = g.Package is { } pk ? PackageColors.Brush(pk) : Themes.ThemeBrush.Get("Nebo.Friendly");
            var card = new Border { Background = Card, BorderBrush = colour, BorderThickness = new Thickness(4, 1, 1, 1), CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 3, 0, 3), Padding = new Thickness(6, 3, 6, 4) };
            var body = new StackPanel();
            card.Child = body;

            var head = new DockPanel();
            var remove = new Button { Content = "✕", Width = 18, Height = 18, Padding = new Thickness(0), FontSize = 10, ToolTip = "Out of the stack (off the runway queue)", VerticalAlignment = VerticalAlignment.Top };
            remove.Click += (_, _) =>
            {
                foreach (var m in g.Members) AppState.Queues.Remove(RunwayQueues.CarrierKey(carrier), m.Unit.Id);
            };
            DockPanel.SetDock(remove, Dock.Right);
            head.Children.Add(remove);
            var done = new CheckBox { Content = "Complete", IsChecked = complete, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = complete ? Done : Text, FontWeight = FontWeights.SemiBold };
            done.Click += (_, _) =>
            {
                if (done.IsChecked == true) Completed.Add(key); else Completed.Remove(key);
                Refresh();
            };
            DockPanel.SetDock(done, Dock.Right);
            head.Children.Add(done);
            var types = g.Members.Select(m => m.Unit.Type).Where(t => t is not null).Distinct().Select(t => Symbology.ShortType(t!));
            var tag = g.Package is { } p ? $"P{p} " : "";
            head.Children.Add(new TextBlock
            {
                Text = $"{g.Number}. {tag}{g.Name} · {g.Members.Count}× {string.Join("/", types)}",
                FontWeight = FontWeights.Bold, Foreground = complete ? Done : Text, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
            });
            body.Children.Add(head);

            var slot = new TextBlock { Foreground = Text, FontSize = 11 };
            var members = new TextBlock { Foreground = Dim, FontSize = 10, TextWrapping = TextWrapping.Wrap };
            var words = new List<TextBlock>();
            if (!complete)
            {
                body.Children.Add(slot);
                body.Children.Add(members);
                for (var i = 0; i < calls.Count; i++)
                {
                    var index = i;
                    var line = new DockPanel { Margin = new Thickness(0, 3, 0, 0) };
                    var tick = new CheckBox { IsChecked = said.Contains(i), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 5, 0), ToolTip = "Said" };
                    tick.Click += (_, _) =>
                    {
                        if (tick.IsChecked == true) said.Add(index); else said.Remove(index);
                        // Every call said: the group is complete.
                        if (calls.Count > 0 && said.Count >= calls.Count) Completed.Add(key);
                        Refresh();
                    };
                    DockPanel.SetDock(tick, Dock.Left);
                    line.Children.Add(tick);
                    var text = new StackPanel();
                    var isSaid = said.Contains(i);
                    if (calls[i].Title.Length > 0)
                        text.Children.Add(new TextBlock { Text = calls[i].Title, FontWeight = FontWeights.SemiBold, FontSize = 10.5, Foreground = isSaid ? Dim : Text });
                    var w = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11, Foreground = isSaid ? Dim : Text };
                    if (isSaid) w.TextDecorations = TextDecorations.Strikethrough;
                    text.Children.Add(w);
                    words.Add(w);
                    line.Children.Add(text);
                    body.Children.Add(line);
                }
                if (calls.Count == 0)
                    body.Children.Add(new TextBlock { Text = $"No calls for Case {pic.Case} in the templates (Edit calls…).", Foreground = Dim, FontSize = 10.5 });
            }
            _groups.Children.Add(card);
            _cards.Add((slot, members, words));
        }
    }

    private static Brush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
