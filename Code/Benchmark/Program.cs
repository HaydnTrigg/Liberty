using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Liberty.Benchmark;

internal sealed class Options
{
    public int DrawEvery = 1;
    public double TickRate = 60.0;
    public bool RealTime;
    public double StopMs;
    public double SpawnMs = 150.0;
    public int MinShips = 50;
    public int MaxShips;
    public bool Show;
    public bool AllowMouse;
    public bool UseSound;
    public bool WriteShips;
}

internal static class Program
{
    private const string Route = "benchmark";
    private const string SystemName = "Ew05";
    private const string Hole = "Ew05_to_Hi01_hole";
    private const double ViewDistance = 1500.0;
    private const string ResultPrefix = Route + ": result: ";

    private const string Usage =
        "usage: Benchmark [--draw-every N] [--tick-rate HZ] [--real-time] [--stop-ms MS] [--spawn-ms MS]\n" +
        "                 [--min-ships N] [--max-ships N] [--show] [--allow-mouse] [--use-sound] [--write-ships]";

    private const string Help = Usage + "\n\n" +
        "Runs the benchmark: the player sits in space in Ew05, 1.5 km from its jump hole and facing it, and NPC ships\n" +
        "spawn in a sphere 1 to 3.5 km around the hole, every one hostile to every other and neutral to the player. Four\n" +
        "spawns in five come from Ships.txt, every fifth from LargeShips.txt (both in Code/Benchmark). The benchmark ends\n" +
        "when the average of the last 10 game seconds passes --stop-ms per game second, and prints the most ships\n" +
        "simulated. The game runs in this process, from the folder Benchmark.exe is in, with the DATA folder beside that\n" +
        "folder. Its log is build/test-runs/<exe folder>-benchmark/client.log.\n\n" +
        "options:\n" +
        "  -h, --help       show this help and stop\n" +
        "  --draw-every N   draw only every Nth frame (1: every frame)\n" +
        "  --tick-rate HZ   frames per second of game time (60)\n" +
        "  --real-time      run on the game's real clock instead of a fixed tick rate\n" +
        "  --stop-ms MS     the real ms a game second may take on average before the benchmark ends (default: 50 ms a\n" +
        "                   frame at the tick rate, 3000 on the real clock)\n" +
        "  --spawn-ms MS    the game ms between spawns (150; 0: a ship every frame)\n" +
        "  --min-ships N    the NPC ships spawned at the start (50)\n" +
        "  --max-ships N    the most NPC ships; spawning stops there and the run goes on at that count (0: no limit)\n" +
        "  --show           show the game window, still without taking the focus (minimized without)\n" +
        "  --allow-mouse    give the game the real mouse once its window is clicked, as outside a test (with --show)\n" +
        "  --use-sound      play the client's sound (muted without)\n" +
        "  --write-ships    make Ships.txt and LargeShips.txt anew and stop";

    [STAThread]
    private static int Main(string[] args)
    {
        Options? options;
        try
        {
            options = Parse(args);
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or OverflowException)
        {
            Console.Error.WriteLine(Usage);
            Console.Error.WriteLine($"Benchmark: error: {exception.Message}");
            return 2;
        }
        if (options == null)
        {
            Console.WriteLine(Help);
            return 0;
        }
        return Run(options);
    }

    private static Options? Parse(string[] args)
    {
        Options options = new();
        for (int index = 0; index < args.Length; index++)
        {
            string name = args[index];
            int equals = name.IndexOf('=');
            string? inline = equals < 0 ? null : name[(equals + 1)..];
            name = equals < 0 ? name : name[..equals];

            string Value() => inline ?? (++index < args.Length ? args[index] : throw new ArgumentException($"{name} needs a value"));
            int Int() => int.Parse(Value(), NumberStyles.Integer, CultureInfo.InvariantCulture);
            double Double() => double.Parse(Value(), NumberStyles.Float, CultureInfo.InvariantCulture);

            switch (name)
            {
                case "-h" or "--help": return null;
                case "--draw-every": options.DrawEvery = Int(); break;
                case "--tick-rate": options.TickRate = Double(); break;
                case "--real-time": options.RealTime = true; break;
                case "--stop-ms": options.StopMs = Double(); break;
                case "--spawn-ms": options.SpawnMs = Double(); break;
                case "--min-ships": options.MinShips = Int(); break;
                case "--max-ships": options.MaxShips = Int(); break;
                case "--show": options.Show = true; break;
                case "--allow-mouse": options.AllowMouse = true; break;
                case "--use-sound": options.UseSound = true; break;
                case "--write-ships": options.WriteShips = true; break;
                default: throw new ArgumentException($"unrecognized argument {args[index]}");
            }
        }
        if (options.RealTime)
        {
            options.TickRate = 0.0;
        }
        return options;
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine(message);
        return 1;
    }

