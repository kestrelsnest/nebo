using Nebo.Client.Core;
using Nebo.Client.Core.Event;

namespace Nebo.Client.Event;

/// <summary>The event open in the Event tab, shared by its panel and the maps: the plan, whether
/// it came from a .miz (the mission maker may edit it) or from an event file (read-only), and
/// the theatre to draw it on. A static plan: nothing in it follows the live mission. UI thread.</summary>
public sealed class EventSession
{
    public static EventSession Instance { get; } = new();

    public EventPlan? Plan { get; private set; }

    /// <summary>Opened from a .miz: the mission maker's copy, editable.</summary>
    public bool Editable => Plan?.MissionPath is not null;

    public event Action? Changed;

    /// <summary>A plan was opened: the Event map fits it.</summary>
    public event Action? FitRequested;

    private bool _fitPending;

    private EventSession() => AppState.Store.TheatreChanged += () =>
    {
        Changed?.Invoke();
        // Opened before its theatre came (connecting, or none kept): fit once it is here.
        if (_fitPending && Theatre is not null)
        {
            _fitPending = false;
            FitRequested?.Invoke();
        }
    };

    /// <summary>Reads a .miz; throws with a message to show when it is no mission.</summary>
    public void OpenMission(string path) => Open(EventPlan.FromMission(MissionFile.Load(path)));

