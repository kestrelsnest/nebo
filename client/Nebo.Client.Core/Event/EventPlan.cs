namespace Nebo.Client.Core.Event;

/// <summary>A unit of an event group: where the mission puts it (DCS metres, X north, Z east),
/// and whether the mission maker keeps it in the event.</summary>
public sealed class EventUnit
{
    public required int Id { get; init; }
    public required string Name { get; init; }
    public required string Type { get; init; }
    public required double X { get; init; }
    public required double Z { get; init; }
    public double Alt { get; init; }
    public double Heading { get; init; }
    public bool Player { get; init; }
    public bool Visible { get; set; } = true;
}

/// <summary>A route point of an event flight.</summary>
public sealed record EventPoint(string Name, double X, double Z, double Alt, double Speed, string Type);

/// <summary>A group of the event: a flight (plane / helicopter, with its route) or an object
/// group (vehicles, ships, statics). Static plan: never matched with the live mission.</summary>
public sealed class EventGroup
{
    public required int Id { get; init; }
    public required string Coalition { get; init; }
    public required string Category { get; init; }
    public required string Name { get; init; }
    public required string Callsign { get; init; }
    public double? Frequency { get; init; }
    public int Modulation { get; init; }
    public required List<EventUnit> Units { get; init; }
    public required List<EventPoint> Route { get; init; }
    /// <summary>Package 1–6 the mission maker put it in, or 0.</summary>
    public int Package { get; set; }

    public bool IsFlight => Category is "plane" or "helicopter";
    /// <summary>A ground group with SAM, AAA or MANPADS units (or a SAM site's radars): listed
    /// apart, drawn with threat rings.</summary>
    public bool IsAirDefence => Category == "vehicle" && Units.Any(u => ThreatRanges.IsAirDefence(u.Type));
    public bool HasPlayers => Units.Any(u => u.Player);
    public bool Visible => Units.Any(u => u.Visible);
    public string Types => string.Join(", ", Units.GroupBy(u => u.Type).Select(g => g.Count() > 1 ? $"{g.Key} ×{g.Count()}" : g.Key));
    public string FrequencyText => Frequency is { } f && f > 0 ? $"{f:0.000} {(Modulation == 1 ? "FM" : "AM")}" : "";

    /// <summary>Where the group is drawn and listed: its first point, else its lead.</summary>
    public (double X, double Z) Anchor => Route.Count > 0 ? (Route[0].X, Route[0].Z) : Units.Count > 0 ? (Units[0].X, Units[0].Z) : (0, 0);
}

/// <summary>A zone of the event: from the mission's trigger zones or made by the mission maker;
/// a circle (centre, radius) or a polygon (vertices), DCS metres.</summary>
public sealed class EventZone
{
    public required string Name { get; set; }
    public double X { get; set; }
    public double Z { get; set; }
    public double Radius { get; set; }
    public List<(double X, double Z)>? Verts { get; set; }
    public bool FromMission { get; init; }
    public bool Visible { get; set; } = true;
    /// <summary>One of <see cref="ZoneColors.Names"/>; amber unless the mission maker picked another.</summary>
    public string Color { get; set; } = ZoneColors.Default;

    public bool IsPolygon => Verts is { Count: >= 3 };

    /// <summary>Moves the zone (every corner of a polygon) by this many metres.</summary>
    public void MoveBy(double dx, double dz)
    {
        X += dx;
        Z += dz;
        if (Verts is { } v)
            for (var i = 0; i < v.Count; i++) v[i] = (v[i].X + dx, v[i].Z + dz);
    }

    /// <summary>A polygon's centre: the average of its corners (circles: their centre).</summary>
    public (double X, double Z) Centre => IsPolygon ? (Verts!.Average(v => v.X), Verts!.Average(v => v.Z)) : (X, Z);
}

/// <summary>The few colours a zone may have, by name (event file) and RGB (maps, list).</summary>
public static class ZoneColors
{
    public const string Default = "amber";

    public static readonly IReadOnlyList<(string Name, byte R, byte G, byte B)> All =
    [
        ("amber", 0xFF, 0xC8, 0x3C),
        ("red", 0xFF, 0x5A, 0x4F),
        ("blue", 0x4D, 0xA3, 0xFF),
        ("green", 0x5B, 0xD1, 0x6E),
        ("white", 0xE8, 0xEE, 0xF2),
        ("purple", 0xB5, 0x7C, 0xFF),
    ];

    public static IEnumerable<string> Names => All.Select(c => c.Name);

