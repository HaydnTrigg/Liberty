using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Liberty.Platform;

namespace Liberty.Benchmark;

internal static class GameClient
{
    private const string SaveName = "Save7e57.fl";
    private const string Report = "LIBERTY_TEST ";
    private const int TimeoutSeconds = 7 * 24 * 3600;
    private const int ShowNoActivate = 4;
    private const int ShowMinimizedNoActivate = 7;
    private const int SlotWaitMilliseconds = 500;

    public static (bool Passed, string Why, double Seconds) Run(string route, byte[] save, Dictionary<string, string> routeEnvironment,
        string runFolder, Options options, Action<string> say)
    {
        try
        {
            Directory.Delete(runFolder, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
        string userData = Path.Combine(runFolder, "UserData");
        string saves = Path.Combine(userData, "Accts", "SinglePlayer");
        Directory.CreateDirectory(saves);
        File.WriteAllBytes(Path.Combine(saves, SaveName), save);

        List<string> settings = [.. routeEnvironment.GetValueOrDefault("LIBERTY_SETTINGS", "").Split(';', StringSplitOptions.RemoveEmptyEntries)];
        if (options.TickRate > 0)
        {
            settings.Add($"Game.FixedFrameRate={options.TickRate.ToString(CultureInfo.InvariantCulture)}");
        }
        if (options.DrawEvery > 1)
        {
            settings.Add($"Graphics.DrawEvery={options.DrawEvery}");
        }
        Dictionary<string, string> environment = new(routeEnvironment)
        {
            ["LIBERTY_USER_DATA"] = userData,
            ["LIBERTY_TEST"] = route,
            ["LIBERTY_TEST_NAME"] = route,
            ["LIBERTY_TEST_SAVE"] = SaveName,
            ["LIBERTY_TEST_TIME"] = TimeoutSeconds.ToString(CultureInfo.InvariantCulture),
            ["LIBERTY_SETTINGS"] = string.Join(';', settings),
        };
        foreach ((string name, string value) in environment)
        {
            global::System.Environment.SetEnvironmentVariable(name, value);
        }
        GameWindow.ShowCommand = options.Show ? ShowNoActivate : ShowMinimizedNoActivate;

        bool passed = false;
        string? why = null;
        string last = "no report";
        TextWriter console = Console.Out;
        void Read(string line)
        {
            if (!line.StartsWith(Report, StringComparison.Ordinal) || line.Contains(" frames:", StringComparison.Ordinal))
            {
                return;
            }
            last = line[Report.Length..].TrimEnd();
            console.WriteLine(last);
            say(last);
            if (last.StartsWith($"PASS {route}", StringComparison.Ordinal))
            {
                passed = true;
            }
            else if (last.StartsWith($"FAIL {route}: ", StringComparison.Ordinal))
            {
                why = last[$"FAIL {route}: ".Length..];
            }
        }

        int exitCode;
        Stopwatch clock = Stopwatch.StartNew();
        using (FileStream slot = TakeSlot())
        {
            Console.SetOut(new LineWriter(Read));
            Log.OpenFile(Path.Combine(runFolder, "client.log"), LogSeverity.Trace5, append: false);
            Platform.Host.Start(new HostOptions("Lancer", HostKind.Client));
            try
            {
                exitCode = Client.Program.Run("-w -q +M800" + (options.UseSound ? "" : " --no-sound"));
            }
            finally
            {
                Platform.Host.Stop();
                Console.SetOut(console);
            }
        }
        if (!passed && why == null)
        {
            why = $"exit code 0x{exitCode:x} after '{last}'";
        }
        return (passed, passed ? "" : why!, clock.Elapsed.TotalSeconds);
    }

    private sealed class LineWriter(Action<string> read) : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;

        public override void WriteLine(string? value) => read(value ?? "");
    }

    private static FileStream TakeSlot()
    {
        string folder = Path.Combine(global::System.Environment.GetEnvironmentVariable("LOCALAPPDATA") ??
            global::System.Environment.GetFolderPath(global::System.Environment.SpecialFolder.UserProfile), "LibertyGameClients");
        Directory.CreateDirectory(folder);
        int limit = int.TryParse(global::System.Environment.GetEnvironmentVariable("LIBERTY_GAME_CLIENTS"), NumberStyles.Integer,
            CultureInfo.InvariantCulture, out int clients) ? Math.Max(1, clients) : 32;
        using FileStream allocator = Wait(folder, "allocate");
        while (true)
        {
            for (int index = 0; index < limit; index++)
            {
                if (Lock(folder, $"slot{index}") is FileStream slot)
                {
                    return slot;
                }
            }
            Thread.Sleep(SlotWaitMilliseconds);
        }
    }

    private static FileStream Wait(string folder, string name)
    {
        while (true)
        {
            if (Lock(folder, name) is FileStream file)
            {
                return file;
            }
            Thread.Sleep(SlotWaitMilliseconds);
        }
    }

    private static FileStream? Lock(string folder, string name)
    {
        FileStream file = new(Path.Combine(folder, name), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite);
        try
        {
            file.Lock(0, 1);
            return file;
        }
        catch (IOException)
        {
            file.Dispose();
            return null;
        }
    }
}
