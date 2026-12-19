using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Liberty.Thorn;
using Liberty.Files;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

public static class ThnRoute
{
    public static readonly TestRoute Route = new() { Name = "thn", Start = Start, Update = null };

    internal const uint PlayTime = 30000;

    internal const int PlayCalls = 400;

    internal const uint UpdateMilliseconds = 33;

    internal static uint s_scriptCount;

    internal static uint s_entityCount;

    internal static uint s_eventCount;

    internal static uint s_callCount;

    internal static readonly List<string> s_failed = [];

    internal static ThornPlayer CreateEngine() => new ThornPlayer();

    internal static void Play(ThornPlayer engine)
    {
        List<string> lines = [];
        List<ThornEntity> bound = [];
        foreach (ThornEntity entity in engine.Entities)
        {
            if (entity.EntityType != ThornEntityType.MotionPath)
            {
                entity.Bind(ThornRecorder.Create(entity.Label ?? entity.Index.ToString(CultureInfo.InvariantCulture), lines));
                bound.Add(entity);
            }
        }

        engine.Start(0);
        for (uint time = 0; time <= engine.Duration + 1000 && time < PlayTime && lines.Count < PlayCalls; time += UpdateMilliseconds)
        {
            engine.Update((int)UpdateMilliseconds);
        }
        engine.Stop();

        foreach (ThornEntity entity in bound)
        {
            entity.Release();
        }
        s_callCount += (uint)lines.Count;
    }

    internal static void Read(string path)
    {
        ThornPlayer engine = CreateEngine();
        if (DataFolder.ReadAllBytes(path) is byte[] bytes && engine.Read(bytes, path))
        {
            s_scriptCount++;
            ThornRecorder.Events = [.. engine.Events];
            s_entityCount += (uint)engine.Entities.Count;
            s_eventCount += (uint)engine.Events.Count;
            Play(engine);
        }
        else
        {
            s_failed.Add(path);
        }
        engine.Read(null, "");
    }

    internal static void ReadFolder(string root, string folder)
    {
        string search = root + "\\" + folder;
        if (!Directory.Exists(search))
        {
            return;
        }
        foreach (string entry in Directory.EnumerateFileSystemEntries(search, "*"))
        {
            string name = Path.GetFileName(entry);
            if (name == "." || name == "..")
            {
                continue;
            }
            if (Directory.Exists(entry))
            {
                ReadFolder(root, folder + name + "\\");
            }
            else if (name.Length > 4 && name.EndsWith(".thn", StringComparison.OrdinalIgnoreCase))
            {
                Read(folder + name);
            }
        }
    }

    internal static bool ReadsCopy(byte[] bytes)
    {
        string folder = Path.GetTempPath();
        string path = folder + "liberty-thn-route.thn";
        try
        {
            File.WriteAllBytes(path, bytes);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        ThornPlayer engine = CreateEngine();
        bool read = engine.LoadScript(path);
        engine.Read(null, "");
        File.Delete(path);
        return read;
    }

    internal static bool CheckChangedScript(string root)
    {
        string path = root + "\\SCRIPTS\\INTRO\\gasminer3.thn";
        if (!File.Exists(path))
        {
            return false;
        }
        byte[] bytes = File.ReadAllBytes(path);
        if (bytes.Length == 0 || !ReadsCopy(bytes))
        {
            return false;
        }
        return !ReadsCopy(bytes[..^1]);
    }

    internal static void Start()
    {
        string root = ClientConfig.Current.DataPath;
        if (!CheckChangedScript(root))
        {
            TestDriver.Finish(false, "a copy of gasminer3.thn was not read, or one a byte short was");
            return;
        }
        long begin = Environment.TickCount64;
        ReadFolder(root, "");
        TestDriver.Report($"{s_scriptCount} scripts read and played ({s_entityCount} entities, {s_eventCount} events, {s_callCount} calls), {(Environment.TickCount64 - begin)} ms");
        if (s_failed.Count != 0 || s_scriptCount == 0)
        {
            TestDriver.Finish(false, s_failed.Count == 0 ? "no scripts" : s_failed[0] + " was not read");
            return;
        }
        TestDriver.Finish(true, null);
    }
}
