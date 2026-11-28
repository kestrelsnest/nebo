using Nebo.Client.Core;
using Nebo.Client.Core.Event;
using Nebo.Client.Event;
using SkiaSharp;

namespace Nebo.Client.Map.Gpu;

/// <summary>The event plan on a map: zones (outline, light fill, name), each flight's route with
/// its points and a label at the start (callsign, types; a package's in its colour), and the
/// ground units, ships and statics as small marks by coalition with the group's name when zoomed
/// in. Hidden units and zones are not drawn at all (the list shows them again). In the Event tab
/// the mission maker's selection is ringed and a Ctrl+drag box drawn. On live maps (Event filter)
/// only on the server's theatre, and a flight only when its package's Route switch is on.</summary>
public sealed class EventSk : MapLayer
{
    private static readonly SKColor Blue = new(0x4D, 0xA3, 0xFF), Red = new(0xFF, 0x5A, 0x4F), Neutral = new(0xB0, 0xB8, 0xC0);
    private static readonly SKColor Halo = new(0, 0, 0, 200), Pick = new(0xFF, 0xFF, 0xFF);
    private static readonly SKPaint BoxLine = new()
    {
        Color = Pick, Style = SKPaintStyle.Stroke, StrokeWidth = 1.2f, IsAntialias = true, PathEffect = SKPathEffect.CreateDash([5, 4], 0),
    };

    /// <summary>Drawn in the Event tab (with the selection) rather than on a live map.</summary>
    public bool InEventTab { get; set; }

    /// <summary>The Ctrl+drag selection box being drawn, screen DIPs.</summary>
    public SKRect? Box { get; set; }

    public override void Draw(SKCanvas canvas, in MapFrame frame)
    {
        var s = EventSession.Instance;
        if (s.Plan is not { } plan || s.Theatre is not { } theatre) return;
        // A live map is on the server's theatre: an event on another one is not drawn there.
        if (!InEventTab && !ReferenceEquals(theatre, AppState.Store.Theatre)) return;
        var view = frame.View;
        var close = view.UnitsPerDip < 60;  // zoomed in enough for group names of objects
        var picked = InEventTab ? s : null;

        foreach (var z in plan.Zones.Where(z => z.Visible))
            DrawZone(canvas, view, theatre, z, picked?.SelectedZones.Contains(z) == true);
        // SAM sites' threat rings under every mark.
        foreach (var g in plan.Groups.Where(g => g.IsAirDefence && g.Visible))
            DrawRings(canvas, view, theatre, g);
        foreach (var g in plan.Groups.Where(g => !g.IsFlight && g.Visible))
            DrawObjects(canvas, view, theatre, g, close, picked);
        // Live maps: zones, SAM rings and objects always; a flight's route only when it is in one of
        // the controller's packages with its Route switch on (Packages panel).
        foreach (var g in plan.Groups.Where(g => g.IsFlight && g.Visible && (InEventTab || g.Package > 0 && AppState.Packages[g.Package].ShowRoute)))
            DrawFlight(canvas, view, theatre, g, picked is not null && g.Units.Any(picked.SelectedUnits.Contains));
        if (InEventTab && s.SingleZone is { } one && s.Editable)
            foreach (var h in Handles(view, theatre, one))
            {
                canvas.DrawRect(h.X - 4, h.Y - 4, 8, 8, Ink.Fill(Halo));
                canvas.DrawRect(h.X - 3, h.Y - 3, 6, 6, Ink.Fill(Pick));
            }
        if (InEventTab && s.Tool != EventSession.ZoneTool.None) DrawDraft(canvas, view, theatre, s);
        if (InEventTab && Box is { } box)
        {
            canvas.DrawRect(box, Ink.Fill(Pick.WithAlpha(24)));
            canvas.DrawRect(box, BoxLine);
        }
    }

    public static SKColor ZoneInk(EventZone z)
    {
        var (r, g, b) = ZoneColors.Rgb(z.Color);
        return new SKColor(r, g, b);
    }

