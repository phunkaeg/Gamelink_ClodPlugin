//$reference System.Core.dll
//
// Quick-mission script: "000 - Telemetry Test - Free Flight Channel"
// Publishes the player's Z_Overload (body-frame specific force in g; slot 852 = G load) into CLODDeviceLink
// slots 849..852, shows the values on the HUD, and logs %TEMP%\ClodOverloadTelemetry.csv.
//
// Self-contained on purpose: when Quick Mission Builder settings are changed, the game
// copies this file to Documents\...\mission\quick\custom.cs, so a relative //$include
// would not resolve there. The ClodOverloadTelemetry class below is a copy of
// ClodOverloadTelemetry.cs; keep the two in sync.
// Keep C# 4 compatible (the game compiles scripts with CompilerVersion v4.0).

using System;
using System.Globalization;
using System.IO;
using System.IO.MemoryMappedFiles;
using maddox.game;
using maddox.game.world;
using part;

public class Mission : AMission
{
    private readonly ClodOverloadTelemetry _telemetry = new ClodOverloadTelemetry();

    public override void OnBattleStarted()
    {
        base.OnBattleStarted();
        MissionNumberListener = -1;
    }

    public override void OnTickGame()
    {
        base.OnTickGame();
        _telemetry.Tick(GamePlay, Time);
    }

    public override void OnBattleStoped()
    {
        _telemetry.Close();
        base.OnBattleStoped();
    }
}

public class ClodOverloadTelemetry
{
    private const string MapName = "CLODDeviceLink";
    private const long MapSize = 80000L;

    public bool ShowHud = true;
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
            CsvPath = null;
        }
    }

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
