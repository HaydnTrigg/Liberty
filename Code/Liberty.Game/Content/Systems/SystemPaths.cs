using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using Liberty.Game.Content.Docking;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Systems;

public static class SystemPaths
{
    public static readonly ImmutableArray<string> Files =
    [
        "systems_shortest_path.ini",
        "shortest_legal_path.ini",
        "shortest_illegal_path.ini",
    ];

    public static void Compute(bool save)
    {
        if (ContentModule.Current._systemPathsComputed)
        {
            return;
        }

        GetTable((int)ConnectionType.JumpHole)!.Clear();
        GetTable((int)ConnectionType.JumpGate)!.Clear();
        GetTable((int)ConnectionType.Any)!.Clear();
        ContentModule.Current._systemPathsComputed = true;

        List<uint> systems = new(SystemInfo.GetAll().Keys);

        ComputeTable(systems, (int)ConnectionType.Any);
        ComputeTable(systems, (int)ConnectionType.JumpGate);
        ComputeTable(systems, (int)ConnectionType.JumpHole);

        if (save)
        {
            Save();
        }
    }

    internal static void GetConnectedSystems(uint system, List<uint> systems, int type)
    {
        StarSystems.ConnectionEnumerator connections = new();
        if (!StarSystems.EnumerateConnections(system, connections, (ConnectionType)type))
        {
            return;
        }

        for (uint connectionIndex = 0; connectionIndex < connections.Count; connectionIndex++)
        {
            if (!GateLocks.IsGateLocked(ObjectIds.All, connections.Gates[connectionIndex]))
            {
                systems.Add(connections.DestinationSystems[connectionIndex]);
            }
        }
    }

    internal static List<uint> GetShortestPath(List<List<uint>> paths)
    {
        List<uint> shortest = paths[0];
        foreach (List<uint> path in paths)
        {
            if (path.Count < shortest.Count)
            {
                shortest = path;
            }
        }
        return shortest;
    }

    internal static void ComputeTable(List<uint> systems, int type)
    {
        SortedDictionary<uint, SortedDictionary<uint, List<uint>>> table = GetTable(type)!;
        foreach (uint system in systems)
        {
            List<List<uint>> queue = new();
            List<uint> neighbors = new();
            GetConnectedSystems(system, neighbors, type);
            foreach (uint neighbor in neighbors)
            {
                queue.Add([system, neighbor]);
            }

            while (queue.Count > 0)
            {
                List<uint> path = GetShortestPath(queue);
                uint last = path[^1];
                queue.RemoveAll(ids => ids.SequenceEqual(path));

                if (SystemInfo.Get(last) == null)
                {
                    continue;
                }

                if (!table.TryGetValue(system, out SortedDictionary<uint, List<uint>>? paths))
                {
                    paths = new SortedDictionary<uint, List<uint>>();
                    table.Add(system, paths);
                }
                paths.TryAdd(system, [system]);

                int length = GetPathLength(system, last, type);
                if (length >= 0 && length <= path.Count)
                {
                    continue;
                }

                paths[last] = path;

                List<uint> next = new();
                GetConnectedSystems(last, next, type);
                foreach (uint neighbor in next)
                {
                    queue.Add([.. path, neighbor]);
                }
            }
        }
    }

    internal static string GetSystemName(Dictionary<uint, string> names, uint system)
    {
        return names.GetValueOrDefault(system, "");
    }

    internal static void Write(TextWriter file, SortedDictionary<uint, SortedDictionary<uint, List<uint>>> table, Dictionary<uint, string> names)
    {
        foreach ((uint start, SortedDictionary<uint, List<uint>> paths) in table)
        {
            file.WriteLine("[SystemConnections]");
            file.WriteLine();
            foreach ((uint destination, List<uint> path) in paths)
            {
                string destinationName = GetSystemName(names, destination);
                string from = GetSystemName(names, start);
                file.Write($"Path = {from}, {destinationName}");
                foreach (uint system in path)
                {
                    file.Write($", {GetSystemName(names, system)}");
                }
                file.WriteLine();
            }
            file.WriteLine();
        }
    }

