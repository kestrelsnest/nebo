using Nebo.Client.Core;

namespace Nebo.Client.Map.Airfields;

/// <summary>A carrier's recovery as the Carrier view and its stack panel show it: the case DCS
/// runs and the inbound groups. Inbound are the aircraft in the carrier's runway queue (the
/// controller puts them there: a package card's Inbound button, the queue's suggestions, the
/// map's menu); everything else stays off the carrier view.</summary>
public static class CarrierStack
{
    public sealed record Picture(CarrierInfo Info, CarrierGeometry Geometry, LsoShip Ship, int Case, IReadOnlyList<Marshal.GroupSlot> Groups);

    public static Picture? For(long carrierId)
    {
        var store = AppState.Store;
        if (store.Carriers.FirstOrDefault(c => c.Id == carrierId) is not { } info
            || CarrierGeometry.For(info.Type) is not { } g || CarrierState.Ship(carrierId) is not { } ship) return null;
        var rcase = CaseAt(ship);
        var groups = Marshal.Groups(rcase, Inbound(ship),
            id => AppState.Packages.PackageOf(id) is { } p ? (p.Number, p.Name) : null, store.AbsTimeNow ?? 0);
        return new Picture(info, g, ship, rcase, groups);
    }

    /// <summary>The case DCS runs at the ship: the weather, and Case III whenever the sun is down.</summary>
    public static int CaseAt(LsoShip ship)
    {
        var store = AppState.Store;
        double? sun = null;
        if (store.Theatre is { } theatre && Sun.MissionUtc(store.Weather, store.AbsTimeNow, theatre.Id) is { } utc)
        {
            var (lat, lon) = theatre.ToLatLon(ship.X, ship.Z);
            sun = Sun.ElevationDeg(utc, lat, lon);
        }
        return Marshal.CaseFor(store.Weather, sun);
    }

    /// <summary>True for an aircraft the carrier view draws: in this carrier's queue.</summary>
    public static bool IsInbound(long carrierId, long unit) => AppState.Queues.For(RunwayQueues.CarrierKey(carrierId)).Contains(unit);

    /// <summary>The queue's airborne aircraft in queue order, with their range to the ship.</summary>
    private static IEnumerable<(Unit Unit, double RangeNm)> Inbound(LsoShip ship)
    {
        var store = AppState.Store;
        if (store.Theatre is not { } theatre) yield break;
        var (slat, slon) = theatre.ToLatLon(ship.X, ship.Z);
        foreach (var e in AppState.Queues.For(RunwayQueues.CarrierKey(ship.Id)).Entries)
        {
            if (store.Find(e.Unit)?.Unit is not { } u || u.Lat is not { } lat || u.Lon is not { } lon) continue;
            if ((u.Spd ?? 0) < 40 && (u.Alt ?? 0) < 60) continue;  // on a deck
            yield return (u, Nav.BearingRange(slat, slon, lat, lon).Meters / Groove.MetersPerNm);
        }
    }

    /// <summary>The values the comms templates fill in for a group.</summary>
    public static Dictionary<string, string?> Values(Picture p, Marshal.GroupSlot group)
    {
        var store = AppState.Store;
        var theatreId = store.Theatre?.Id ?? "";
        var types = group.Members.Select(m => m.Unit.Type).Where(t => t is not null).Distinct().Select(t => Symbology.ShortType(t!)).ToList();
        var fb = p.Geometry.Arrested ? Groove.FinalBearingGrid(p.Ship, p.Geometry) : p.Ship.Hdg;
        var label = CarrierGeometry.Label(p.Info.Type);
        return new Dictionary<string, string?>
        {
            ["callsign"] = group.Name,
            ["count"] = group.Members.Count.ToString(),
            ["type"] = string.Join("/", types),
            ["ship"] = label.Contains(' ') ? label[(label.IndexOf(' ') + 1)..] : label,
            ["range"] = $"{group.RangeNm:0}",
            ["case"] = p.Case switch { 1 => "I", 2 => "II", _ => "III" },
            ["brc"] = CarrierState.Mag(p.Ship, p.Ship.Hdg),
            ["fb"] = CarrierState.Mag(p.Ship, fb),
            ["radial"] = CarrierState.Mag(p.Ship, Nav.Normalize(fb + 180)),
            ["angels"] = group.Angels.ToString(),
            ["dme"] = group.Dme?.ToString(),
            ["push"] = group.PushTime is { } t ? Clock(t, theatreId) : null,
            // DCS has one sea-level pressure: any airfield's QNH is the ship's.
            ["altimeter"] = store.Weather?.Airfields.FirstOrDefault() is { } wx ? (wx.QnhHpa * 0.0295300).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : null,
            ["tacan"] = p.Info.Tacan,
            ["icls"] = p.Info.Icls?.ToString(),
            ["tower"] = p.Info.Radio?.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture),
        };
    }

    public static string Clock(double absSeconds, string theatreId)
    {
        var (time, zulu) = AtisText.Clock(absSeconds, theatreId);
        return $"{time:hh\\:mm}{(zulu ? "Z" : "L")}";
    }
}
