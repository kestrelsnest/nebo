# Event tab — handoff (2026-11-28, updated after file polish / kneeboards / GCI packages)

Read with `docs/EVENT-PLAN.md` (the decisions and the four phases). This file says where the work
stands, how it is built, and what to do next, step by step.

## 1. State

Released in **0.19.0** (2026-11-28, client and server together; the server's `cls` for military
symbols is server 0.19.0). Later work: no git until the user says so.

The user's client has the zones / packages / undo build. The later batch (file polish, kneeboard
viewer, GCI package picks, Route switch) is built in `client\Nebo.Client\bin\Release` only; restart
via `build.ps1` on the user's word. 404 core tests pass. Offline snapshot `eventgci:<miz>` covers it.

### Done and working (user has the build)

| Area | What |
|---|---|
| Tab | DTC tab shows as **Event** (preset id stays `"DTC"` for saved layouts); Event + DTC panels docked |
| Import | Open `.miz`: theatre, date, start, every group (all sides, plane/helicopter/vehicle/ship/static), routes, trigger zones, kneeboard entry list |
| Offline map | Event map draws the **mission's** theatre + terrain from the cache, whatever the server runs or with none (`MapSurface.Ground`, `MapFrame.Theatre/Terrain`). A theatre is cached once a server sent it (`cache\theatres\<id>.json`; terrain by hash in `cache\terrain`). Only Caucasus is cached on this PC so far |
| Clean map | In the Event tab, no live layers: Foothold zones, targets, airfields, tracks, SRS coverage, areas are hidden with their checkboxes |
| Lists | Per side: FLIGHTS, SAM / AAA, GROUND, SHIPS, STATICS, then ZONES. Fold by header (objects start folded), tick on a header = all at once, tick per group, mixed shows filled |
| Defaults | Objects (SAM, ground, ships, statics) start **unticked**; flights start ticked |
| SAM | `EventGroup.IsAirDefence` (any unit in `ThreatRanges`, shooters or SAM radars). Triangle marks, threat ring per site (coalition colour, name + NM), from the shared `ThreatRanges` table (extended: SA-5, MANPADS, ZU-23 family, KS-19, S-60, Vulcan, Gepard, Avenger, Chaparral, Linebacker, radars/CPs as `Sensors`) |
| Hidden | Unticked = not drawn at all, left out of the event file |
| Selection | Map: click = group (or zone) alone, Ctrl+click = toggle, Ctrl+drag = box (units; a flight whole), click on empty map clears. List rows select the same way. Del hides selection, Esc clears. White rings / route halo show it; selection bar in the panel with Hide / Clear |
| Event file | **Save event file…** → `.nebo-event` zip: `event.json` (format 1, camelCase, only visible units/groups/zones, packages, optional zone `color`) + kneeboard images. **Open event file…** → read-only plan (no ticks, no Save). Event toggle on live maps draws whichever plan is open |
| Zones (2026-11-28 later) | **New circle zone** (press = centre, drag = edge, a click = 5 NM) / **New polygon zone** (click corners; first corner, double-click or Enter closes; Esc cancels). A new zone is selected, named "Zone N", cursor in the Name box. Selected zones: drag inside to move (all selected); white handles = circle edge / polygon corners. Colour palette (amber, red, blue, green, white, purple; `ZoneColors`), saved as optional `color` (amber = left out; older NEBO ignores it). Del / "Hide / delete": drawn zones deleted, mission zones hidden. List: drawn zones first, "· drawn", name in zone colour |
| Packages | Selection bar "Package None/P1–P4" for selected flights; right-click a flight row = same menu (all selected flights when the row is one of them) |
| File polish (later batch) | **Save** writes the last file without asking, **Save as…** asks; last folder kept (`AppSettings.EventFolder`). "● " before the title while changed; Open mission / Open event / Close ask Yes/No/Cancel. `event.json` gets optional `savedAt` (UTC) and `author` (connection callsign, else the last server profile's callsign); read-only info line: "event file from X, saved <local time>" |
| Kneeboards (later batch) | Folded KNEEBOARDS section, pages by folder (All aircraft / type / unit); a click opens `KneeboardWindow` (one reused window: ◀ ▶ / ← → PgUp PgDn Space, wheel zoom, drag pan, Fit / 0, Esc). Bytes via `EventSession.KneeboardPage` (.miz or event file) |
| GCI packages (later batch) | Every flight row has a package picker (No package / P1–P6 in package colours; several selected → all). Mission maker: undoable, saved in the file. Event file (read-only): kept in NEBO settings per file (`AppSettings.EventPackages[full path lowercase][group id]`), the file is never changed; the maker's packages are the starting point. The old right-click menu is gone |
| Live maps (later batch) | Event filter on a live map: only when the event's theatre is the server's. Zones, SAM rings and objects always; a flight's route only when it is in a package whose **Route ●/○** switch (Packages panel card, shown when the open event has flights in that package; `Package.ShowRoute`, kept in settings) is on. Routes drawn in the package colour |
| Undo | `EventSnapshot` (Core) = unit ticks, packages, zones (same objects; geometry, name, colour, tick). `EventSession.Edit(change)` / `Snapshot()` before every edit (ticks, hide, packages, zone add/colour, first move of a drag, first keystroke of a name round). Ctrl+Z (Event tab, not in a text box) + Undo button; depth 50; cleared on open/close |

### Not done

- Per-unit ticks in the list (unit-level hiding works through the map box + Del only).
- DTC export per package (phase 4).
- Open a `.nebo-event` by double-click / drag onto the window / command line (optional).
- Full MANUAL "Event tab" chapter (CHANGELOG has the GCI-side lines).
- The live-map filter's tooltip does not yet say when the event is on another theatre (it just draws nothing).

## 2. Next steps, in order

Each step: build (`dotnet build client/Nebo.Client/Nebo.Client.csproj -c Release`), core tests,
offline snapshot (section 4), then ask the user before restarting their client (`build.ps1`).

### 2.1–2.3 Zones, packages, undo — DONE 2026-11-28 (not yet used by the user; offline snapshot `eventedit:<miz>`)
Left open from 2.2: a PACKAGES section at the top of the list (package → flights) — ask the user.

### 2.1 Zones (phase 2) — original notes
- **Model**: `EventZone` already has Name/X/Z/Radius/Verts/FromMission/Visible. Add nothing but a
  `Color`? — ask the user; default stays amber.
- **Create**: Event panel button "New zone ▾" → *Circle* (press on map = centre, drag = radius) or
  *Polygon* (click corners, click first corner or double-click to close — copy the pattern from
  `MapPanel` area drawing, `_areas.Drawing`, `FinishAreaAsync`). Esc cancels.
- **Name**: new zone opens an inline name box in its list row (TextBox, Enter commits). Double-click
  a zone row or its label on the map renames.
- **Move**: drag a selected zone (press inside it with no Ctrl) moves it; polygon moves all vertices.
  Use the `_dtcDrag` pattern (start point in DCS metres via `MapXz`, but with the **event's**
  theatre: add `EventXz(Point)` using `EventSession.Theatre`, not the store's).
- **Resize / reshape**: circle edge handle; polygon vertex handles when one zone is selected.
- **Delete**: Del on a selected zone made by the mission maker deletes it; a mission zone is hidden
  (keeps parity with "the mission is the source").
- Hit tests already exist (`EventSk.HitTest` / `InBox` return zones).

### 2.2 Packages 1–4
- Selection bar gets "Package ▾" (None, 1–4) for selected flights; list row context menu the same.
- Colours from `PackageColors` (already used by `EventSk.InkOf` and the list).
- A flight's package shows as `P2` tag on map and list (done in drawing).
- Optional: a PACKAGES section at the top of the list (package → flights) — ask the user.

### 2.3 Undo
- `EventSession` keeps a stack of snapshots of the editable state only: per unit `Visible`, per
  group `Package`, zones list (clone). Push before each edit (`Edited()` callers, Hide, zone ops).
  Ctrl+Z in the Event tab (window `PreviewKeyDown`, same guard as `EventKey`), plus an Undo button in
  the panel. Cap ~50. Cleared on open/close.

### 2.4 Per-unit rows
- A group row gets a fold arrow when it has >1 unit; unit rows with their own tick (type, name).

### 2.5 Event file polish (phase 3) — DONE 2026-11-28 except open by double-click/drag
- Remember the last folder; "Save" overwrites the last file without a dialog, "Save as…" asks.
- Unsaved-changes dot in the title; ask on Close / Open when changed.
- Open a `.nebo-event` by double-click / drag onto the window / command line (optional).
- Show "event file from <name>, saved <date>" — add `savedAt` and `author` (callsign from settings,
  never the e-mail) to `event.json`, still format 1 (new optional fields).

### 2.6 Live-map toggle — DONE 2026-11-28 (theatre check; routes per package Route switch)
- `EventSk.Draw` when `!InEventTab`: draw only when `EventSession.Theatre` is the store's theatre
  (same object), else nothing (and the toggle's tooltip says the event is on another theatre).

### 2.7 DTC export (phase 4)
- Per package (or per flight): build a `Nebo.Client.Core.Dtc.DtcPlan` from the flight's route
  (`PlanNavPoint` per waypoint: X = DCS x, Y = DCS z — check the axis convention in `DtcPlan`), the
  event's visible zones as `PlanLine` (closed) and SAM rings as `PlanThreat` (radius from
  `ThreatRanges`). Then `DtcPlan.ApplyTo(cartridge, latLon, ground)` for each type the package flies
  (F/A-18C, F-16C, F-14B(U); others: skip with a note).
- Open the result in the existing DTC editor (`DtcSession.Open` / its in-memory equivalent) to
  fine-tune; save `.dtc` or push with `dtc_push` as today.
- Ground heights: `EventSession.Terrain` + `LineOfSight.HeightAt`.

### 2.8 Kneeboard viewer (phase 4) — DONE 2026-11-28 (a window, not a pane)
- Panel section KNEEBOARDS: list `plan.Kneeboards` grouped by folder (`KNEEBOARD/IMAGES`, per type,
  per unit). Click opens an image viewer pane (zoom/pan, next/prev). Bytes:
  `MissionFile.ReadEntry` for a .miz, `EventFile.ReadPage` for an event file.

### 2.9 Docs
- MANUAL: "Event tab" chapter (mission maker flow, ATC/GCI flow, keys, offline map needs one
  connection per theatre). CHANGELOG Unreleased: Event tab, offline theatre cache, SAM rings table
  extension.

## 3. Code map

| File | Role |
|---|---|
| `Nebo.Client.Core/Event/LuaTable.cs` | Lua table reader (ported from KneeboardGen) |
| `Nebo.Client.Core/Event/MissionFile.cs` | `.miz` reader: groups, units, waypoints, zones, kneeboards, `ReadEntry` |
| `Nebo.Client.Core/Event/EventPlan.cs` | Model: `EventPlan`, `EventGroup` (`IsFlight`, `IsAirDefence`, `Package`), `EventUnit.Visible`, `EventZone`; `FromMission` (objects start hidden) |
| `Nebo.Client.Core/Event/EventFile.cs` | `.nebo-event` save/load, `ReadPage` |
| `Nebo.Client.Core/Theatre.cs` | `TerrainCache.LatestFor(theatre)` (offline terrain by theatre id) |
| `Nebo.Client.Core/ThreatRanges.cs` | Ring table + `Sensors`, `IsAirDefence` (shared with live maps) |
| `Nebo.Client/Event/TheatreCache.cs` | Theatre JSON per id, saved on every theatre message |
| `Nebo.Client/Event/EventSession.cs` | Singleton: plan, `Editable`, selection, hide, open/save, own cached theatre/terrain, `Ground`, `Bounds`, `TheatreProblem` |
| `Nebo.Client/Map/Gpu/EventSk.cs` | Map layer: zones, rings, objects, flights, selection, box; `HitTest`, `InBox` |
| `Nebo.Client/Map/Gpu/MapSurface.cs` | `MapFrame` carries Theatre/Terrain; `MapSurface.Ground` override |
| `Nebo.Client/Panels/EventPanel.cs` | Panel: buttons, info, selection bar, folding sections |
| `Nebo.Client/Panels/MapPanel.xaml.cs` | Event-tab wiring: `ApplyDtcFilter` (live layers off), `_eventBoxFrom` box, click select, `EventKey` (zone tool keys, Ctrl+Z, Del, Esc), `EventZoneMouseDown` / `ZoneDragTo` / `FinishZoneCircle` / `FinishZonePolygon`, `EventXz` (event theatre), `EventGroundChanged`, `FitEvent`, `GroundTheatre` |
| `Nebo.Client/Dev/DebugSnapshot.cs` | `event:<miz>` snapshot mode (shows all objects for the picture); `eventedit:<miz>` (packages, drawn circle + green polygon, hide + undo, half-drawn polygon, zoomed on them; numbers in status.txt) |
| `Nebo.Client.Core.Tests/EventTests.cs` | miz reading, SAM classification, event file round trip, offline terrain lookup |

## 4. Testing without touching the user's client

```powershell
$exe = (Get-ChildItem D:\Claude\NEBO\client\Nebo.Client\bin\Release -Recurse -Filter Nebo.Client.exe)[0].FullName
$env:NEBO_HOME = "D:\Claude\NEBO-Workbench\home-event"
$miz = "C:\Users\valer\Saved Games\DCS\Missions\retribution_nextturn.miz"   # Caucasus, SAMs, 141 zones
Start-Process $exe -ArgumentList @("--snapshot","D:\Claude\NEBO-Workbench\snap-sam","127.0.0.1","1","x","16","`"event:$miz`"")
```
Port 1 = no server (offline path). The snapshot window takes real mouse input while it is open
(one run got a polygon from real clicks), and a zone draft follows the real pointer. Output: `main.png`, `status.txt` (line `event: … theatre ok`).
Other missions: `Two Carriers Landing.miz` (Caucasus, carriers), `DCB-bekaa-trench*.miz` (Syria — no
cached theatre yet: shows the "connect once" note). Each snapshot adds an Event workspace tab in the
`home-event` profile; harmless.

## 5. Rules that apply here

- Weight first; Think → Plan → Options → Explain → Deploy; real choices go to the user.
- No git (commit/push) until asked. Never print controller passwords or secrets.
- Restart the user's client only via `build.ps1` and only on their word; never while they work in it.
- No AI flight tests; snapshots never send SRS commands; dev hook only on the test server.
- Keep line endings / BOMs (mixed in this repo: some files LF, some CRLF — check before editing);
  write edit scripts with the Write tool (bash heredocs break on quotes).
