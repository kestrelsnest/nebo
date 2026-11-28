// Mission reading ported from Kneeboard Generator (same author).
using System.IO.Compression;
using System.Text;

namespace Nebo.Client.Core.Event;

/// <summary>A route point of a mission group: DCS map metres (X north, Z east), altitude (m).</summary>
public sealed record MizWaypoint(int Index, string Name, string Type, string Action, double X, double Z, double Alt,
    string AltType, double Speed, int? AirdromeId, int? LinkUnitId);

public sealed record MizPreset(int Radio, int Channel, double Mhz);

public sealed record MizUnit(int Id, string Name, string Type, string Skill, string Callsign, double X, double Z, double Alt,
    double Heading, IReadOnlyList<MizPreset> Presets)
{
    public bool IsPlayer => Skill is "Client" or "Player";
}

/// <summary>A group of the mission: coalition ("blue", "red", "neutrals"), category ("plane",
/// "helicopter", "vehicle", "ship", "static"), its units and route.</summary>
public sealed record MizGroup(int Id, string Coalition, string Country, string Category, string Name, string Task,
    double? Frequency, int Modulation, IReadOnlyList<MizUnit> Units, IReadOnlyList<MizWaypoint> Waypoints, bool LateActivation)
{
    public bool IsAir => Category is "plane" or "helicopter";
    public bool HasPlayers => Units.Any(u => u.IsPlayer);
    public MizUnit Lead => Units[0];

    /// <summary>"Enfield 1" from "Enfield11"; the group name without a callsign.</summary>
    public string Callsign
    {
        get
        {
            var cs = Units.Count > 0 ? Lead.Callsign : "";
            if (string.IsNullOrEmpty(cs) || cs.All(char.IsDigit)) return Name;
            var digits = cs.Reverse().TakeWhile(char.IsDigit).Count();
            return digits >= 2 ? $"{cs[..^digits]} {cs[^digits..^(digits - 1)]}" : cs;
        }
    }

    public string TypeSummary => string.Join(", ", Units.GroupBy(u => u.Type).Select(g => g.Count() > 1 ? $"{g.Key} ×{g.Count()}" : g.Key));
}

/// <summary>A trigger zone: a circle (centre, radius) or a quad / polygon (vertices), DCS metres.</summary>
public sealed record MizZone(int Id, string Name, double X, double Z, double Radius, IReadOnlyList<(double X, double Z)>? Verts);

