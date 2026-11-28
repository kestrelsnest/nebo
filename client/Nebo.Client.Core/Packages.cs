namespace Nebo.Client.Core;

/// <summary>A package: own aircraft the controller works together, with a name, a frequency and
/// a colour the controller picks. Its SRS channel is whichever one the controller gave it in the
/// SRS tab (<see cref="ChannelPlan"/>), if any.</summary>
public sealed class Package(int number)
{
    private readonly List<long> _members = [];

    /// <summary>1–6: the tag beside its aircraft ("P1").</summary>
    public int Number { get; } = number;
    public string Name { get; set; } = $"Package {number}";
    /// <summary>The package's frequency in MHz; null until set.</summary>
    public double? Mhz { get; set; }
    /// <summary>"#RRGGBB" from <see cref="PackagePalette"/>: on every map it wins over a controller's colour.</summary>
    public string Color { get; set; } = PackagePalette.Default(number);
    /// <summary>The routes of the open event's flights in this package are drawn on the live maps.</summary>
    public bool ShowRoute { get; set; } = true;
    public IReadOnlyList<long> Members => _members;
    public string Tag => $"P{Number}";

    internal bool Add(long unit)
    {
        if (_members.Contains(unit)) return false;
        _members.Add(unit);
        return true;
    }

    internal bool Remove(long unit) => _members.Remove(unit);
    internal int RemoveAll(Predicate<long> gone) => _members.RemoveAll(gone);
}

/// <summary>The colours a package may have: bright, and apart from the identity palette (blue
/// own, red hostile, yellow unknown) so a package stands out on every map.</summary>
public static class PackagePalette
{
    public static readonly IReadOnlyList<string> Colors =
    [
        "#FF5CE1",  // magenta
        "#2EE6D6",  // cyan
        "#A8F03C",  // lime
        "#FFA82E",  // orange
        "#B57CFF",  // violet
        "#EDEDED",  // white
        "#FF8FB1",  // pink
        "#7CFFB2",  // mint
        "#FF7A59",  // coral
        "#D2B4FF",  // lavender
        "#1FB5A5",  // teal
        "#C8A27A",  // tan
    ];

    /// <summary>Package n's colour until the controller picks one (the first six, in order).</summary>
    public static string Default(int number) => Colors[(Math.Max(1, number) - 1) % Colors.Count];

    /// <summary>A palette colour as stored, else null (unknown or damaged).</summary>
    public static string? Normal(string? hex) => Colors.FirstOrDefault(c => c.Equals(hex, StringComparison.OrdinalIgnoreCase));

    public static (byte R, byte G, byte B) Rgb(string hex)
    {
        var v = Convert.ToInt32(hex.TrimStart('#'), 16);
        return ((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }
}

/// <summary>The controller's six packages. An aircraft is in one package at most. Not
/// thread-safe: use from the UI thread.</summary>
public sealed class PackageBook
{
    public const int Count = 6;

    public PackageBook() => All = Enumerable.Range(1, Count).Select(n => new Package(n)).ToArray();

    public IReadOnlyList<Package> All { get; }

    public event Action? Changed;

    public Package this[int number] => All[number - 1];

    public Package? PackageOf(long unit) => All.FirstOrDefault(p => p.Members.Contains(unit));

    /// <summary>Puts a unit into package <paramref name="number"/>, out of any other.</summary>
    public void Add(int number, long unit)
    {
        foreach (var p in All.Where(p => p.Number != number)) p.Remove(unit);
        this[number].Add(unit);
        Changed?.Invoke();
    }

    public void Remove(long unit)
    {
        if (All.Count(p => p.Remove(unit)) > 0) Changed?.Invoke();
    }

    /// <summary>Drops members that no longer exist (shot down, landed and despawned, a new mission).</summary>
    public void Prune(Func<long, bool> exists)
    {
        if (All.Sum(p => p.RemoveAll(u => !exists(u))) > 0) Changed?.Invoke();
    }

    /// <summary>Name, frequency or colour edited: maps and lists redraw.</summary>
    public void Edited() => Changed?.Invoke();
}