    /// <summary>Opens an event file read-only (the event's controllers); throws with a message
    /// to show when it is none. The packages this controller put its flights in come back.</summary>
    public void OpenEvent(string path)
    {
        var plan = EventFile.Load(path);
        if (AppState.Settings.EventPackages.TryGetValue(FileKey(path), out var mine))
            foreach (var g in plan.Groups.Where(g => g.IsFlight))
                if (mine.TryGetValue(g.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), out var n))
                    g.Package = Math.Clamp(n, 0, PackageBook.Count);
        Open(plan);
    }

    private static string FileKey(string path) => System.IO.Path.GetFullPath(path).ToLowerInvariant();

    /// <summary>The event file the plan was last saved to (Save writes there again), else null.</summary>
    public string? SavedPath { get; private set; }

    /// <summary>The mission maker changed something since the plan was opened or saved.</summary>
    public bool Dirty { get; private set; }

    /// <summary>The page bytes of a kneeboard entry of the plan (its .miz or event file), or null.</summary>
    public byte[]? KneeboardPage(string page)
    {
        if (Plan is not { } p) return null;
        try { return p.MissionPath is { } miz ? MissionFile.ReadEntry(miz, page) : p.EventPath is { } ev ? EventFile.ReadPage(ev, page) : null; }
        catch (Exception ex) when (ex is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Saves what the mission maker kept as an event file, kneeboards from the .miz,
    /// signed with the controller's callsign when there is one.</summary>
    public void SaveEvent(string path)
    {
        if (Plan is not { } p) return;
        var author = AppState.Connection.Callsign is { Length: > 0 } now ? now
            : AppState.Settings.Servers.FirstOrDefault(s => s.Name == AppState.Settings.LastServer)?.Callsign;
        EventFile.Save(p, path, KneeboardPage, author);
        SavedPath = path;
        Dirty = false;
        Changed?.Invoke();
    }

    /// <summary>Puts flights into package 1–6 (0: none). The mission maker's copy: an undoable
    /// edit saved in the event file. An event file (read-only): the controller's own pick, kept
    /// in NEBO's settings for that file; the file is not changed.</summary>
    public void AssignPackage(IEnumerable<EventGroup> flights, int package)
    {
        if (Plan is not { } plan) return;
        package = Math.Clamp(package, 0, PackageBook.Count);
        var list = flights.Where(g => g.IsFlight && g.Package != package).ToList();
        if (list.Count == 0) return;
        if (Editable)
        {
            SetPackage(list, package);
            return;
        }
        foreach (var g in list) g.Package = package;
        if (plan.EventPath is { } path)
        {
            var key = FileKey(path);
            if (!AppState.Settings.EventPackages.TryGetValue(key, out var mine)) AppState.Settings.EventPackages[key] = mine = [];
            foreach (var g in list) mine[g.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)] = package;
        }
        Changed?.Invoke();
    }

    private void Open(EventPlan plan)
    {
        Plan = plan;
        SavedPath = null;
        Dirty = false;
        SelectedUnits.Clear();
        SelectedZones.Clear();
        _undo.Clear();
        Tool = ZoneTool.None;
        Draft.Clear();
        EnsureTheatre();
        _fitPending = Theatre is null;
        Changed?.Invoke();
        FitRequested?.Invoke();
    }

    public void Close()
    {
        Plan = null;
        SavedPath = null;
        Dirty = false;
        SelectedUnits.Clear();
        SelectedZones.Clear();
        _undo.Clear();
        Tool = ZoneTool.None;
        Draft.Clear();
        Changed?.Invoke();
    }

    // ---- Selection (mission maker): click, Ctrl+click, Ctrl+drag box ---------------------

    public HashSet<EventUnit> SelectedUnits { get; } = [];
    public HashSet<EventZone> SelectedZones { get; } = [];
    public bool HasSelection => SelectedUnits.Count > 0 || SelectedZones.Count > 0;

    /// <summary>Selects these (alone, or added to the selection).</summary>
    public void Select(IEnumerable<EventUnit> units, IEnumerable<EventZone> zones, bool add)
    {
        if (!add)
        {
            SelectedUnits.Clear();
            SelectedZones.Clear();
        }
        SelectedUnits.UnionWith(units);
        SelectedZones.UnionWith(zones);
        Changed?.Invoke();
    }

    /// <summary>Ctrl+click: these leave the selection when all of them are in it, else join it.</summary>
    public void Toggle(IReadOnlyCollection<EventUnit> units, EventZone? zone)
    {
        if (zone is not null && !SelectedZones.Remove(zone)) SelectedZones.Add(zone);
        if (units.Count > 0)
        {
            if (units.All(SelectedUnits.Contains)) SelectedUnits.ExceptWith(units);
            else SelectedUnits.UnionWith(units);
        }
        Changed?.Invoke();
    }

    public void ClearSelection()
    {
        if (!HasSelection) return;
        SelectedUnits.Clear();
        SelectedZones.Clear();
        Changed?.Invoke();
    }

    /// <summary>The selection is left out of the event (hidden on the map, unticked in the list);
    /// zones the mission maker drew are deleted (the mission's own are only hidden).</summary>
    public void HideSelected()
    {
        if (!Editable || !HasSelection || Plan is not { } plan) return;
        Snapshot();
        foreach (var u in SelectedUnits) u.Visible = false;
        foreach (var z in SelectedZones)
            if (z.FromMission) z.Visible = false;
            else plan.Zones.Remove(z);
        SelectedUnits.Clear();
        SelectedZones.Clear();
        Changed?.Invoke();
    }

    /// <summary>Something in the plan was edited: the panel and maps redraw.</summary>
    public void Edited() => Changed?.Invoke();

    /// <summary>An edit the mission maker can undo: the plan is kept as it was, then changed.</summary>
    public void Edit(Action change)
    {
        if (!Editable) return;
        Snapshot();
        change();
        Changed?.Invoke();
    }

    // ---- Undo (mission maker): the last edits, back one at a time -----------------------------

    private const int UndoDepth = 50;
    private readonly List<EventSnapshot> _undo = [];

    public bool CanUndo => Editable && _undo.Count > 0;

    /// <summary>Keeps the plan as it is now, to come back to (before an edit, or a drag's start).</summary>
    public void Snapshot()
    {
        if (!Editable || Plan is not { } plan) return;
        _undo.Add(new EventSnapshot(plan));
        if (_undo.Count > UndoDepth) _undo.RemoveAt(0);
        Dirty = true;  // every edit keeps the plan for undo first
    }

    public void Undo()
    {
        if (!CanUndo || Plan is not { } plan) return;
        _undo[^1].Restore(plan);
        _undo.RemoveAt(_undo.Count - 1);
        Dirty = true;
        // What is selected stays selected, unless it is gone or hidden now.
        SelectedUnits.RemoveWhere(u => !u.Visible);
        SelectedZones.RemoveWhere(z => !z.Visible || !plan.Zones.Contains(z));
        Changed?.Invoke();
    }

    // ---- Packages 1–4 for flights ------------------------------------------------------------

    /// <summary>The flights with a selected unit.</summary>
    public List<EventGroup> SelectedFlights =>
        Plan?.Groups.Where(g => g.IsFlight && g.Units.Any(SelectedUnits.Contains)).ToList() ?? [];

    /// <summary>Puts these flights in package 1–6, or none (0).</summary>
    public void SetPackage(IEnumerable<EventGroup> flights, int package)
    {
        var list = flights.Where(g => g.IsFlight).ToList();
        if (list.Count == 0 || list.All(g => g.Package == package)) return;
        Edit(() => { foreach (var g in list) g.Package = Math.Clamp(package, 0, PackageBook.Count); });
    }

    // ---- Zones (mission maker): draw, name, colour; moved and reshaped on the map ------------

    public enum ZoneTool { None, Circle, Polygon }

    /// <summary>The zone being drawn on the Event map, if any.</summary>
    public ZoneTool Tool { get; private set; }

    /// <summary>The drawn zone's points so far (circle: its centre), DCS metres.</summary>
    public List<(double X, double Z)> Draft { get; } = [];

    /// <summary>Where the pointer is while drawing (the circle's edge, the polygon's next corner).</summary>
    public (double X, double Z)? DraftPointer { get; set; }

    /// <summary>The zone just drawn: the panel puts the cursor in its name box once.</summary>
    public EventZone? NewZone { get; set; }

    public void StartZone(ZoneTool tool)
    {
        if (!Editable || Theatre is null) return;
        Tool = tool;
        Draft.Clear();
        DraftPointer = null;
        Changed?.Invoke();
    }

    public void CancelZone()
    {
        if (Tool == ZoneTool.None) return;
        Tool = ZoneTool.None;
        Draft.Clear();
        DraftPointer = null;
        Changed?.Invoke();
    }

    /// <summary>The drawn zone joins the plan, selected alone, with a name to change.</summary>
    public void AddZone(EventZone zone)
    {
        if (!Editable || Plan is not { } plan) return;
        Snapshot();
        Tool = ZoneTool.None;
        Draft.Clear();
        DraftPointer = null;
        var n = 1;
        while (plan.Zones.Any(z => z.Name == $"Zone {n}")) n++;
        if (zone.Name.Length == 0) zone.Name = $"Zone {n}";
        plan.Zones.Add(zone);
        SelectedUnits.Clear();
        SelectedZones.Clear();
        SelectedZones.Add(zone);
        NewZone = zone;
        Changed?.Invoke();
    }

    /// <summary>The one zone selected (nothing else), the one the panel's name and colour edit.</summary>
    public EventZone? SingleZone => SelectedUnits.Count == 0 && SelectedZones.Count == 1 ? SelectedZones.First() : null;

    /// <summary>Lat/lon box around the plan's flights (routes and units), else everything; null
    /// without a theatre to draw on.</summary>
    public (double Lat1, double Lon1, double Lat2, double Lon2)? Bounds()
    {
        if (Plan is not { } p || Theatre is not { } t) return null;
        var flights = p.Groups.Where(g => g.IsFlight && g.Visible).ToList();
        var groups = flights.Count > 0 ? flights : p.Groups.Where(g => g.Visible).ToList();
        var pts = groups.SelectMany(g => g.Route.Select(r => (r.X, r.Z)).Concat(g.Units.Select(u => (u.X, u.Z)))).ToList();
        if (pts.Count == 0) return null;
        var (lat1, lon1) = t.ToLatLon(pts.Min(q => q.X), pts.Min(q => q.Z));
        var (lat2, lon2) = t.ToLatLon(pts.Max(q => q.X), pts.Max(q => q.Z));
        return (Math.Min(lat1, lat2), Math.Min(lon1, lon2), Math.Max(lat1, lat2), Math.Max(lon1, lon2));
    }

    // ---- The ground the plan is drawn on --------------------------------------------------

    private Theatre? _keptTheatre;
    private TerrainGrid? _keptTerrain;

    private static bool Same(string? a, string? b) => a is not null && b is not null && a.Equals(b, StringComparison.OrdinalIgnoreCase);

    /// <summary>The theatre the plan is drawn on: the server's when it runs the mission's
    /// theatre, else the one kept from an earlier connection (whatever the server runs now).</summary>
    public Theatre? Theatre => Plan is not { } p ? null
        : Same(AppState.Store.Theatre?.Id, p.Theatre) ? AppState.Store.Theatre
        : Same(_keptTheatre?.Id, p.Theatre) ? _keptTheatre : null;

    /// <summary>Its terrain grid (heights, water: the base map), the same way.</summary>
    public TerrainGrid? Terrain => Plan is not { } p ? null
        : Same(AppState.Store.Terrain?.Id, p.Theatre) ? AppState.Store.Terrain
        : Same(_keptTerrain?.Id, p.Theatre) ? _keptTerrain : null;

    /// <summary>What the Event map's base layers draw on: the plan's theatre, else (no plan) the server's.</summary>
    public (Theatre? Theatre, TerrainGrid? Terrain) Ground =>
        Plan is null ? (AppState.Store.Theatre, AppState.Store.Terrain) : (Theatre, Terrain);

    /// <summary>Why the plan is not drawn, or null when it is.</summary>
    public string? TheatreProblem => Plan is not { } p || Theatre is not null ? null
        : $"No map of {p.Theatre} kept yet: connect once to any server running {p.Theatre}; NEBO keeps its map for the Event tab from then on.";

    /// <summary>The plan's theatre and terrain kept on disk, when the server does not run it
    /// (or there is no server): the theatre at once, the terrain decoded off the UI thread.</summary>
    private void EnsureTheatre()
    {
        if (Plan is not { } p) return;
        if (!Same(AppState.Store.Theatre?.Id, p.Theatre) && !Same(_keptTheatre?.Id, p.Theatre))
            _keptTheatre = TheatreCache.Load(p.Theatre);
        if (Same(AppState.Store.Terrain?.Id, p.Theatre) || Same(_keptTerrain?.Id, p.Theatre)) return;
        var theatre = p.Theatre;
        var dispatcher = System.Windows.Application.Current.Dispatcher;
        _ = Task.Run(() =>
        {
            var cache = new TerrainCache(System.IO.Path.Combine(AppPaths.Cache, "terrain"));
            TerrainGrid? grid = null;
            try { grid = cache.LatestFor(theatre) is { } hash ? cache.Load(hash)?.Decode() : null; }
            catch (System.IO.InvalidDataException ex) { AppLog.Write($"event terrain {theatre}: {ex.Message}"); }
            if (grid is null) return;
            dispatcher.BeginInvoke(() =>
            {
                _keptTerrain = grid;
                AppLog.Write($"event: {theatre} terrain from the cache");
                Changed?.Invoke();
            });
        });
    }
}
