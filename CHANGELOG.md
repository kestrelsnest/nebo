# Changelog

NEBO ATC/GCI by Kestrel's Nest Community, formerly Overseer and Eagle's Nest (code name DCB).
Newest first. Dates are commit dates. "DLL" is the server module (`nebo.dll`, before 0.16.0
`dcb.dll`), whose version goes up together with the protocol.

## 0.19.0 — 2026-11-28
**Event tab (was the DTC tab): a mission trimmed into an event map for ATC/GCI**
- **Open mission** reads a `.miz`: theatre, date and start, every group of every side with its
  routes, trigger zones and kneeboard pages. The Event map draws the mission's own theatre from
  NEBO's cache, offline or whatever the server runs (a theatre is cached once a server sent it).
- The Event map is clean: no live layers. Lists per side: flights, SAM / AAA, ground, ships,
  statics and zones, folding; a tick per group or a whole section. Objects start unticked,
  flights ticked. SAM and AAA sites get their threat ring (the threat-range table now also knows
  SA-5, MANPADS, the ZU-23 family, KS-19, S-60, Vulcan, Gepard, Avenger, Chaparral, Linebacker
  and SAM radars).
- Select on the map or in the lists (click, Ctrl+click, Ctrl+drag box); Del hides. Draw zones of
  your own (circle or polygon), move and reshape them, six colours. Put flights into packages.
  Ctrl+Z undoes.
- **Save** makes a `.nebo-event` file with only what is ticked; the event's controllers open it
  read-only. The Event filter on live maps draws the open event.

**Event tab: event file polish, kneeboard viewer, packages for the event's controllers**
- **Save** writes the event file again without asking, **Save as…** asks for a name; the last
  folder is remembered. A "●" before the title marks unsaved changes; opening another mission or
  event, or closing, asks to save first.
- The event file keeps who saved it (callsign) and when; the controller sees "event file from X,
  saved <date>".
- **Kneeboards**: the mission's kneeboard pages by folder; a click opens a viewer (previous /
  next with ◀ ▶ or the arrow keys, wheel zoom, drag to pan, Fit, Esc closes).
- Every flight row has a package picker (P1–P6 in the package colours). A controller can put the
  flights of an event file they received into their own packages; the picks are kept per file in
  NEBO, the file is not changed, and the mission maker's packages are where it starts.
- Live maps with the Event filter: zones, SAM rings and objects always; a flight's route only
  when it is in a package whose **Route ●** switch (Packages panel) is on, in the package colour.
  Nothing is drawn when the event is on another theatre than the server's.

**SRS tab: you pick what each channel is for; six packages with their own colours**
- No channel is fixed to a job any more. Each channel in the SRS tab has a picker: Free, ATC or
  one package (P1–P6). Picking up a pilot and the ATC tab's tower button use the ATC channels
  (none picked: NEBO says so and tunes nothing). A package has one channel at most: giving it
  another moves it; a channel leaving a package keeps the package's frequency.
- FM-only radios (SRS's "VHF FM", 30–76 MHz; CH3 and CH8 in SRS's default list) are tagged FM,
  read from the SRS app (or its installed awacs-radios.json); they cannot be ATC (towers are AM).
  The old "guard on CH8" label is gone: CH8 is an FM radio in SRS's own list.
- Every channel starts free on the first start of this version (frequencies stay); assign ATC
  and packages once in the SRS tab.
- Six packages instead of four. Each package's colour is picked from a palette of 12 in the
  Packages panel and kept; on every map a package's colour wins over the colour of the
  controller who has the pilot (a handoff still blinks white).
- Stream Deck channel keys: role badge ATC, P1–P6 or FM.
- The Event tab's packages go up to P6 too.

