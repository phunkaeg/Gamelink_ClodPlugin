# Z_Overload mission script

Cliffs of Dover never writes acceleration into CLODDeviceLink: its exporter only publishes a
parameter when a cockpit gauge asks for it, and no gauge asks for `Z_Overload`. The aircraft does
implement it, so a mission script can ask instead. This script does that once per game tick for the
player's aircraft and writes the result into the game's own CLODDeviceLink map, where the GameLink
plugin (and any other DeviceLink reader) picks it up.

| Slot | Byte offset | Value |
|---|---|---|
| 849 | 6792 | `getParameter(Z_Overload, -1)`: counts gravity twice (about 2.0 level). Don't use as G. |
| 850 | 6800 | x, + forward, in g |
| 851 | 6808 | y, + left, in g |
| 852 | 6816 | z, + up, in g: **the G load**, about 1.0 in level flight |

The values are specific force in aircraft body axes: what an accelerometer or the pilot feels,
gravity included. This was checked in flight against acceleration worked out from the aircraft's
logged position (0.08 g RMS). The x and y signs come from that fit.

## Files

- `QuickMission/000 - Telemetry Test - Free Flight Channel.cs` + `.briefing`: a ready-made quick
  mission. The `.cs` is self-contained (mission class + telemetry class in one file).
- `ClodOverloadTelemetry.cs`: the telemetry class on its own, for adding to your own missions.
- `Mission_Template.cs`: a minimal mission script that wires the class in.

## Install: quick mission

1. Open `<game folder>\parts\bob\mission\Quick\`.
2. Copy `001 - Free Flight - Channel.mis` there and name the copy
   `000 - Telemetry Test - Free Flight Channel.mis`. (The `.mis` isn't included here because it's a
   stock game file.)
3. Copy the `.cs` and `.briefing` from `QuickMission/` into the same folder.
4. In Quick Missions, pick **Telemetry Test - Free Flight - Channel**.

Changing the aircraft, altitude and so on in the Quick Mission Builder still works: the game copies
the template's `.cs` to `custom.cs` along with the generated mission. That is also why this script
must stay a single file.

To remove it, delete the three `000 - Telemetry Test ...` files.

## Install: your own mission

If the mission has no script yet:

1. Copy `Mission_Template.cs` next to the mission's `.mis` and give it the same base name
   (`MyFlight.mis` -> `MyFlight.cs`).
2. Copy `ClodOverloadTelemetry.cs` into the same folder.

If the mission already has a script, add the two `//$` lines from the top of `Mission_Template.cs`
and the three lines marked `(1)`, `(2)`, `(3)` to its `Mission` class.

## Options

By default the script shows a HUD line twice a second (`G`, `ax`, `ay`, slot 849 and the update
rate) and logs every tick to `%TEMP%\ClodOverloadTelemetry.csv` (about 10 MB per hour). To turn
them off, add this to the mission's `OnBattleStarted()`:

```csharp
_telemetry.ShowHud = false;
_telemetry.CsvPath = null;
```

## Limits

- It runs only in missions that include it.
- In multiplayer, mission scripts run on the server, so clients' CLODDeviceLink won't get these
  values.
- The game compiles mission scripts as C# 4: no `$"..."`, `?.` or `=>` members.
- The slots keep their last values after the mission ends, until the next cockpit is created
  (which resets them to a sentinel). The GameLink plugin treats frozen telemetry as a pause and
  settles the acceleration channels to 0.

Tested in flight on the Steam build (25283265, vrbeta branch, desktop, single player): 33 Hz
updates, and an external reader saw the same values the script wrote.