    private static string Number(double value) => value.ToString(CultureInfo.InvariantCulture);

    private static int Run(Options options)
    {
        double stopMs = options.StopMs > 0 ? options.StopMs : options.TickRate > 0 ? 50.0 * options.TickRate : 3000.0;
        string exeFolder = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        string repository = Path.GetDirectoryName(exeFolder) ?? exeFolder;
        string data = Path.Combine(repository, "DATA");
        if (!Directory.Exists(data))
        {
            return Fail($"no DATA folder beside {exeFolder}");
        }
        string lists = Path.Combine(repository, "Code", "Benchmark");
        string ships = Path.Combine(lists, "Ships.txt"), largeShips = Path.Combine(lists, "LargeShips.txt");
        float[]? hole = GameData.Position(data, SystemName, Hole);
        if (hole == null)
        {
            return Fail($"no {Hole} in {SystemName} of {data}");
        }

        double[] place = [hole[0], hole[1], hole[2] + ViewDistance];
        string position = string.Join(",", Array.ConvertAll(place, value => value.ToString("F0", CultureInfo.InvariantCulture)));
        byte[] save = GameData.MakeSave(Path.Combine(repository, "tests", "template.fl"), data,
            [("system", SystemName), ("pos", position), ("rotate", "0, 0, 0"), ("description", "LibertyBenchmark")]);
        string runFolder = Path.Combine(repository, "build", "test-runs", Path.GetFileName(exeFolder) + "-benchmark");

        Dictionary<string, string> environment = new()
        {
            ["LIBERTY_SETTINGS"] = "Content.RandomPopulation=0" + (options.AllowMouse ? ";Input.RealMouse=1" : ""),
            ["LIBERTY_TEST_SPAWN_MS"] = Number(options.SpawnMs),
            ["LIBERTY_TEST_TARGET"] = Hole,
            ["LIBERTY_TEST_SHIPS"] = ships,
            ["LIBERTY_TEST_LARGE_SHIPS"] = largeShips,
            ["LIBERTY_TEST_MIN_SHIPS"] = options.MinShips.ToString(CultureInfo.InvariantCulture),
            ["LIBERTY_TEST_MAX_SHIPS"] = options.MaxShips.ToString(CultureInfo.InvariantCulture),
            ["LIBERTY_TEST_STOP_MS"] = Number(stopMs),
        };
        if (options.WriteShips)
        {
            string large = runFolder + "-large-ships.txt";
            Directory.CreateDirectory(Path.GetDirectoryName(large)!);
            File.WriteAllText(large, string.Join('\n', GameData.LargeShips(data)) + "\n", new UTF8Encoding(false));
            environment["LIBERTY_TEST_SHIPS"] = large;
            environment.Remove("LIBERTY_TEST_LARGE_SHIPS");
            environment["LIBERTY_TEST_WRITE_SHIPS"] = ships;
            environment["LIBERTY_TEST_WRITE_LARGE_SHIPS"] = largeShips;
        }

        string? result = null;
        void Say(string report)
        {
            if (report.StartsWith(ResultPrefix, StringComparison.Ordinal))
            {
                result = report[ResultPrefix.Length..];
            }
        }

        (bool passed, string why, double seconds) = GameClient.Run(Route, save, environment, runFolder, options, Say);
        if (options.WriteShips && passed)
        {
            return 0;
        }
        if (!passed || result == null)
        {
            return Fail($"the benchmark failed after {seconds:F0} s: {why} (log in {runFolder})");
        }
        string drawing = options.DrawEvery == 1 ? "every frame" : $"every {options.DrawEvery} frames";
        Console.WriteLine($"Benchmark result ({Path.GetFileName(exeFolder)}, drawing {drawing}): {result}");
        return 0;
    }
}
