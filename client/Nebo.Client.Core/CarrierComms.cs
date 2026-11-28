using System.Text.RegularExpressions;

namespace Nebo.Client.Core;

/// <summary>One call of the carrier comms checklist: a short title and the words, with
/// {placeholders} filled in from the group and the ship.</summary>
public sealed record CommsCall(string Title, string Text);

/// <summary>The carrier comms checklist: per recovery case, the calls the controller makes to an
/// inbound group, read from a text file the controller may edit. The file has a [case1],
/// [case2] and [case3] section; each line is "Title | words"; # starts a comment.</summary>
public static partial class CarrierComms
{
    /// <summary>The placeholders the words may use.</summary>
    public static readonly string[] Placeholders =
        ["callsign", "count", "type", "ship", "range", "case", "brc", "fb", "radial", "angels", "dme", "push", "altimeter", "tacan", "icls", "tower"];

    public const string Default = """
        # NEBO carrier comms checklist: the calls you make to each inbound group on the ATC tab's
        # Carrier view, one tick each. Edit freely; NEBO reads this file again when it changes.
        # Sections [case1], [case2], [case3]; each line "Title | words".
        # Filled in: {callsign} (package or group name) {count} {type} {ship} {range} (NM)
        # {case} {brc} {fb} (final bearing) {radial} (marshal radial) {angels} {dme} {push}
        # (push / expected approach time) {altimeter} (inches) {tacan} {icls} {tower} (ship radio).

        [case1]
        Check-in  | {callsign}, {ship}, radar contact {range} miles. Case I recovery, BRC {brc}, altimeter {altimeter}.
        Marshal   | {callsign}, hold overhead, left-hand, angels {angels}. Report see me.
        See me    | {callsign}, roger, continue holding angels {angels}, expect Charlie on call.
        Charlie   | {callsign}, signal Charlie.
        Switch    | {callsign}, switch tower {tower}.

        [case2]
        Check-in  | {callsign}, {ship}, radar contact {range} miles. Case II recovery, BRC {brc}, altimeter {altimeter}.
        Marshal   | {callsign}, marshal on the {radial} radial, {dme} DME, angels {angels}. Expected approach time {push}.
        Push      | {callsign}, push {push}, descend as Case III, report ten miles.
        Ten miles | {callsign}, roger ten miles, proceed visual, Case I break.
        Switch    | {callsign}, switch tower {tower}.

        [case3]
        Check-in  | {callsign}, {ship}, radar contact {range} miles. Case III recovery, CV-1 approach, expected final bearing {fb}, altimeter {altimeter}.
        Marshal   | {callsign}, marshal on the {radial} radial, {dme} DME, angels {angels}. Expected approach time {push}.
        Commence  | {callsign}, commence at {push}, push 250 knots, 4000 feet a minute, report platform.
        Platform  | {callsign}, roger platform, descend 2000 feet a minute to 1200, report ten miles.
        Dirty up  | {callsign}, ten miles, dirty up, final bearing {fb}, report six miles.
        Paddles   | {callsign}, three quarters of a mile, call the ball, contact paddles.
        """;

    /// <summary>The calls per recovery case (1–3) in a template text; a case with no section
    /// has none.</summary>
    public static IReadOnlyDictionary<int, IReadOnlyList<CommsCall>> Parse(string text)
    {
        var calls = new Dictionary<int, List<CommsCall>> { [1] = [], [2] = [], [3] = [] };
        int? section = null;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                section = line[1..^1].Trim().ToLowerInvariant() switch { "case1" => 1, "case2" => 2, "case3" => 3, _ => null };
                continue;
            }
            if (section is not { } c) continue;
            var bar = line.IndexOf('|');
            var (title, words) = bar < 0 ? ("", line) : (line[..bar].Trim(), line[(bar + 1)..].Trim());
            if (words.Length > 0) calls[c].Add(new CommsCall(title, words));
        }
        return calls.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<CommsCall>)kv.Value);
    }

    /// <summary>The words with each {placeholder} replaced by its value ("—" when it has none);
    /// unknown names stay as written.</summary>
    public static string Fill(string text, IReadOnlyDictionary<string, string?> values) =>
        Token().Replace(text, m => values.TryGetValue(m.Groups[1].Value.ToLowerInvariant(), out var v)
            ? string.IsNullOrEmpty(v) ? "—" : v
            : m.Value);

    [GeneratedRegex(@"\{([A-Za-z]+)\}")]
    private static partial Regex Token();
}
