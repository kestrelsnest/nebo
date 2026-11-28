using System.IO;
using System.Text.Json;
using Nebo.Client.Core;

namespace Nebo.Client.Srs;

/// <summary>The controller's ten SRS channels and what each is for (<see cref="ChannelPlan"/>,
/// picked in the SRS tab). Read live from the SRS app while it sends its state
/// (<see cref="SrsAppListener"/>); otherwise as NEBO last set them (kept in the settings; a
/// package's channel shows the package's frequency). Setting a channel tunes that radio of the
/// SRS app; transmitting also makes it the radio that transmits. The controller's saved default
/// channels (Save as default) are tuned in whenever the SRS app connects.</summary>
public static class SrsChannels
{
    private static SrsSettings Settings => AppState.Settings.Srs;
    private static SrsAppState? Live => SrsAppListener.Instance.State;
    private static ChannelPlan Plan => AppState.Channels;

    public static event Action? Changed;

    private static bool _wasLive;

    static SrsChannels()
    {
        AppState.Packages.Changed += () => Changed?.Invoke();
        Plan.Changed += () => Changed?.Invoke();
        SrsAppListener.Instance.Changed += () =>
        {
            var live = Live is not null;
            if (live && !_wasLive) ApplyDefaults();
            _wasLive = live;
            AdoptPackageFrequencies();
            Changed?.Invoke();
        };
    }

    /// <summary>Called at start-up so the SRS app's first connection is seen even before any
    /// panel asks for a channel.</summary>
    public static void Start() { }

    /// <summary>The SRS app has just connected: every channel with a saved default that the app
    /// has elsewhere is tuned to it. Never in snapshot mode (tests must not drive the real app).</summary>
    private static void ApplyDefaults()
    {
        if (Dev.DebugSnapshot.Active || Settings.DefaultChannels is not { } defaults || Live is not { } s) return;
        for (var ch = 1; ch <= Math.Min(ChannelPlan.Count, defaults.Length); ch++)
            if (defaults[ch - 1] is { } f && (s.Radio(ch) is not { Off: false } r || Math.Abs(r.Mhz - f) > 0.0005)) Set(ch, f);
    }

    /// <summary>True while the channels shown are the SRS app's own.</summary>
    public static bool IsLive => Live is not null;

    public static double? Mhz(int channel)
    {
        if (Live?.Radio(channel) is { } r) return r.Off ? null : r.Mhz;
        if (Plan.PackageOf(channel) is > 0 and var p) return AppState.Packages[p].Mhz;
        return channel >= 1 && channel <= Settings.Channels.Length ? Settings.Channels[channel - 1] : null;
    }

    /// <summary>The SRS app's name for a radio ("UHF Guard"…), when read live.</summary>
    public static string? RadioName(int channel) => Live?.Radio(channel)?.Name;

    /// <summary>An FM-only radio (SRS's "VHF FM", 30–76 MHz): it cannot take an AM frequency such
    /// as a tower's. From the SRS app while it runs, else from its installed radio list.</summary>
    public static bool IsFm(int channel) =>
        Live?.Radio(channel) is { } r ? r.Modulation == SrsModulation.Fm : InstalledModulation(channel) == SrsModulation.Fm;

    private static int?[]? _installed;

    /// <summary>The modulation of a radio in the SRS app's awacs-radios.json (index 0 = intercom).</summary>
    private static int? InstalledModulation(int channel)
    {
        _installed ??= ReadInstalled();
        return channel >= 0 && channel < _installed.Length ? _installed[channel] : null;
    }

    private static int?[] ReadInstalled()
    {
        try
        {
            if (SrsApp.ExePath is not { } exe || Path.Combine(Path.GetDirectoryName(exe)!, "awacs-radios.json") is not { } file || !File.Exists(file)) return [];
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            return doc.RootElement.EnumerateArray()
                .Select(r => r.TryGetProperty("modulation", out var m) && m.TryGetInt32(out var v) ? v : (int?)null).ToArray();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or InvalidOperationException)
        {
            AppLog.Write($"srs: awacs-radios.json not read ({ex.Message})");
            return [];
        }
    }

