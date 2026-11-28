namespace Nebo.Client.Core;

/// <summary>Approximate maximum engagement ranges of SAM/AAA systems by DCS type name, for
/// threat rings. Ballpark values for situational awareness, not weapon-model data.</summary>
public static class ThreatRanges
{
    private static readonly Dictionary<string, double> RangeKm = new(StringComparer.Ordinal)
    {
        // SA-2 / SA-3 / SA-5
        ["SNR_75V"] = 40, ["S_75M_Volhov"] = 40,
        ["RPC_5N62V"] = 200, ["S-200_Launcher"] = 200,
        ["snr s-125 tr"] = 18, ["5p73 s-125 ln"] = 18,
        // SA-6
        ["Kub 1S91 str"] = 25, ["Kub 2P25 ln"] = 25,
        // SA-8 / SA-15 / SA-19 / SA-13 / SA-9
        ["Osa 9A33 ln"] = 10, ["Tor 9A331"] = 12, ["2S6 Tunguska"] = 8,
        ["Strela-10M3"] = 5, ["Strela-1 9P31"] = 4,
        // SA-11
        ["SA-11 Buk SR 9S18M1"] = 35, ["SA-11 Buk LN 9A310M1"] = 35, ["SA-11 Buk CC 9S470M1"] = 35,
        // SA-10
        ["S-300PS 40B6M tr"] = 75, ["S-300PS 5P85C ln"] = 75, ["S-300PS 5P85D ln"] = 75,
        // MANPADS
        ["SA-18 Igla manpad"] = 5, ["SA-18 Igla-S manpad"] = 5, ["Igla manpad INS"] = 5,
        ["Stinger manpad"] = 4.5, ["Stinger manpad GRG"] = 4.5, ["Stinger manpad dsr"] = 4.5, ["Soldier stinger"] = 4.5,
        // AAA
        ["ZSU-23-4 Shilka"] = 2.5, ["ZSU_57_2"] = 3,
        ["ZU-23 Emplacement"] = 2.5, ["ZU-23 Emplacement Closed"] = 2.5, ["Ural-375 ZU-23"] = 2.5,
        ["ZU-23 Insurgent"] = 2.5, ["ZU-23 Closed Insurgent"] = 2.5, ["Ural-375 ZU-23 Insurgent"] = 2.5,
        ["S-60_Type59_Artillery"] = 6, ["KS-19"] = 10, ["bofors40"] = 4, ["flak18"] = 4,
        ["Vulcan"] = 2, ["Gepard"] = 4,
        // Short-range western
        ["M1097 Avenger"] = 5, ["M48 Chaparral"] = 6, ["M6 Linebacker"] = 5, ["HQ-7_LN_EO"] = 12,
        // Western
        ["Patriot str"] = 100, ["Patriot ln"] = 100,
        ["Hawk tr"] = 40, ["Hawk ln"] = 40,
        ["Roland ADS"] = 8, ["rapier_fsa_launcher"] = 7,
        ["NASAMS_LN_C"] = 25, ["NASAMS_LN_B"] = 25, ["HQ-7_LN_SP"] = 12, ["HQ-7_STR_SP"] = 12,
    };

    /// <summary>Air defence units with no ring of their own: search radars, command posts of SAM
    /// sites (they make a group a SAM site).</summary>
    private static readonly HashSet<string> Sensors = new(StringComparer.Ordinal)
    {
        "p-19 s-125 sr", "1L13 EWR", "55G6 EWR", "Dog Ear radar", "RLS_19J6", "SON_9",
        "S-300PS 64H6E sr", "S-300PS 40B6MD sr", "S-300PS 54K6 cp",
        "Hawk sr", "Hawk pcp", "Hawk cwar", "Patriot cp", "Patriot AMG", "Patriot ECS", "Patriot EPP",
        "NASAMS_Radar_MPQ64F1", "NASAMS_Command_Post", "Roland Radar",
        "rapier_fsa_blindfire_radar", "rapier_fsa_optical_tracker_unit",
    };

    /// <summary>Range in metres, or null when the type has no threat ring.</summary>
    public static double? MetersFor(string? type) =>
        type is not null && RangeKm.TryGetValue(type, out var km) ? km * 1000 : null;

    /// <summary>A SAM, AAA or MANPADS unit, or a SAM site's radar or command post.</summary>
    public static bool IsAirDefence(string? type) => type is not null && (RangeKm.ContainsKey(type) || Sensors.Contains(type));
}
