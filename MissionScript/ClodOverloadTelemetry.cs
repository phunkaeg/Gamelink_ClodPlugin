// ClodOverloadTelemetry - publishes the player's Z_Overload into CLODDeviceLink.
//
// Why this exists (verified statically against MEV BASE + MEV 99 438, maddox.dll 16/01/2026):
//   * The game's own DeviceLink exporter lives inside the cockpit cabin's
//     CabinInterface.getParameter() implementation. It writes ONLY the parameter
//     that was just queried (plus Z_Orientation 0..2, which it always forces).
//     Gauges are the only callers, so a slot is filled only if some gauge asks for it.
//   * No cockpit gauge asks for Z_Overload, so slots 849..852 are never written.
//   * Aircraft.getParameter(Z_Overload, subtype) itself is fully implemented:
//       subtype -1 -> v.z + 1.0
//       subtype  0 -> v.x
//       subtype  1 -> v.y
//       subtype  2 -> v.z
//     Runtime-verified (HOTSEAT, Steam vrbeta 25283265, 2026-12-08): v is the specific force
//     (what an accelerometer reads) in aircraft body axes, in g, gravity included. So v.z is the
//     G-meter (about 1.0 in level flight), and subtype -1 counts gravity twice (about 2.0 level).
//     For motion cueing use slots 850..852; slot 852 is the G load.
//
// This module asks for those four values once per game tick and writes them into the
// same memory-mapped file, at the same slots the built-in exporter uses:
//     slot = (ParameterTypes * 10) + subtype,   byte offset = slot * 8,   value = double
// so existing CLODDeviceLink readers only need to read slots 849..852.
//
// The mission compiler is CSharpCodeProvider "v4.0": keep this file C# 4 compatible
// (no string interpolation, no ?., no expression-bodied members).
// The mission's main .cs must contain:   //$reference System.Core.dll

using System;
using System.Globalization;
using System.IO;
using System.IO.MemoryMappedFiles;
using maddox.game;
using maddox.game.world;
using part;

public class ClodOverloadTelemetry
{
    // Same name and size the game uses: MemoryMappedFile.CreateOrOpen("CLODDeviceLink", 80000L)
    private const string MapName = "CLODDeviceLink";
    private const long MapSize = 80000L;

    // Show a HUD line twice a second with the live values (for the first in-flight proof).
    public bool ShowHud = true;

    // Optional CSV capture for offline analysis of axes/frame. Set to null to disable.
    public string CsvPath = Path.Combine(Path.GetTempPath(), "ClodOverloadTelemetry.csv");

    private MemoryMappedFile _mmf;
    private MemoryMappedViewAccessor _view;
    private StreamWriter _csv;
    private bool _mapFailed;
    private double _hudLast = -1.0;
    private int _ticksSinceHud;
    private int _csvLinesSinceFlush;

    private static long Offset(ParameterTypes type, int subtype)
    {
        return (((long)(int)type * 10L) + subtype) * 8L;
    }

    private bool EnsureView()
    {
        if (_view != null) return true;
        if (_mapFailed) return false;
        try
        {
            _mmf = MemoryMappedFile.CreateOrOpen(MapName, MapSize);
            _view = _mmf.CreateViewAccessor();
            return true;
        }
        catch (Exception)
        {
            _mapFailed = true;
            return false;
        }
    }

    private void Put(ParameterTypes type, int subtype, double value)
    {
        _view.Write(Offset(type, subtype), value);
    }

    // Call from AMission.OnTickGame(): Telemetry.Tick(GamePlay, Time);
    public void Tick(IGamePlay gamePlay, ITime time)
    {
        if (gamePlay == null) return;
        Player player = gamePlay.gpPlayer();
        if (player == null) return;
        AiAircraft aircraft = player.Place() as AiAircraft;
        if (aircraft == null) return;
        if (!EnsureView()) return;

        double n, ax, ay, az, yaw, pitch, roll, px, py, pz;
        try
        {
            n = aircraft.getParameter(ParameterTypes.Z_Overload, -1);
            ax = aircraft.getParameter(ParameterTypes.Z_Overload, 0);
            ay = aircraft.getParameter(ParameterTypes.Z_Overload, 1);
            az = aircraft.getParameter(ParameterTypes.Z_Overload, 2);
            yaw = aircraft.getParameter(ParameterTypes.Z_Orientation, 0);
            pitch = aircraft.getParameter(ParameterTypes.Z_Orientation, 1);
            roll = aircraft.getParameter(ParameterTypes.Z_Orientation, 2);
            px = aircraft.getParameter(ParameterTypes.Z_Coordinates, 0);
            py = aircraft.getParameter(ParameterTypes.Z_Coordinates, 1);
            pz = aircraft.getParameter(ParameterTypes.Z_Coordinates, 2);
        }
        catch (Exception)
        {
            return;
        }

        Put(ParameterTypes.Z_Overload, -1, n);   // slot 849
        Put(ParameterTypes.Z_Overload, 0, ax);   // slot 850
        Put(ParameterTypes.Z_Overload, 1, ay);   // slot 851
        Put(ParameterTypes.Z_Overload, 2, az);   // slot 852

        double now = time != null ? time.current() : 0.0;
        WriteCsv(now, n, ax, ay, az, yaw, pitch, roll, px, py, pz);

        _ticksSinceHud++;
        if (ShowHud && (now - _hudLast >= 0.5 || _hudLast < 0.0))
        {
            double hz = (_hudLast < 0.0 || now <= _hudLast) ? 0.0 : _ticksSinceHud / (now - _hudLast);
            gamePlay.gpHUDLogCenter(string.Format(CultureInfo.InvariantCulture,
                "G {3:0.00}  ax {1:+0.00;-0.00}  ay {2:+0.00;-0.00}  (slot849 {0:0.00})  ({4:0}Hz)",
                n, ax, ay, az, hz));
            _hudLast = now;
            _ticksSinceHud = 0;
        }
    }

    private void WriteCsv(double now, double n, double ax, double ay, double az,
                          double yaw, double pitch, double roll, double px, double py, double pz)
    {
        if (CsvPath == null) return;
        try
        {
            if (_csv == null)
            {
                _csv = new StreamWriter(CsvPath, false);
                _csv.WriteLine("time_s,n_g,ax,ay,az,yaw,pitch,roll,px,py,pz");
            }
            _csv.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "{0:0.000},{1:0.0000},{2:0.0000},{3:0.0000},{4:0.0000},{5:0.000},{6:0.000},{7:0.000},{8:0.000},{9:0.000},{10:0.000}",
                now, n, ax, ay, az, yaw, pitch, roll, px, py, pz));
            if (++_csvLinesSinceFlush >= 30)
            {
                _csv.Flush();
                _csvLinesSinceFlush = 0;
            }
        }
        catch (Exception)
        {
            CsvPath = null;   // stop trying if the file can't be written
        }
    }

    // Call from AMission.OnBattleStoped() (sic, game spelling) or when the script unloads.
    public void Close()
    {
        try { if (_csv != null) { _csv.Flush(); _csv.Dispose(); } } catch (Exception) { }
        _csv = null;
        try { if (_view != null) _view.Dispose(); } catch (Exception) { }
        _view = null;
        try { if (_mmf != null) _mmf.Dispose(); } catch (Exception) { }
        _mmf = null;
    }
}