    /// <summary>A known colour name as it is stored, else amber (a newer or damaged file).</summary>
    public static string Normal(string? name) =>
        All.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Name ?? Default;

    public static (byte R, byte G, byte B) Rgb(string? name)
    {
        var c = All.First(c => c.Name == Normal(name));
        return (c.R, c.G, c.B);
    }
}

/// <summary>The mission maker's edits to a plan as a snapshot to go back to (undo): which units
/// are kept, each group's package, and the zones with their shape, name, colour and tick.</summary>
public sealed class EventSnapshot
{
    private readonly Dictionary<EventUnit, bool> _visible;
    private readonly Dictionary<EventGroup, int> _packages;
    private readonly List<(EventZone Zone, string Name, double X, double Z, double Radius, List<(double X, double Z)>? Verts, bool Visible, string Color)> _zones;

    public EventSnapshot(EventPlan plan)
    {
        _visible = plan.Groups.SelectMany(g => g.Units).ToDictionary(u => u, u => u.Visible);
        _packages = plan.Groups.ToDictionary(g => g, g => g.Package);
        _zones = plan.Zones.Select(z => (z, z.Name, z.X, z.Z, z.Radius, z.Verts?.ToList(), z.Visible, z.Color)).ToList();
    }

    /// <summary>Puts the plan back as it was (the same zone objects, so a selection of them stays valid).</summary>
    public void Restore(EventPlan plan)
    {
        foreach (var (u, v) in _visible) u.Visible = v;
        foreach (var (g, p) in _packages) g.Package = p;
        plan.Zones.Clear();
        foreach (var (z, name, x, zz, r, verts, visible, color) in _zones)
        {
            z.Name = name;
            z.X = x;
            z.Z = zz;
            z.Radius = r;
            z.Verts = verts?.ToList();
            z.Visible = visible;
            z.Color = color;
            plan.Zones.Add(z);
        }
    }
}

/// <summary>The Event tab's plan: what a mission maker reads from a .miz, trims (hidden units,
/// zones, packages) and shares with the event's controllers as a file.</summary>
public sealed class EventPlan
{
    public required string Name { get; set; }
    public required string Theatre { get; init; }
    public DateOnly Date { get; init; }
    /// <summary>Mission start, seconds after midnight.</summary>
    public double StartTime { get; init; }
    public required List<EventGroup> Groups { get; init; }
    public required List<EventZone> Zones { get; init; }
    /// <summary>Kneeboard pages of the mission (zip entry names under KNEEBOARD/).</summary>
    public List<string> Kneeboards { get; init; } = [];
    /// <summary>The .miz it was read from (null for an event file).</summary>
    public string? MissionPath { get; init; }
    /// <summary>The event file it was opened from (null for a mission).</summary>
    public string? EventPath { get; init; }
    /// <summary>An event file's: when it was saved (UTC) and by whom (the controller's callsign), if known.</summary>
    public DateTime? SavedAt { get; init; }
    public string? Author { get; init; }

    public string StartText => TimeSpan.FromSeconds(StartTime % 86400).ToString(@"hh\:mm");

    public static EventPlan FromMission(MissionFile m) => new()
    {
        Name = m.Name,
        Theatre = m.Theatre,
        Date = m.Date,
        StartTime = m.StartTime,
        MissionPath = m.Path,
        Kneeboards = [.. m.Kneeboards],
        Groups = m.Groups.Where(g => g.Units.Count > 0).Select(g => new EventGroup
        {
            Id = g.Id,
            Coalition = g.Coalition,
            Category = g.Category,
            Name = g.Name,
            Callsign = g.IsAir ? g.Callsign : g.Name,
            Frequency = g.Frequency,
            Modulation = g.Modulation,
            // Objects start left out: the mission maker ticks what the controllers should see.
            Units = g.Units.Select(u => new EventUnit
            {
                Id = u.Id, Name = u.Name, Type = u.Type, X = u.X, Z = u.Z, Alt = u.Alt, Heading = u.Heading, Player = u.IsPlayer,
                Visible = g.IsAir,
            }).ToList(),
            // Ground and ship routes are kept too (a convoy's road); statics have none.
            Route = g.Waypoints.Select(w => new EventPoint(w.Name, w.X, w.Z, w.Alt, w.Speed, w.Type)).ToList(),
        }).ToList(),
        Zones = m.Zones.Select(z => new EventZone
        {
            Name = z.Name, X = z.X, Z = z.Z, Radius = z.Radius, Verts = z.Verts?.ToList(), FromMission = true,
        }).ToList(),
    };
}