    internal static void Save()
    {
        Dictionary<uint, string> names = new();
        IniFileReader ini = new();
        ContentData.OpenIni("Universe\\universe.ini", ini);
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("System"))
            {
                continue;
            }
            while (ini.ReadValue())
            {
                if (ini.IsValue("nickname"))
                {
                    string nickname = ini.GetValueString(0)!;
                    uint id = 0;
                    GameApi.GetSystemId(ref id, nickname);
                    names.TryAdd(id, nickname);
                }
            }
        }
        ini.Close();

        string folder = "";
        if (!GamePaths.GetUserLocalDataPath(ref folder))
        {
            return;
        }
        foreach (int type in new int[] { (int)ConnectionType.Any, (int)ConnectionType.JumpGate, (int)ConnectionType.JumpHole })
        {
            string path = Path.Combine(folder, Files[type]);
            try
            {
                using StreamWriter file = new(path, false, Encoding.Latin1) { NewLine = "\r\n" };
                Write(file, GetTable(type)!, names);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    public static SortedDictionary<uint, SortedDictionary<uint, List<uint>>>? GetTable(int type)
    {
        switch (type)
        {
            case (int)ConnectionType.Any:
                return ContentModule.Current._shortestPaths;
            case (int)ConnectionType.JumpGate:
                return ContentModule.Current._legalPaths;
            case (int)ConnectionType.JumpHole:
                return ContentModule.Current._illegalPaths;
            default:
                return null;
        }
    }

    public static void Initialize()
    {
        string folder = "";
        string file = "";

        global::Liberty.Files.FileSystems.FileSystem? tableFile = GameApi.GetDataPath();
        file = Path.Combine("Universe", Files[(int)ConnectionType.Any]);
        if (tableFile!.GetAttributes(file) != global::Liberty.Files.FileSystems.FileSystem.InvalidValue)
        {
            folder = Path.Combine(tableFile.GetFileName(), "Universe");
            Load(folder);
            return;
        }

        if (GamePaths.GetUserLocalDataPath(ref folder))
        {
            file = Path.Combine(folder, Files[(int)ConnectionType.Any]);
            if (Path.Exists(file))
            {
                Load(folder);
                return;
            }
        }

        Compute(true);
    }

    public static int GetPathLength(uint origin, uint destination, int type)
    {
        return FindPath(origin, destination, type)?.Count ?? -1;
    }

    public static List<uint> GetPath(uint origin, uint destination, int type)
    {
        List<uint>? path = FindPath(origin, destination, type);
        return path != null ? new List<uint>(path) : new List<uint>();
    }

    public static uint GetNextJump(uint origin, uint destination, int type)
    {
        List<uint>? path = FindPath(origin, destination, type);
        uint next = path != null && path.Count > 1 ? path[1] : 0;
        return FindJump(origin, next, type);
    }

    public static void GetJumpPosition(uint system, uint jump, ref Vector position)
    {
        StarSystems.ConnectionEnumerator connections = new();
        int index = FindConnection(system, jump, connections);
        if (index < 0)
        {
            return;
        }
        position = connections.Position[index];
    }

    public static bool GetJumpDestination(uint system, uint jump, ref uint destination)
    {
        StarSystems.ConnectionEnumerator connections = new();
        int index = FindConnection(system, jump, connections);
        if (index < 0)
        {
            return false;
        }
        destination = connections.DestinationSystems[index];
        return true;
    }

    internal static void Read(IniFileReader ini, SortedDictionary<uint, SortedDictionary<uint, List<uint>>> table)
    {
        uint from = 0;
        uint destination = 0;
        List<uint> path = new();
        SortedDictionary<uint, List<uint>> paths = new();
        while (ini.ReadValue())
        {
            if (ini.IsValue("Path"))
            {
                GameApi.GetSystemId(ref from, ini.GetValueString(0));
                GameApi.GetSystemId(ref destination, ini.GetValueString(1));
                for (uint valueIndex = 2; !ini.IsValueEmpty(valueIndex); valueIndex++)
                {
                    uint system = 0;
                    GameApi.GetSystemId(ref system, ini.GetValueString(valueIndex));
                    path.Add(system);
                }
            }

            paths.TryAdd(destination, path);
            path = new List<uint>();
        }

        if (!NicknameId.IsNull(from))
        {
            table.TryAdd(from, paths);
        }
    }

    internal static void ReadFile(string? folder, string? file, SortedDictionary<uint, SortedDictionary<uint, List<uint>>> table)
    {
        string path = Path.Combine(folder!, file!);
        IniFileReader ini = new();
        ini.Open(path);
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("SystemConnections"))
            {
                Read(ini, table);
            }
        }
        ini.Close();
    }

    internal static void Load(string? folder)
    {
        ContentModule module = ContentModule.Current;
        module._shortestPaths.Clear();
        module._legalPaths.Clear();
        module._illegalPaths.Clear();

        ReadFile(folder, Files[(int)ConnectionType.Any], module._shortestPaths);
        ReadFile(folder, Files[(int)ConnectionType.JumpGate], module._legalPaths);
        ReadFile(folder, Files[(int)ConnectionType.JumpHole], module._illegalPaths);
    }

    internal static List<uint>? FindPath(uint origin, uint destination, int type)
    {
        if (GetTable(type) is { } table && table.TryGetValue(origin, out SortedDictionary<uint, List<uint>>? paths) &&
            paths.TryGetValue(destination, out List<uint>? path))
        {
            return path;
        }
        return null;
    }

    internal static uint FindJump(uint system, uint next, int type)
    {
        if (NicknameId.IsNull(system) || NicknameId.IsNull(next))
        {
            return 0;
        }

        StarSystems.ConnectionEnumerator connections = new();
        if (StarSystems.EnumerateConnections(system, connections, (ConnectionType)type))
        {
            for (uint connectionIndex = 0; connectionIndex < connections.Count; connectionIndex++)
            {
                if (connections.DestinationSystems[connectionIndex] == next)
                {
                    return connections.Gates[connectionIndex];
                }
            }
        }
        return 0;
    }

    internal static int FindConnection(uint system, uint jump, StarSystems.ConnectionEnumerator connections)
    {
        if (StarSystems.EnumerateConnections(system, connections, ConnectionType.Any))
        {
            for (uint connectionIndex = 0; connectionIndex < connections.Count; connectionIndex++)
            {
                if (connections.Gates[connectionIndex] == jump)
                {
                    return (int)connectionIndex;
                }
            }
        }
        return -1;
    }
}