    /// <summary>The zone being drawn: a circle from its centre to the pointer, or a polygon's
    /// corners with a line on to the pointer and back to the first.</summary>
    private static void DrawDraft(SKCanvas canvas, MapView view, Theatre theatre, EventSession s)
    {
        var ink = new SKColor(ZoneColors.All[0].R, ZoneColors.All[0].G, ZoneColors.All[0].B);
        var pts = s.Draft.Select(p => SkDraw.Screen(view, theatre, p.X, p.Z)).ToList();
        SKPoint? at = s.DraftPointer is { } dp ? SkDraw.Screen(view, theatre, dp.X, dp.Z) : null;
        if (s.Tool == EventSession.ZoneTool.Circle)
        {
            if (pts.Count == 0 || at is not { } edge) return;
            var r = (edge - pts[0]).Length;
            canvas.DrawCircle(pts[0], r, Ink.Fill(ink.WithAlpha(28)));
            canvas.DrawCircle(pts[0], r, BoxLine);
            var nm = Math.Sqrt(Math.Pow(s.DraftPointer!.Value.X - s.Draft[0].X, 2) + Math.Pow(s.DraftPointer.Value.Z - s.Draft[0].Z, 2)) / 1852;
            Text.DrawCentered(canvas, $"{nm:0.0} NM", pts[0].X, pts[0].Y - r - 8, Pick, Halo, Text.Face.Bold, 11);
            return;
        }
        if (pts.Count == 0) return;
        using var path = new SKPath();
        path.MoveTo(pts[0]);
        foreach (var p in pts.Skip(1)) path.LineTo(p);
        if (at is { } next) path.LineTo(next);
        if (pts.Count >= 2) path.LineTo(pts[0]);
        canvas.DrawPath(path, Ink.Fill(ink.WithAlpha(28)));
        canvas.DrawPath(path, BoxLine);
        foreach (var p in pts) canvas.DrawCircle(p, 3.5f, Ink.Fill(Pick));
        if (pts.Count >= 3) canvas.DrawCircle(pts[0], 8f, Ink.Stroke(Pick, 1.5f));  // click here to close
    }

    /// <summary>Where a zone's handles are on screen: a circle's edge (north), a polygon's corners.</summary>
    private static List<SKPoint> Handles(MapView view, Theatre theatre, EventZone z) =>
        z.IsPolygon ? z.Verts!.Select(v => SkDraw.Screen(view, theatre, v.X, v.Z)).ToList()
            : [SkDraw.Screen(view, theatre, z.X + z.Radius, z.Z)];

    /// <summary>Which handle of the selected zone is under a screen point: the circle's edge (0)
    /// or a polygon corner (its index), else -1.</summary>
    public static int HitHandle(MapView view, EventZone z, double x, double y)
    {
        if (EventSession.Instance.Theatre is not { } theatre) return -1;
        var at = new SKPoint((float)x, (float)y);
        var hs = Handles(view, theatre, z);
        for (var i = 0; i < hs.Count; i++)
            if ((hs[i] - at).Length <= HitPx) return i;
        return -1;
    }

    // ---- Hit tests (screen DIPs): the mission maker's clicks and box ------------------------

    private const float HitPx = 8;

    /// <summary>What a click at a screen point picks: a group's visible units (an object group by
    /// any of its marks, a flight by its route or units), else a zone (its name or inside it).</summary>
    public static (IReadOnlyCollection<EventUnit> Units, EventZone? Zone)? HitTest(MapView view, double x, double y)
    {
        var s = EventSession.Instance;
        if (s.Plan is not { } plan || s.Theatre is not { } theatre) return null;
        var at = new SKPoint((float)x, (float)y);
        bool Near(double mx, double mz) => (SkDraw.Screen(view, theatre, mx, mz) - at).Length <= HitPx;
        // Objects before flights: a SAM site under a route is picked by its own mark.
        foreach (var g in plan.Groups.Where(g => g.Visible).OrderBy(g => g.IsFlight))
        {
            var units = g.Units.Where(u => u.Visible).ToList();
            if (units.Any(u => Near(u.X, u.Z)) || g.IsFlight && g.Route.Any(r => Near(r.X, r.Z))) return (units, null);
        }
        foreach (var z in plan.Zones.Where(z => z.Visible))
        {
            using var path = ZonePath(view, theatre, z, out var label);
            if ((label - at).Length <= HitPx * 2 || path.Contains(at.X, at.Y)) return ([], z);
        }
        return null;
    }

