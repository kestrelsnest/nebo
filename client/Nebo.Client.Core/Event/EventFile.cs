using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nebo.Client.Core.Event;

/// <summary>The event file (.nebo-event) a mission maker shares with the event's controllers: a
/// zip with event.json (only what is kept: visible units, groups with any, visible zones) and the
/// mission's kneeboard pages under their KNEEBOARD/ names. Opened read-only.</summary>
public static class EventFile
{
    public const string Extension = ".nebo-event";
    public const int Format = 1;
    private const string Json = "event.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private sealed record FileDto(int Format, string Name, string Theatre, string Date, double Start,
        List<GroupDto> Groups, List<ZoneDto> Zones, List<string> Kneeboards, DateTime? SavedAt = null, string? Author = null);

    private sealed record GroupDto(int Id, string Coalition, string Category, string Name, string Callsign,
        double? Frequency, int Modulation, int Package, List<UnitDto> Units, List<PointDto> Route);

    private sealed record UnitDto(int Id, string Name, string Type, double X, double Z, double Alt, double Heading, bool Player);

    private sealed record PointDto(string Name, double X, double Z, double Alt, double Speed, string Type);

    private sealed record ZoneDto(string Name, double X, double Z, double Radius, List<double[]>? Verts, string? Color = null);

    /// <summary>Writes what the plan keeps; <paramref name="page"/> gives a kneeboard page's bytes
    /// (null: left out); <paramref name="author"/> is the saving controller's callsign, if any.</summary>
    public static void Save(EventPlan plan, string path, Func<string, byte[]?> page, string? author = null)
    {
        var groups = plan.Groups.Where(g => g.Visible).Select(g => new GroupDto(g.Id, g.Coalition, g.Category, g.Name, g.Callsign,
            g.Frequency, g.Modulation, g.Package,
            g.Units.Where(u => u.Visible).Select(u => new UnitDto(u.Id, u.Name, u.Type, u.X, u.Z, u.Alt, u.Heading, u.Player)).ToList(),
            g.Route.Select(r => new PointDto(r.Name, r.X, r.Z, r.Alt, r.Speed, r.Type)).ToList())).ToList();
        var zones = plan.Zones.Where(z => z.Visible)
            .Select(z => new ZoneDto(z.Name, z.X, z.Z, z.Radius, z.Verts?.Select(v => new[] { v.X, v.Z }).ToList(),
                z.Color == ZoneColors.Default ? null : z.Color)).ToList();
        var pages = new List<(string Name, byte[] Data)>();
        foreach (var k in plan.Kneeboards)
            if (page(k) is { } data) pages.Add((k, data));
        var dto = new FileDto(Format, plan.Name, plan.Theatre, plan.Date.ToString("yyyy-MM-dd"), plan.StartTime, groups, zones,
            pages.Select(p => p.Name).ToList(), DateTime.UtcNow, string.IsNullOrWhiteSpace(author) ? null : author.Trim());

        var tmp = path + ".tmp";
        using (var zip = ZipFile.Open(tmp, ZipArchiveMode.Create))
        {
            using (var s = zip.CreateEntry(Json, CompressionLevel.Optimal).Open())
                JsonSerializer.Serialize(s, dto, Options);
            foreach (var (name, data) in pages)
            {
                using var s = zip.CreateEntry(name, CompressionLevel.NoCompression).Open();  // images: compressed already
                s.Write(data);
            }
        }
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>Reads an event file into a read-only plan; throws InvalidDataException with a
    /// message to show when it is no event file.</summary>
    public static EventPlan Load(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        var entry = zip.GetEntry(Json) ?? throw new InvalidDataException($"{Path.GetFileName(path)}: not a NEBO event file");
        FileDto dto;
        try
        {
            using var s = entry.Open();
            dto = JsonSerializer.Deserialize<FileDto>(s, Options) ?? throw new InvalidDataException("empty event file");
        }
        catch (JsonException e) { throw new InvalidDataException($"{Path.GetFileName(path)}: damaged event file ({e.Message})"); }
        if (dto.Format > Format) throw new InvalidDataException($"{Path.GetFileName(path)} is from a newer NEBO (format {dto.Format}): update NEBO to open it");
        return new EventPlan
        {
            Name = dto.Name,
            Theatre = dto.Theatre,
            Date = DateOnly.TryParse(dto.Date, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : default,
            StartTime = dto.Start,
            EventPath = path,
            SavedAt = dto.SavedAt is { } at ? DateTime.SpecifyKind(at, DateTimeKind.Utc) : null,
            Author = dto.Author,
            Kneeboards = dto.Kneeboards ?? [],
            Groups = (dto.Groups ?? []).Select(g => new EventGroup
            {
                Id = g.Id, Coalition = g.Coalition, Category = g.Category, Name = g.Name, Callsign = g.Callsign,
                Frequency = g.Frequency, Modulation = g.Modulation, Package = g.Package,
                Units = (g.Units ?? []).Select(u => new EventUnit
                {
                    Id = u.Id, Name = u.Name, Type = u.Type, X = u.X, Z = u.Z, Alt = u.Alt, Heading = u.Heading, Player = u.Player,
                }).ToList(),
                Route = (g.Route ?? []).Select(r => new EventPoint(r.Name, r.X, r.Z, r.Alt, r.Speed, r.Type)).ToList(),
            }).ToList(),
            Zones = (dto.Zones ?? []).Select(z => new EventZone
            {
                Name = z.Name, X = z.X, Z = z.Z, Radius = z.Radius,
                Verts = z.Verts?.Where(v => v.Length >= 2).Select(v => (v[0], v[1])).ToList(),
                Color = ZoneColors.Normal(z.Color),
            }).ToList(),
        };
    }

    /// <summary>A kneeboard page kept in an event file.</summary>
    public static byte[]? ReadPage(string path, string name)
    {
        using var zip = ZipFile.OpenRead(path);
        if (zip.GetEntry(name) is not { } e) return null;
        using var s = e.Open();
        using var m = new MemoryStream();
        s.CopyTo(m);
        return m.ToArray();
    }
}