/// <summary>A DCS mission file (.miz) as the Event tab reads it: theatre, date and start time,
/// every group with its units and route, the trigger zones, and the kneeboard pages it carries
/// (zip entries under KNEEBOARD/: shared, per aircraft type, or per unit).</summary>
public sealed class MissionFile
{
    public required string Path { get; init; }
    public required string Theatre { get; init; }
    public required DateOnly Date { get; init; }
    public required double StartTime { get; init; }
    public required IReadOnlyList<MizGroup> Groups { get; init; }
    public required IReadOnlyList<MizZone> Zones { get; init; }
    public required IReadOnlyList<string> Kneeboards { get; init; }
    public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);

    public static MissionFile Load(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        string Read(string name)
        {
            var e = zip.GetEntry(name) ?? throw new InvalidDataException($"{name} missing in {System.IO.Path.GetFileName(path)}: not a DCS mission");
            using var r = new StreamReader(e.Open(), Encoding.UTF8);
            return r.ReadToEnd();
        }
        var raw = LuaTable.ParseAssignment(Read("mission"));
        var dict = zip.GetEntry("l10n/DEFAULT/dictionary") is not null ? LuaTable.ParseAssignment(Read("l10n/DEFAULT/dictionary")) : null;
        string Text(string? s) => s is not null && s.StartsWith("DictKey_", StringComparison.Ordinal) ? dict?.Str(s) ?? "" : s ?? "";

        var groups = new List<MizGroup>();
        foreach (var side in new[] { "blue", "red", "neutrals" })
            foreach (var c in raw.Tab("coalition")?.Tab(side)?.Tab("country")?.Tables() ?? [])
                foreach (var cat in new[] { "plane", "helicopter", "vehicle", "ship", "static" })
                    foreach (var g in c.Tab(cat)?.Tab("group")?.Tables() ?? [])
                        groups.Add(ReadGroup(g, side, c.Str("name") ?? "", cat, Text));

        var zones = new List<MizZone>();
        foreach (var z in raw.Tab("triggers")?.Tab("zones")?.Tables() ?? [])
        {
            var verts = z.Tab("verticies")?.Tables().Select(v => (v.Num("x") ?? 0, v.Num("y") ?? 0)).ToList();
            zones.Add(new MizZone((int)(z.Num("zoneId") ?? 0), z.Str("name") ?? "", z.Num("x") ?? 0, z.Num("y") ?? 0,
                z.Num("radius") ?? 0, (int)(z.Num("type") ?? 0) == 2 && verts is { Count: >= 3 } ? verts : null));
        }

        var date = raw.Tab("date");
        return new MissionFile
        {
            Path = path,
            Theatre = raw.Str("theatre") ?? "Caucasus",
            Date = new DateOnly((int)(date?.Num("Year") ?? 2000), (int)(date?.Num("Month") ?? 1), (int)(date?.Num("Day") ?? 1)),
            StartTime = raw.Num("start_time") ?? 0,
            Groups = groups,
            Zones = zones,
            Kneeboards = zip.Entries.Where(e => e.FullName.StartsWith("KNEEBOARD/", StringComparison.OrdinalIgnoreCase) && e.Length > 0)
                .Select(e => e.FullName).ToList(),
        };
    }

    /// <summary>The bytes of a zip entry (a kneeboard page).</summary>
    public static byte[] ReadEntry(string path, string entry)
    {
        using var zip = ZipFile.OpenRead(path);
        using var s = zip.GetEntry(entry)?.Open() ?? throw new FileNotFoundException(entry);
        using var m = new MemoryStream();
        s.CopyTo(m);
        return m.ToArray();
    }

    private static MizGroup ReadGroup(LuaTable g, string side, string country, string cat, Func<string?, string> text)
    {
        var units = new List<MizUnit>();
        foreach (var u in g.Tab("units")?.Tables() ?? [])
        {
            var presets = new List<MizPreset>();
            foreach (var kv in u.Tab("Radio")?.Items ?? [])
            {
                if (kv.Key is not long r || kv.Value is not LuaTable rt) continue;
                foreach (var ch in rt.Tab("channels")?.Items ?? [])
                    if (ch.Key is long n && ch.Value is double or long)
                        presets.Add(new MizPreset((int)r, (int)n, Convert.ToDouble(ch.Value)));
            }
            var cs = u["callsign"] switch { LuaTable t => t.Str("name") ?? "", string s => s, double d => ((long)d).ToString(), long l => l.ToString(), _ => "" };
            units.Add(new MizUnit((int)(u.Num("unitId") ?? 0), text(u.Str("name")), u.Str("type") ?? "", u.Str("skill") ?? "",
                cs, u.Num("x") ?? 0, u.Num("y") ?? 0, u.Num("alt") ?? 0, u.Num("heading") ?? 0,
                presets.OrderBy(p => p.Radio).ThenBy(p => p.Channel).ToList()));
        }
        var wps = new List<MizWaypoint>();
        var idx = 0;
        foreach (var p in g.Tab("route")?.Tab("points")?.Tables() ?? [])
            wps.Add(new MizWaypoint(idx++, text(p.Str("name")), p.Str("type") ?? "", p.Str("action") ?? "",
                p.Num("x") ?? 0, p.Num("y") ?? 0, p.Num("alt") ?? 0, p.Str("alt_type") ?? "BARO", p.Num("speed") ?? 0,
                (int?)p.Num("airdromeId"), (int?)p.Num("linkUnit") ?? (int?)p.Num("helipadId")));
        return new MizGroup((int)(g.Num("groupId") ?? 0), side, country, cat, text(g.Str("name")), g.Str("task") ?? "",
            g.Num("frequency"), (int)(g.Num("modulation") ?? 0), units, wps, g.Bool("lateActivation") ?? false);
    }
}
