using System.IO.Compression;
using System.Text;
using Nebo.Client.Core.Event;

namespace Nebo.Client.Core.Tests;

public class EventTests
{
    private const string Mission = """
        mission =
        {
            ["theatre"] = "Caucasus",
            ["start_time"] = 28800,
            ["date"] = { ["Year"] = 2024, ["Month"] = 6, ["Day"] = 1 },
            ["triggers"] = { ["zones"] = {
                [1] = { ["zoneId"] = 1, ["name"] = "TGT Alpha", ["type"] = 0, ["x"] = 100, ["y"] = 200, ["radius"] = 500 },
                [2] = { ["zoneId"] = 2, ["name"] = "Box", ["type"] = 2, ["x"] = 0, ["y"] = 0, ["radius"] = 0,
                        ["verticies"] = { [1] = { ["x"] = 0, ["y"] = 0 }, [2] = { ["x"] = 10, ["y"] = 0 }, [3] = { ["x"] = 10, ["y"] = 10 } } },
            } },
            ["coalition"] = {
                ["blue"] = { ["country"] = { [1] = { ["name"] = "USA",
                    ["plane"] = { ["group"] = { [1] = {
                        ["groupId"] = 7, ["name"] = "DictKey_GroupName_7", ["task"] = "CAS", ["frequency"] = 251, ["modulation"] = 0,
                        ["route"] = { ["points"] = {
                            [1] = { ["x"] = 1000, ["y"] = 2000, ["alt"] = 3000, ["type"] = "TakeOffParking", ["name"] = "" },
                            [2] = { ["x"] = 5000, ["y"] = 6000, ["alt"] = 6000, ["type"] = "Turning Point", ["name"] = "IP" },
                        } },
                        ["units"] = {
                            [1] = { ["unitId"] = 11, ["name"] = "Enfield 1-1", ["type"] = "FA-18C_hornet", ["skill"] = "Client",
                                    ["callsign"] = { [1] = 1, [2] = 1, [3] = 1, ["name"] = "Enfield11" }, ["x"] = 1000, ["y"] = 2000,
                                    ["Radio"] = { [1] = { ["channels"] = { [1] = 305, [2] = 264.5 } } } },
                            [2] = { ["unitId"] = 12, ["name"] = "Enfield 1-2", ["type"] = "FA-18C_hornet", ["skill"] = "High",
                                    ["callsign"] = { [1] = 1, [2] = 1, [3] = 2, ["name"] = "Enfield12" }, ["x"] = 1010, ["y"] = 2010 },
                        },
                    } } },
                } } },
                ["red"] = { ["country"] = { [1] = { ["name"] = "Russia",
                    ["vehicle"] = { ["group"] = { [1] = {
                        ["groupId"] = 20, ["name"] = "SA-11 site",
                        ["units"] = { [1] = { ["unitId"] = 30, ["name"] = "SA-11 ln", ["type"] = "SA-11 Buk LN 9A310M1", ["skill"] = "Excellent", ["x"] = 9000, ["y"] = 9000 } },
                    } } },
                } } },
            },
        }
        """;