    /// <summary>Everything a Ctrl+drag box takes: visible units inside it (a flight whole when any
    /// of its points or units is), zones whose centre is.</summary>
    public static (List<EventUnit> Units, List<EventZone> Zones) InBox(MapView view, SKRect box)
    {
        var s = EventSession.Instance;
        var units = new List<EventUnit>();
        var zones = new List<EventZone>();
        if (s.Plan is not { } plan || s.Theatre is not { } theatre) return (units, zones);
        bool In(double mx, double mz) => box.Contains(SkDraw.Screen(view, theatre, mx, mz));
        foreach (var g in plan.Groups.Where(g => g.Visible))
        {
            var visible = g.Units.Where(u => u.Visible).ToList();
            if (!g.IsFlight) units.AddRange(visible.Where(u => In(u.X, u.Z)));
            else if (g.Route.Any(r => In(r.X, r.Z)) || visible.Any(u => In(u.X, u.Z))) units.AddRange(visible);
        }
        foreach (var z in plan.Zones.Where(z => z.Visible))
        {
            using var path = ZonePath(view, theatre, z, out var label);
            if (box.Contains(label)) zones.Add(z);
        }
        return (units, zones);
    }

    private static SKColor InkOf(EventGroup g) =>
        g.Package > 0 ? PackageColors.Sk(g.Package) : g.Coalition switch { "blue" => Blue, "red" => Red, _ => Neutral };

    /// <summary>A zone's outline on screen and where its name goes.</summary>
    private static SKPath ZonePath(MapView view, Theatre theatre, EventZone z, out SKPoint label)
    {
        var path = new SKPath();
        if (z.Verts is { Count: >= 3 } verts)
        {
            path.MoveTo(SkDraw.Screen(view, theatre, verts[0].X, verts[0].Z));
            foreach (var v in verts.Skip(1)) path.LineTo(SkDraw.Screen(view, theatre, v.X, v.Z));
            path.Close();
            label = SkDraw.Screen(view, theatre, z.Centre.X, z.Centre.Z);
        }
        else
        {
            var c = SkDraw.Screen(view, theatre, z.X, z.Z);
            var edge = SkDraw.Screen(view, theatre, z.X + z.Radius, z.Z);
            var r = Math.Max(3, (edge - c).Length);
            path.AddCircle(c.X, c.Y, r);
            label = c;
        }
        return path;
    }

    private static void DrawZone(SKCanvas canvas, MapView view, Theatre theatre, EventZone z, bool picked)
    {
        using var path = ZonePath(view, theatre, z, out var label);
        var ink = ZoneInk(z);
        canvas.DrawPath(path, Ink.Fill(ink.WithAlpha(28)));
        if (picked) canvas.DrawPath(path, Ink.Stroke(Pick, 3.5f));
        canvas.DrawPath(path, Ink.Stroke(ink, 1.6f));
        if (z.Name.Length > 0) Text.DrawCentered(canvas, z.Name, label.X, label.Y, picked ? Pick : ink, Halo, Text.Face.Bold, 11);
    }

    private static void DrawFlight(SKCanvas canvas, MapView view, Theatre theatre, EventGroup g, bool picked)
    {
        var ink = InkOf(g);
        var pts = g.Route.Select(p => SkDraw.Screen(view, theatre, p.X, p.Z)).ToList();
        if (pts.Count == 0 && g.Units.Count > 0) pts.Add(SkDraw.Screen(view, theatre, g.Units[0].X, g.Units[0].Z));
        for (var i = 1; i < pts.Count; i++)
        {
            if (picked) canvas.DrawLine(pts[i - 1], pts[i], Ink.Stroke(Pick, 5.5f, round: true));
            canvas.DrawLine(pts[i - 1], pts[i], Ink.Stroke(Halo.WithAlpha(180), 3.5f, round: true));
            canvas.DrawLine(pts[i - 1], pts[i], Ink.Stroke(ink, 1.6f, round: true));
        }
        for (var i = 0; i < pts.Count; i++)
        {
            canvas.DrawCircle(pts[i], 3.5f, Ink.Fill(ink));
            if (i == 0 || i >= g.Route.Count) continue;
            var name = g.Route[i].Name;
            Text.Draw(canvas, name.Length > 0 ? $"{i} {name}" : $"{i}", pts[i].X + 5, pts[i].Y - 4, ink, Halo, Text.Face.Regular, 10);
        }
        if (pts.Count == 0) return;
        if (picked) canvas.DrawCircle(pts[0], 8f, Ink.Stroke(Pick, 2f));
        var tag = g.Package > 0 ? $"P{g.Package} " : "";
        var players = g.HasPlayers ? " ●" : "";
        Text.Draw(canvas, $"{tag}{g.Callsign}{players}", pts[0].X + 6, pts[0].Y - 16, picked ? Pick : ink, Halo, Text.Face.Bold, 11);
        Text.Draw(canvas, g.Types + (g.FrequencyText.Length > 0 ? "  " + g.FrequencyText : ""), pts[0].X + 6, pts[0].Y - 3, ink, Halo, Text.Face.Regular, 9.5f);
    }