**Carrier view: stack by group and comms checklist**
- The carrier view draws only inbound aircraft (those in the carrier's runway queue); helicopters
  and others nearby no longer clutter it. The beacons block is gone (the line above the tabs has
  them) and the deck fits one header line, so the plan is wider.
- The marshal stack is a panel beside the plan, one entry per package or DCS group, each with
  one slot (angels, DME, push time).
- Packages panel: **Inbound ▸** puts a whole package into the stack of the carrier the ATC tab
  shows.
- Each group has the case's standard calls filled in, a tick per call and Complete. The calls
  are in `carrier-calls.txt` (Edit calls…), editable.
- Aircraft on the carrier view have short speed vectors and their speed in the label; aircraft
  within 150 m of one another share one label block.
- The LSO view and the pass log leave helicopters out (the plane guard astern was picked as the
  aircraft in the groove).

**Military symbols for ground units and ships**
- Ground units and ships are drawn as MIL-STD-2525 / APP-6 unit symbols, frame only: the frame
  gives identity (hostile diamond, friendly rectangle or circle at sea, unknown quatrefoil,
  submarines the lower half), the icon the class: long, medium and short range SAM, AAA, MANPADS,
  EWR, tank, IFV/APC, artillery, rocket artillery, SSM, infantry, logistics; carrier, cruiser,
  destroyer, frigate, patrol, amphibious, cargo, submarine. Air tracks are unchanged.
- The class comes from the server (0.19.0, `cls` from the units' DCS attributes): own units
  always, enemy contacts once identified. Older servers: empty frames.
- Symbol geometry ported from milsymbol (MIT). Size: `symbols.mil.scale` in the map style.

## 0.18.0 — 2026-11-16
**The server part leaves this repository**
- The DCS server part (`nebo.dll`, the hook and scripts) is now separate and private, under its
  own licence, handed to server admins by Kestrel's Nest with its own setup
  (`NEBO-Server-Setup-<version>.exe`). This repository keeps the controller app, the pilot hook
  and the Stream Deck plugin under the GPL. Versions up to 0.17.3 stay GPL with their server part.
- `NEBO-Setup` no longer has a DCS server hook part. Updating over a 0.16-0.17 install leaves an
  installed server hook in place and stops tracking it, so uninstalling the app never removes it.

**Training missions**
- Target zones from the EventTargets script (missions prepared with the Kneeboard Generator):
  each flight's zones on the map in the flight's colour, with order, flight and destroyed/needed
  under each, and every target as a dot (damaged amber, destroyed crossed out). A **Targets** box
  on the map toolbar appears on these missions only.
- *Window → Targets*: the Targets panel (a tab beside Engagements) lists the zones by flight in
  task order with progress, and the picked zone's targets with their state and destroy time.
- Server: the hook reads the script's state every 5 s (every 30 s while a mission has none) and
  sends each side only the zones it attacks and may see (the zone's *reveal*: known, hidden until
  done, off). New `targets` message; no DLL change (hook, `Scripts\targets.lua` and client).

## 0.17.3 — 2026-11-12
**Fixed**
- New controllers waited up to two minutes for anything to show: the server sent the terrain
  grid (about 26 MB for Caucasus, 34 MB for Persian Gulf) uncompressed and before the map, the
  aircraft and command answers. It now goes compressed (about a tenth: Caucasus 26 MB to 2.7 MB)
  and after the first picture, so the map and aircraft show at once and the terrain fills in.
- The client keeps the grids it got (`%LocalAppData%\NEBO\cache\terrain`, last 8) and tells the
  server at login: reconnecting, or a restart of the client, downloads no terrain at all.
- Needs DLL 0.17.3 on the server and a 0.17.3 client for the compression and the cache; an
  older client on a 0.17.3 server still gets the terrain after the picture, uncompressed.
- The ATC tab's airport diagram (and the approach and carrier views) made every map drop to
  about half its frame rate while shown, with stalls of up to a quarter second: WPF redrew the
  whole diagram, pavement mesh included, on every frame and on every picture. The airfield is
  now kept as a picture, redrawn only when you zoom, pan or pick another field, and the traffic
  is drawn on its own layer above it.

**Controllers**
- Take-off: the message has **Hand off ▾** back next to **Keep**, and closes by itself after a
  20-second countdown shown on it, changing nothing (opening Hand off stops the countdown).
- Controller colours are cool colours only (cyan, teal, mint, purple, lavender, periwinkle,
  white): no red, orange, yellow or pink, which read as hostile or unknown on the map. A saved
  colour that is gone falls back to cyan.

## 0.17.2 — 2026-11-12
**Client**
- A **client log**, `%LocalAppData%\NEBO\nebo.log` (the session before: `nebo-previous.log`):
  start and exit, every connection status, the first message of each kind from the server,
  whether your DCS install has the server's terrain (the DCS Map and the Scope map's rivers and
  roads need it), failed commands, render errors and crashes with their stack. Never passwords
  or the text of messages. Send it along when something is wrong.

## 0.17.1 — 2026-11-12
**Fixed**
- Foothold zones never showed when Foothold started after NEBO's first look, for example on a
  server paused until the first player joins, or a mission loading Foothold from disk a few
  seconds in: NEBO gave up after one check. It now checks every 30 s until Foothold is there
  (server: `Scripts\Hooks\NEBO-hook.lua`).

## 0.17.0 — 2026-11-12
**Controllers and pilots**
- A **callsign** in the Connect dialog (required, per server). On a 0.17 server the side's
  pilots see "NEBO: Overlord (GCI) on station, 251.000" when a controller logs in and "off
  station" when they leave (`announce_controllers` in NEBO.lua).
- **Messages** in the bottom-right corner of every map, like a messenger: controllers on and off
  station (with a sound), new pilots, handoffs, take-offs, results; buttons on the ones that need
  you (Take, Accept / Decline, Hand off / Keep).
  - **Take** a new pilot: an ATC channel (CH4–CH6) goes to his tower, you transmit there, and
    he gets an on-screen text with your callsign and the frequency.
  - After take-off: **Keep** (back to your channel, he is told to contact you there).
  - **Hand off** a pilot or a whole package to another controller, who accepts or declines;
    the pilot blinks on the maps until they answer.
- **Objects**: who has each player (**Ctl**, in that controller's colour) and his flight
  (airfield, took off from, landed at); right-click for Take, Hand off, Release (maps too).
- A **colour** per controller (Connect dialog): their pilots are drawn in it on every
  controller's map.
- **Areas of operations**: each controller draws up to 10 on the map (Area button, at the front
  of the filter row); every controller of the side sees them. A new pilot in one of your areas
  alerts you first. Right-click inside one to remove it, or to show it to your side's pilots on
  their F10 map (*Show this area to pilots*).
- **Owners: all / mine / off** map button: everyone's areas and owner colours, only yours, or none.
- **Entering another controller's area**: your airborne pilot flying into it brings a one-click
  hand-off to them, once per entry.
- **Foothold missions on the map**: the missions under a zone's name on your side's F10 map, as
  badges (RWY · SEAD) or, zoomed in close, the full lines ("Bomb runway!").
- **Map frame rate** (Settings → General): draw on change (default), at full frame rate while
  the mouse is on a map, or always.
- A **slow-frame log** (`%LocalAppData%\NEBO\slow-frames.log`): slow frames, missed frames during
  a zoom, and wheel notches or drags that reach the screen late, with the slowest map layers.
- **Chat panel**: the server's all chat and side chat, the mission's announcements, players
  joining and leaving, and controllers' texts to pilots; send an on-screen text to your side or to
  everyone. Joins and chat that mention you or GCI/ATC show in the tray.

**Tables**
- Every table: resize columns by dragging a header's edge (the dark theme's headers had lost
  their grips), move them by dragging a header, hide and show them from a right-click on a
  header. Each table remembers its columns.
- SRS channel plan: CH4–CH6 are ATC channels (were CH6 only); CH1–3 free.

**Fixed**
- Zooming stopped, then jumped: during a smooth zoom the map asked for frames ahead of the
  mouse, so wheel notches reached NEBO up to a second late and all at once. Frames now wait for
  input, and the map draws up to the screen's refresh rate (was about 80 fps).
- Rivers and roads on the Scope and DCS Map base maps are joined into long lines and simplified
  for the zoom level, still smooth (GPU time per frame from 14–30 ms to about 2–3 ms); the
  simplified lines are built in the background when a map opens, so the first zoom no longer
  stalls. The GPU cache is larger.
- Foothold's zone labels showed as F10 mark pins around the zones: they sit exactly on the zone
  edge, which the filter missed.
- Areas drawn on the F10 map by scripts (and controllers' areas for pilots) no longer show as
  mark pins; the server leaves them out of the marks too.

**Server (DLL 0.17)**
- New commands `controller_info` (with `color`), `area_set` (with `f10`), `claim`, `release`,
  `handoff`, `handoff_answer`, `message_side`; new coalition messages `controllers`, `flights`
  and `chat` (docs/PROTOCOL.md). Older clients ignore them.
- The hook reads players' chat and the mission's on-screen texts for a side or all, and draws
  areas flagged for pilots on their F10 map. `relay_chat = false` in NEBO.lua keeps chat out.

## 0.16.0 — 2026-11-11 · NEBO
**One setup**
- `NEBO-Setup-0.16.0.exe` installs every part for the Windows user: controller app, Stream Deck
  plugin, pilot hook, DCS server hook. It finds the DCS Saved Games folders, replaces Overseer /
  Eagle's Nest / DCB files, keeps the pilots' server lists, and for a server asks the port
  (optionally opened in the firewall) and five settings with pictures of the difference
  (enemy ground units, identification, radar scan, flying controllers, data cartridges),
  written to `NEBO.lua` line by line. Running it again updates; uninstalling removes only what
  it copied. Silent install for admins (INSTALL.txt). Not code-signed yet.
- The client tells you when a new version is out (asks GitHub once a day; *Settings → General
  → Updates*) and downloads and runs its setup on a click.
- The zips stay for copying by hand.

**Fixed**
- The DTC tab's "Fill from mission" and threats "From picture" had no data since 0.14.0: the
  server sent the coalition's live DTC data under another message type. Fixed on the server, so
  0.14 and 0.15 clients get it too.

**Name**
- Renamed from Overseer to **NEBO ATC/GCI by Kestrel's Nest Community** ("nebo" is "sky" in
  Ukrainian), everywhere, including the installed files:
  - server: hook `NEBO-hook.lua`, `Mods\Services\NEBO\bin\nebo.dll`, settings `Config\NEBO.lua`,
    data folder `NEBO\`;
  - client `Nebo.Client.exe`, settings in `%AppData%\NEBO` and caches/maps in `%LocalAppData%\NEBO`;
  - pilot hook `NEBO-DTC.lua`, export script `NEBO-Export.lua`, cartridges `NEBO_<jet>.dtc`;
  - Stream Deck plugin `com.kestrelsnest.nebo`, profile `NEBO.streamDeckProfile`;
  - packages `NEBO-*`.
- New logo and app icon; Help menu with the manual, Discord and About NEBO.
- **Moving over:** the server hook copies `Config\DCB.lua` to `NEBO.lua` and moves the `DCB` data
  folder on its first start, and warns in dcs.log while the old `DCB-hook.lua` is still installed
  (`server\deploy.ps1` removes it). The client moves `%AppData%\DCB` and `%LocalAppData%\DCB`
  (settings, layouts, captured maps) on its first start. Old pilot hooks keep working; the notes
  say how to replace them.
- Analytics files name the DLL version under `"nebo"` (was `"dcb"`).

**Server (DLL 0.16)**
- Camera login for the separate NEBO camera app: `camera_password` in `NEBO.lua`, a camera
  picture of both sides only while a camera is logged in, and camera focus messages
  (PROTOCOL.md, "Camera login").

## 0.15.2 — 2026-11-08
- **Launch marks:** an enemy ground unit firing at a side's unit gives that side's controllers a
  shared "SA-?" threat with an SA-8 ring. It starts about 1 km off and closes in with each launch
  from the same group, reaching the launcher at the 5th. It goes 15 minutes after the last launch.
- **Right-click the map → Select <airfield>:** the nearest airfield becomes the selected one, and
  the ATC tab and SRS list follow.
- The ATC and SRS airfield lists start with the own side's airfields only.
- **DTC map filter:** the open jet's plan, shown read-only on any map.
- **Fix:** a package member no longer turns a whole formation block its package colour.
- **Engagements:** right-click a row to remove it; the panel has a red and white striped border.

## 0.15.1 — 2026-11-03 · Overseer
**Name and licence**
- Renamed from Eagle's Nest to **Overseer by Kestrel's Nest Community**, including the installed
  files:
  - pilot hook `Overseer-DTC.lua` and export script `Overseer-Export.lua`;
  - cartridges `Overseer_<jet>.dtc` in the `Saved Games\DCS\Overseer\` folder;
  - Stream Deck plugin `com.kestrelsnest.overseer` with the Overseer page;
  - packages `Overseer-*`.
- The old pilot hook still works with Overseer servers.
- Free software under **GPL-3.0-only**, with section-7 permissions for AvalonDock (MS-PL) and for
  running with DCS World. 0.15.0 and earlier stay MIT. The server package is public.

**Server**
- Lighter: at most one heavy job per frame. Frames over 20 ms dropped from 38 to 9 (Edge of
  Levant) and from 18 to 7 (Iron Tempest).
- Idle picture rate: a side with no controller logged in gets a picture every 5 s
  (`idle_interval`). A controller who logs in gets a fresh one at once.
- DTC data costs about a third of before.
- F10 marks are rebuilt only when they change, and the LSO feed is asked once a second while no
  aircraft is near a carrier.
- A per-job timing line goes into the log every minute.

**Client**
- Map filters have four stages (off, 30 %, 60 %, 100 %): click steps through them, right click
  turns a filter on or off, and the wheel steps up or down. The Stream Deck filter keys cycle
  through the stages too.
- The DTC tables are made from the controller's own DCS install and no longer ship with the
  client. The server sends DCS's unit types at login. Nothing from Eagle Dynamics ships except
  the server's terrain height grids.
- The DTC is marked as work in progress.

## 0.15.0 — 2026-11-01
- **Pilot designations:**
  - The export script reads the F-16's TGP page (including the HAD's HTS ellipse) and the
    F/A-18C's ATFLIR coordinates.
  - The server keeps each designated HAD emitter for 10 minutes.
  - Controllers see the designations behind the TGP button.
- **Map labels:**
  - Flights in formation share one label.
  - Labels never cover symbols, vectors or other labels, and they can be dragged.
  - Short labels show the type; contacts near the mouse get full labels.
  - Players get a dot and a name plate; object tags come from the Objects list.
- **Engagements:**
  - A left click while dragging the ruler pins a BRAA line with a collision intercept.
  - The Engagements panel lists launches first, has an alert distance and sound, and markers
    1–8 with keys 1–8.
- **Settings window:** General, Keys, Alerts and SRS tabs. Also a slimmer SRS tab, the best radio
  spot for a player, and SRS status in the status bar.
- **Stream Deck:** a local link from the client and a plugin with an XL profile.

## 0.14.3 — 2026-10-29
- One pilot hook for several servers: `SERVERS = { ... }`. The hook finds the server the player
  is on and stays with it.

## 0.14.2 — 2026-10-29
- Launch alarm sound options: sound on or off, volume, 1–3 alarms per launch, and a test sound.
- Lighter Scope roads on Syria.

## 0.14.1 — 2026-10-29
- AEGIS ships (Ticonderoga, Arleigh Burke, Type 052) scan every 4 s. The A-50 and KJ-2000 are
  back in the scan table.
- **Scope base map:** terrain relief, rivers and main roads from the DCS install.
- **Landing queue:** right-click an own aircraft on the map to add it to a base's landing queue.

## 0.14.0 — 2026-10-29 · DTC
**DTC tab** (data cartridges pushed to pilots)
- Whole cartridges for the **F/A-18C, F-16C and F-14B(U)**. Defaults and limits come from DCS's
  own DTC code.
  - Hornet: waypoints, routes, NAV, COMM, GPS, SA, HARM, CMDS, RWR, TACAN.
  - Viper: steerpoints, DEST, THREAT, GEO lines, VIP/VRP, COMM, CMDS, RWR, ROE, COLR. The RWR
    and CMDS tables are compiled the way DCS does it.
  - Tomcat: flight plans 1–12, lines, points, JDAM targets with launch zones, CMDS, TIS.
- **Shared plan** ("Same points for every jet"): the route, points, lines and threats drawn for
  one jet are copied to the other two. Each jet keeps its own settings. Anything over a jet's
  limits is cut and listed.
- RWR, HARM and ROE emitters are marked friendly or hostile by the controller's side.
- **Push:** to pilots or packages by DCS player id, so dynamic slots work. Each pilot gets the
  cartridge for the jet they fly; a pilot still in the spawn dialog gets all three.
  - DLL 0.14 keeps one pushed cartridge per player and aircraft type (0.12: pilot sync; 0.13:
    pushed cartridges).
  - The pilot hook is its own package (`Pilot` zip). It polls without stalling the game.
- Fix: crash on start when the DTC tab was restored.

**GCI**
- Missiles show Mach.
- **Launch alarm:** an enemy missile at a player sounds an alarm, rings the target and shows a
  banner. Space jumps to the newest launch.

**Radar scan model**
- One plot per sweep.
- Radar phases are spread evenly.
- Aircraft radars use their own limits from DCS's sensor data.
- The F-5E-3 no longer counts as an E-3.

Also: airfield chart sheets, and Marianas terrain data in the server package.

## 0.11.0 — 2026-10-28
- **RWR picture removed** (server and client). In its place, the RWR ring: a ring around the own
  aircraft with 12/3/6/9 o'clock buttons and free azimuth lines.
- Data blocks show Mach.
- Before removal, RWR hearing ranges were reworked and full-fidelity jets made receivers.

## 0.10.0 — 2026-10-26 · Login 2
- **Login:**
  - Optional Discord role check, re-checked every 5 minutes.
  - The server password is proven, never sent.
  - The controller picks a side.
  - `DCB.lua` takes one `password`; the old per-side passwords still work.
- The connect dialog keeps a list of saved servers. Passwords are encrypted for the Windows user.
- SRS is put into External AWACS Mode automatically.
- A `DCB.lua` that fails to load is reported and never overwritten.

## 0.9.0 — 2026-10-25
- **Radar scan model** (`radar_scan`): each radar paints on its own clock, and a contact shows
  its latest plot with its age.
- **Controllers don't fly** (`allow_flying_controllers = false`).
- Detachable GCI and ATC tabs, and key and mouse bindings for every action.
- Parallel runway names (L/C/R) and terrain-aware SRS transmit coverage.

## 0.8.1 — 2026-10-24
- GCI windows lose the ATC tab and gain an SRS position list (airfields, helipads, own carriers
  and AWACS; carriers and AWACS are followed as they move).

## 0.8.0 — 2026-10-24 · Identification
- Manual identification (`identification = "manual"`) and an Identify menu.
- **NCTR** on request: JEM, HRRP, ISAR, size, rotor and raid, each with range, aspect and dwell
  rules.
- Placed threats are shared among a side's controllers.
- Caucasus maps (georeference, taxi networks, satellite textures).

## 0.7.0 — 2026-10-22 · Carriers
- Set a carrier's lights (off, auto, navigation, launch, recovery).
- Case I/II/III follows DCS (Case III after sunset). The Carrier view draws the guidance lines.

## First commit — 2026-10-22 · Eagle's Nest
- **Server:** `dcb.dll`, GameGUI hook and mission collector. They provide fog-of-war pictures,
  missiles, carriers and the LSO feed, airfields, weather, Foothold, F10 marks and analytics.
- **Client:** WPF with a GPU map (scope, DCS map, charts, satellite) and GCI and ATC workspaces.
  It also has airfield diagrams, approach, carrier and LSO views, an SRS bridge, packages, ATIS
  and threat rings.
- Finds the DCS install automatically. The server installs by copying one folder, with random
  passwords on first start.
- MIT licence, front page and operations manual.
