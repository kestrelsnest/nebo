namespace Nebo.Client.Core;

/// <summary>What each of the controller's ten SRS radios ("channels") is for, picked by the
/// controller in the SRS tab: free (the default), ATC (picking up a pilot tunes one of these to
/// his airfield's tower; so does the ATC tab) or one package's (P1–P6: the package's frequency
/// lives with the package, JUMP transmits on it). A package has one channel at most. Nothing is
/// fixed to a channel; whether a radio is FM-only is the SRS app's, not the plan's.
/// Not thread-safe: use from the UI thread.</summary>
public sealed class ChannelPlan
{
    public const int Count = 10;
    public const string Free = "", Atc = "ATC";

    private readonly string[] _roles = Enumerable.Repeat(Free, Count).ToArray();

    public event Action? Changed;

    public static string PackageRole(int number) => $"P{number}";

    /// <summary>A role as stored ("", "ATC", "P1"…"P6"); anything else is free.</summary>
    public static string Normal(string? role) =>
        role == Atc ? Atc
        : role is ['P', var d] && d - '0' is var n && n >= 1 && n <= PackageBook.Count ? PackageRole(n)
        : Free;

    /// <summary>The roles as saved (index 0 = channel 1); a package claimed twice keeps its first channel.</summary>
    public void Load(IReadOnlyList<string?>? roles)
    {
        for (var i = 0; i < Count; i++)
        {
            var role = Normal(roles is not null && i < roles.Count ? roles[i] : null);
            _roles[i] = role.StartsWith('P') && _roles.Take(i).Contains(role) ? Free : role;
        }
        Changed?.Invoke();
    }

    public string?[] Save() => [.. _roles];

    /// <summary>"", "ATC" or "P1"…; "" outside 1–10.</summary>
    public string Role(int channel) => channel is >= 1 and <= Count ? _roles[channel - 1] : Free;

    /// <summary>Gives a channel its role; a package role leaves the channel that had it (free now).</summary>
    public void SetRole(int channel, string? role)
    {
        if (channel is < 1 or > Count) return;
        role = Normal(role);
        if (_roles[channel - 1] == role) return;
        if (role.StartsWith('P'))
            for (var i = 0; i < Count; i++)
                if (_roles[i] == role) _roles[i] = Free;
        _roles[channel - 1] = role;
        Changed?.Invoke();
    }

    /// <summary>The channel of package <paramref name="number"/>, or null when it has none.</summary>
    public int? ForPackage(int number)
    {
        var i = Array.IndexOf(_roles, PackageRole(number));
        return i < 0 ? null : i + 1;
    }

    /// <summary>The package a channel belongs to, or 0.</summary>
    public int PackageOf(int channel) => Role(channel) is ['P', var d] ? d - '0' : 0;

    public bool IsAtc(int channel) => Role(channel) == Atc;

    public IEnumerable<int> AtcChannels => Enumerable.Range(1, Count).Where(IsAtc);

    /// <summary>Channels with no role: the controller's for anything.</summary>
    public IEnumerable<int> FreeChannels => Enumerable.Range(1, Count).Where(c => Role(c) == Free);

    /// <summary>The ATC channel for a tower frequency, or null with none picked.</summary>
    public int? ChooseAtc(Func<int, double?> tunedMhz, double mhz, IReadOnlyDictionary<int, DateTime> lastUsed) =>
        ChooseAtc(AtcChannels.ToList(), tunedMhz, mhz, lastUsed);

    /// <summary>Of these ATC channels: the one already on the frequency, else an empty one, else
    /// the one used longest ago (<paramref name="lastUsed"/>: never used counts as oldest).</summary>
    public static int? ChooseAtc(IReadOnlyList<int> atc, Func<int, double?> tunedMhz, double mhz, IReadOnlyDictionary<int, DateTime> lastUsed)
    {
        if (atc.Count == 0) return null;
        foreach (var ch in atc)
            if (tunedMhz(ch) is { } f && Math.Abs(f - mhz) < 0.0005) return ch;
        foreach (var ch in atc)
            if (tunedMhz(ch) is null) return ch;
        return atc.OrderBy(ch => lastUsed.TryGetValue(ch, out var t) ? t : DateTime.MinValue).First();
    }
}