    /// <summary>A SAM group's threat ring(s), from the existing threat table: one per ring size,
    /// around the unit that has it (a site's launchers share one), name and range at the top.</summary>
    private static void DrawRings(SKCanvas canvas, MapView view, Theatre theatre, EventGroup g)
    {
        var ink = InkOf(g);
        var drawn = new List<(SKPoint At, float R)>();
        var rings = g.Units.Where(u => u.Visible).Select(u => (u, m: ThreatRanges.MetersFor(u.Type))).Where(t => t.m is not null)
            .OrderByDescending(t => t.m).ToList();
        var labelled = false;
        foreach (var (u, m) in rings)
        {
            var c = SkDraw.Screen(view, theatre, u.X, u.Z);
            var r = (SkDraw.Screen(view, theatre, u.X + m!.Value, u.Z) - c).Length;
            // Launchers of one site: one ring (same size, centres within a tenth of it).
            if (drawn.Any(d => Math.Abs(d.R - r) < 1 && (d.At - c).Length < Math.Max(4, r / 10))) continue;
            drawn.Add((c, r));
            canvas.DrawCircle(c, r, Ink.Fill(ink.WithAlpha(16)));
            canvas.DrawCircle(c, r, Ink.Stroke(ink.WithAlpha(190), 1.4f));
            if (labelled || r < 14) continue;
            labelled = true;
            Text.DrawCentered(canvas, $"{g.Name} · {m.Value / 1852:0} NM", c.X, c.Y - r - 7, ink, Halo, Text.Face.Regular, 9.5f);
        }
    }

    private static void DrawObjects(SKCanvas canvas, MapView view, Theatre theatre, EventGroup g, bool close, EventSession? picked)
    {
        var c = InkOf(g);
        SKPoint? first = null;
        foreach (var u in g.Units.Where(u => u.Visible))
        {
            var p = SkDraw.Screen(view, theatre, u.X, u.Z);
            first ??= p;
            if (picked?.SelectedUnits.Contains(u) == true) canvas.DrawCircle(p, 7f, Ink.Stroke(Pick, 1.8f));
            switch (ThreatRanges.IsAirDefence(u.Type) ? "sam" : g.Category)
            {
                case "sam":
                    using (var t = new SKPath())
                    {
                        // Air defence: a triangle (launchers, guns, radars).
                        t.MoveTo(p.X, p.Y - 5); t.LineTo(p.X + 4.5f, p.Y + 3.5f); t.LineTo(p.X - 4.5f, p.Y + 3.5f); t.Close();
                        canvas.DrawPath(t, Ink.Stroke(Halo, 2.5f));
                        canvas.DrawPath(t, Ink.Fill(c));
                    }
                    break;
                case "ship":
                    canvas.DrawCircle(p, 4.5f, Ink.Fill(Halo));
                    canvas.DrawCircle(p, 3.5f, Ink.Fill(c));
                    break;
                case "static":
                    using (var d = new SKPath())
                    {
                        d.MoveTo(p.X, p.Y - 4); d.LineTo(p.X + 4, p.Y); d.LineTo(p.X, p.Y + 4); d.LineTo(p.X - 4, p.Y); d.Close();
                        canvas.DrawPath(d, Ink.Fill(c));
                    }
                    break;
                default:
                    canvas.DrawRect(p.X - 3, p.Y - 3, 6, 6, Ink.Fill(Halo));
                    canvas.DrawRect(p.X - 2.2f, p.Y - 2.2f, 4.4f, 4.4f, Ink.Fill(c));
                    break;
            }
        }
        if (close && first is { } at)
            Text.Draw(canvas, g.Name, at.X + 6, at.Y + 3, c, Halo, Text.Face.Regular, 9.5f);
    }
}
