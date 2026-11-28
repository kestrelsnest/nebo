# Event tab (replaces the DTC tab's start screen)

Decided with the user, 2026-11-28:
- The DTC tab becomes **Event** (internal preset id stays "DTC" so saved layouts keep working).
- Anyone who has the .miz may prepare an event: the mission file is the gate. ATC/GCI only get
  the event file, so hidden units stay hidden.
- The event file is shared by hand (`.nebo-event`); no server storage, no protocol change.
- The event is a static plan: units are NOT tracked or matched with the live mission.
- The manual DTC cartridge editor stays, to fine-tune cartridges built from the mission.
- An **Event** toggle on every map draws the event's routes, zones and flight names under the
  live picture.
- Ctrl + drag on the Event map draws a box that selects every object inside it.

## Phases

Status 2026-11-28: phase 1 done; phase 2 done (selection, folding lists, zones drawn / moved /
resized with a 6-colour palette, packages 1–4, undo) except per-unit rows; phase 3 save + open
read-only done (Save / Save as and the unsaved mark still to do).

1. **Rename + import** — tab title Event; Open .miz (reader ported from KneeboardGen:
   `LuaTable`, mission groups / units / waypoints / trigger zones); the Event map draws every
   flight with its route and waypoint names, ground units, ships, statics and zones; an Event
   panel lists flights and objects. Read-only.
2. **Editing (mission maker)** — show/hide per object and per group (hidden = left out of the
   event file); click and Ctrl+drag box selection; create, name, move and delete zones (circle,
   polygon); group flights into packages 1–4; undo for the last steps.
3. **Event file** — Save `.nebo-event` (zip: `event.json` + kneeboard images): theatre, date and
   start time, visible flights (callsign, types, frequency, TACAN, route), visible objects,
   zones, packages. Open it in the Event tab read-only (ATC/GCI); the map toggle on live maps.
4. **DTC + kneeboards** — per package: cartridges for F/A-18C, F-16C, F-14B(U) from each
   flight's route and the event's zones/threats (through `DtcPlan`), fine-tuned in the existing
   editor, saved as .dtc or pushed with `dtc_push`; a kneeboard viewer for the mission's pages
   (`KNEEBOARD/` folders in the .miz, per type and per unit).

Code: `Nebo.Client.Core/Event/` (mission reader, event model, file), `Nebo.Client/Event/`
(session), `Panels/EventPanel`, `Map/Gpu/EventSk.cs` (map layer).