    private static string MakeMiz()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nebo-event-test-{Guid.NewGuid():N}.miz");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        void Put(string name, string text)
        {
            using var w = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
            w.Write(text);
        }
        Put("mission", Mission);
        Put("l10n/DEFAULT/dictionary", "dictionary = { [\"DictKey_GroupName_7\"] = \"Enfield\" }");
        Put("KNEEBOARD/IMAGES/brief.png", "png");
        return path;
    }

    [Fact]
    public void Mission_file_reads_groups_routes_zones_and_kneeboards()
    {
        var path = MakeMiz();
        try
        {
            var m = MissionFile.Load(path);
            Assert.Equal("Caucasus", m.Theatre);
            Assert.Equal(new DateOnly(2024, 6, 1), m.Date);
            Assert.Equal(2, m.Groups.Count);
            var flight = m.Groups.Single(g => g.Category == "plane");
            Assert.Equal("Enfield", flight.Name);              // from the dictionary
            Assert.Equal("Enfield 1", flight.Callsign);
            Assert.True(flight.HasPlayers);
            Assert.Equal(["", "IP"], flight.Waypoints.Select(w => w.Name));
            Assert.Equal((5000.0, 6000.0), (flight.Waypoints[1].X, flight.Waypoints[1].Z));
            Assert.Equal([305.0, 264.5], flight.Lead.Presets.Select(p => p.Mhz));
            Assert.Equal(2, m.Zones.Count);
            Assert.Null(m.Zones[0].Verts);
            Assert.Equal(3, m.Zones[1].Verts!.Count);
            Assert.Equal(["KNEEBOARD/IMAGES/brief.png"], m.Kneeboards);

            var plan = EventPlan.FromMission(m);
            Assert.Equal("08:00", plan.StartText);
            var e = plan.Groups.Single(g => g.IsFlight);
            Assert.Equal("251.000 AM", e.FrequencyText);
            Assert.Equal("FA-18C_hornet ×2", e.Types);
            e.Units[0].Visible = e.Units[1].Visible = false;
            Assert.False(e.Visible);
            Assert.All(plan.Zones, z => Assert.True(z.FromMission));
            var sam = plan.Groups.Single(g => !g.IsFlight);
            Assert.True(sam.IsAirDefence);                            // SA-11 launcher: a SAM site
            Assert.False(sam.Visible);                                // objects start left out
            Assert.False(e.IsAirDefence);
            Assert.True(ThreatRanges.IsAirDefence("p-19 s-125 sr"));   // a radar alone counts too
            Assert.Null(ThreatRanges.MetersFor("p-19 s-125 sr"));      // but has no ring
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Event_file_keeps_only_what_is_visible()
    {
        var miz = MakeMiz();
        var file = Path.ChangeExtension(miz, EventFile.Extension);
        try
        {
            var plan = EventPlan.FromMission(MissionFile.Load(miz));
            plan.Groups.Single(g => !g.IsFlight).Units[0].Visible = false;  // the SAM site: hidden
            var flight = plan.Groups.Single(g => g.IsFlight);
            flight.Units[1].Visible = false;                                   // the wingman only
            flight.Package = 2;
            plan.Zones[0].Visible = false;
            plan.Zones[1].Color = "green";
            plan.Zones.Add(new EventZone { Name = "CAP", X = 1000, Z = 2000, Radius = 9260 });  // drawn by the mission maker
            EventFile.Save(plan, file, page => MissionFile.ReadEntry(miz, page), "Overlord 1");

            var back = EventFile.Load(file);
            Assert.Equal("Overlord 1", back.Author);
            Assert.True(back.SavedAt is { Kind: DateTimeKind.Utc } at && (DateTime.UtcNow - at).TotalMinutes < 5);
            Assert.Null(back.MissionPath);
            Assert.Equal(file, back.EventPath);
            Assert.Equal(("Caucasus", new DateOnly(2024, 6, 1), "08:00"), (back.Theatre, back.Date, back.StartText));
            var f = Assert.Single(back.Groups);
            Assert.Equal(("Enfield 1", 2, 1, "251.000 AM"), (f.Callsign, f.Package, f.Units.Count, f.FrequencyText));
            Assert.Equal(["", "IP"], f.Route.Select(r => r.Name));
            Assert.Equal(2, back.Zones.Count);
            Assert.Equal((3, "green"), (back.Zones[0].Verts!.Count, back.Zones[0].Color));
            Assert.Equal(("CAP", 9260.0, "amber"), (back.Zones[1].Name, back.Zones[1].Radius, back.Zones[1].Color));
            Assert.Equal(["KNEEBOARD/IMAGES/brief.png"], back.Kneeboards);
            Assert.Equal("png", Encoding.UTF8.GetString(EventFile.ReadPage(file, back.Kneeboards[0])!));
        }
        finally
        {
            File.Delete(miz);
            if (File.Exists(file)) File.Delete(file);
        }
    }

    [Fact]
    public void Undo_snapshot_puts_ticks_packages_and_zones_back()
    {
        var miz = MakeMiz();
        try
        {
            var plan = EventPlan.FromMission(MissionFile.Load(miz));
            var flight = plan.Groups.Single(g => g.IsFlight);
            var polygon = plan.Zones[1];
            var corner = polygon.Verts![0];
            var before = new EventSnapshot(plan);

            flight.Units[0].Visible = false;
            flight.Package = 3;
            polygon.MoveBy(100, -50);
            polygon.Name = "Moved";
            polygon.Color = "red";
            plan.Zones.RemoveAt(0);
            plan.Zones.Add(new EventZone { Name = "New", Radius = 1 });

            before.Restore(plan);
            Assert.True(flight.Units[0].Visible);
            Assert.Equal(0, flight.Package);
            Assert.Equal(2, plan.Zones.Count);
            Assert.Same(polygon, plan.Zones[1]);
            Assert.Equal((corner, "amber"), (polygon.Verts![0], polygon.Color));
            Assert.NotEqual("Moved", polygon.Name);
        }
        finally { File.Delete(miz); }
    }

    [Fact]
    public void Zone_colours_fall_back_to_amber()
    {
        Assert.Equal("green", ZoneColors.Normal("Green"));
        Assert.Equal("amber", ZoneColors.Normal("pink"));
        Assert.Equal("amber", ZoneColors.Normal(null));
        Assert.Equal(((byte)0xFF, (byte)0x5A, (byte)0x4F), ZoneColors.Rgb("red"));
    }

    [Fact]
    public void A_file_that_is_no_event_says_so()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nebo-not-event-{Guid.NewGuid():N}{EventFile.Extension}");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create)) zip.CreateEntry("readme.txt");
        try { Assert.Contains("not a NEBO event file", Assert.Throws<InvalidDataException>(() => EventFile.Load(path)).Message); }
        finally { File.Delete(path); }
    }

    [Fact]
    public void A_file_that_is_no_mission_says_so()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nebo-event-test-{Guid.NewGuid():N}.miz");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create)) zip.CreateEntry("readme.txt");
        try { Assert.Contains("not a DCS mission", Assert.Throws<InvalidDataException>(() => MissionFile.Load(path)).Message); }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Offline_terrain_is_found_by_theatre()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nebo-terrain-" + Guid.NewGuid().ToString("N"));
        try
        {
            var cache = new TerrainCache(dir);
            var raw = new byte[2 * 2 * 3];
            TerrainMessage Grid(string id, string hash) => new(id, 0, 0, 500, 2, 2, null, null, "xpress_huff", hash, raw.Length, Convert.ToBase64String(Xpress.Compress(raw)));
            cache.Save(Grid("Syria", "6723901e57250429"));
            cache.Save(Grid("Caucasus", "0c9a258823167dfe"));
            Assert.Equal("0c9a258823167dfe", cache.LatestFor("caucasus"));
            Assert.Equal("6723901e57250429", cache.LatestFor("Syria"));
            Assert.Null(cache.LatestFor("Cauc"));
            Assert.Equal("Caucasus", cache.Load(cache.LatestFor("Caucasus")!)!.Decode().Id);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
