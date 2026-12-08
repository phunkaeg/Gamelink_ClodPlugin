//$reference System.Core.dll
//$include .\ClodOverloadTelemetry.cs
//
// Standalone mission script that publishes Z_Overload into CLODDeviceLink.
//
// Use with a single-player mission that has NO script of its own:
//   1. Copy this file next to the mission's .mis and rename it to the same base name
//      (e.g. MyFlight.mis -> MyFlight.cs).
//   2. Copy ClodOverloadTelemetry.cs into the same folder.
// If the mission already has a .cs with a Mission class, don't use this file: add the
// three marked lines below (and the two //$ lines at the top) to that script instead.

using System;
using maddox.game;
using maddox.game.world;

public class Mission : AMission
{
    private readonly ClodOverloadTelemetry _telemetry = new ClodOverloadTelemetry();   // (1)

    public override void OnBattleStarted()
    {
        base.OnBattleStarted();
        MissionNumberListener = -1;
    }

    public override void OnTickGame()
    {
        base.OnTickGame();
        _telemetry.Tick(GamePlay, Time);   // (2)
    }

    public override void OnBattleStoped()
    {
        _telemetry.Close();   // (3)
        base.OnBattleStoped();
    }
}