    /// <summary>The channel selected to transmit: the app's, else the one NEBO last selected.</summary>
    public static int? Transmitting => Live is { } s ? s.Selected : Settings.Transmit;

    /// <summary>The channel the app is transmitting on this moment, if any.</summary>
    public static int? SendingNow => Live?.SendingOn;

    /// <summary>Clients the app counts on a channel (its own view; for when NEBO's SRS
    /// connection is not up).</summary>
    public static int? AppCount(int channel) => Live?.TunedOn(channel);

    /// <summary>Sets a channel's frequency (null clears it in NEBO only) and tunes the radio.
    /// A package's channel sets the package's frequency.</summary>
    public static void Set(int channel, double? mhz)
    {
        if (Plan.PackageOf(channel) is > 0 and var p)
        {
            AppState.Packages[p].Mhz = mhz;
            AppState.Packages.Edited();  // raises Changed through the packages
        }
        else
        {
            KeepOwn(channel, mhz);
            Changed?.Invoke();
        }
        if (mhz is { } f) SrsBridge.Instance.Tune(channel, f, select: false);
    }

    private static void KeepOwn(int channel, double? mhz)
    {
        if (channel is < 1 or > ChannelPlan.Count) return;
        if (Settings.Channels.Length < ChannelPlan.Count)
            Settings.Channels = [.. Settings.Channels, .. new double?[ChannelPlan.Count - Settings.Channels.Length]];
        Settings.Channels[channel - 1] = mhz;
    }

    /// <summary>Gives a channel its role (SRS tab). A channel leaving a package keeps the package's
    /// frequency as its own; the package's old channel does too. A package taking a channel keeps
    /// its own frequency (the channel is tuned to it) or, with none yet, takes the channel's.</summary>
    public static void AssignRole(int channel, string role)
    {
        role = ChannelPlan.Normal(role);
        if (Plan.Role(channel) == role) return;
        var here = Mhz(channel);
        if (Plan.PackageOf(channel) is > 0 and var was) KeepOwn(channel, AppState.Packages[was].Mhz);
        Package? package = null;
        if (role is ['P', var d] && AppState.Packages[d - '0'] is var p)
        {
            package = p;
            if (Plan.ForPackage(p.Number) is { } old && old != channel) KeepOwn(old, p.Mhz);
        }
        Plan.SetRole(channel, role);
        if (package is null) return;
        if (package.Mhz is { } f) SrsBridge.Instance.Tune(channel, f, select: false);
        else if (here is { } h)
        {
            package.Mhz = Math.Round(h, 3);
            AppState.Packages.Edited();
        }
    }

    /// <summary>Transmits on a channel at once; a package channel is tuned to the package's
    /// frequency first (JUMP).</summary>
    public static void Transmit(int channel)
    {
        var f = Plan.PackageOf(channel) is > 0 and var p ? AppState.Packages[p].Mhz ?? Mhz(channel) : Mhz(channel);
        if (f is not { } mhz) return;
        SrsBridge.Instance.Tune(channel, mhz, select: true);
        Settings.Transmit = channel;
        Changed?.Invoke();
    }

    /// <summary>A package with no frequency of its own takes its channel's from the SRS app.</summary>
    private static void AdoptPackageFrequencies()
    {
        if (Live is not { } s) return;
        var adopted = false;
        foreach (var p in AppState.Packages.All)
            if (p.Mhz is null && Plan.ForPackage(p.Number) is { } ch && s.Radio(ch) is { Off: false } r)
            {
                p.Mhz = Math.Round(r.Mhz, 3);
                adopted = true;
            }
        if (adopted) AppState.Packages.Edited();
    }
}
