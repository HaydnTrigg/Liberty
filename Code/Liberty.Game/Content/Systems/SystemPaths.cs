using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using Liberty.Game.Content.Docking;
using Liberty.Game.Server;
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

        RequireTable(ConnectionType.JumpHole).Clear();
        RequireTable(ConnectionType.JumpGate).Clear();
        RequireTable(ConnectionType.Any).Clear();
        ContentModule.Current._systemPathsComputed = true;

        List<SystemId> systems = new(SystemInfo.GetAll().Keys);

        ComputeTable(systems, ConnectionType.Any);
        ComputeTable(systems, ConnectionType.JumpGate);
        ComputeTable(systems, ConnectionType.JumpHole);

        if (save)
        {
            Save();
        }
    }

    internal static void GetConnectedSystems(SystemId system, List<SystemId> systems, ConnectionType type)
    {
        StarSystems.ConnectionEnumerator connections = new();
        if (!StarSystems.EnumerateConnections(system, connections, type))
        {
            return;
        }

        for (uint connectionIndex = 0; connectionIndex < connections.Count; connectionIndex++)
        {
            if (!GateLocks.IsGateLocked(ClientId.All, connections.Gates[connectionIndex]))
            {
                systems.Add(connections.DestinationSystems[connectionIndex]);
            }
        }
    }

    internal static List<SystemId> GetShortestPath(List<List<SystemId>> paths)
    {
        List<SystemId> shortest = paths[0];
        foreach (List<SystemId> path in paths)
        {
            if (path.Count < shortest.Count)
            {
                shortest = path;
            }
        }
        return shortest;
    }

    internal static void ComputeTable(List<SystemId> systems, ConnectionType type)
    {
        SortedDictionary<SystemId, SortedDictionary<SystemId, List<SystemId>>> table = RequireTable(type);
        foreach (SystemId system in systems)
        {
            List<List<SystemId>> queue = new();
            List<SystemId> neighbors = new();
            GetConnectedSystems(system, neighbors, type);
            foreach (SystemId neighbor in neighbors)
            {
                queue.Add([system, neighbor]);
            }

            while (queue.Count > 0)
            {
                List<SystemId> path = GetShortestPath(queue);
                SystemId last = path[^1];
                queue.RemoveAll(ids => ids.SequenceEqual(path));

                if (SystemInfo.Get(last) == null)
                {
                    continue;
                }

                if (!table.TryGetValue(system, out SortedDictionary<SystemId, List<SystemId>>? paths))
                {
                    paths = new SortedDictionary<SystemId, List<SystemId>>();
                    table.Add(system, paths);
                }
                paths.TryAdd(system, [system]);

                int length = GetPathLength(system, last, type);
                if (length >= 0 && length <= path.Count)
                {
                    continue;
                }

                paths[last] = path;

                List<SystemId> next = new();
                GetConnectedSystems(last, next, type);
                foreach (SystemId neighbor in next)
                {
                    queue.Add([.. path, neighbor]);
                }
            }
        }
    }

    internal static string GetSystemName(Dictionary<SystemId, string> names, SystemId system)
    {
        return names.GetValueOrDefault(system, "");
    }

    internal static void Write(TextWriter file, SortedDictionary<SystemId, SortedDictionary<SystemId, List<SystemId>>> table, Dictionary<SystemId, string> names)
    {
        foreach ((SystemId start, SortedDictionary<SystemId, List<SystemId>> paths) in table)
        {
            file.WriteLine("[SystemConnections]");
            file.WriteLine();
            foreach ((SystemId destination, List<SystemId> path) in paths)
            {
                string destinationName = GetSystemName(names, destination);
                string from = GetSystemName(names, start);
                file.Write($"Path = {from}, {destinationName}");
                foreach (SystemId system in path)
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
        Dictionary<SystemId, string> names = new();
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
                    string nickname = ini.GetValueString(0);
                    SystemId id = SystemId.None;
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
        foreach (ConnectionType type in new ConnectionType[] { ConnectionType.Any, ConnectionType.JumpGate, ConnectionType.JumpHole })
        {
            string path = Path.Combine(folder, Files[(int)type]);
            try
            {
                using StreamWriter file = new(path, false, Encoding.Latin1) { NewLine = "\r\n" };
                Write(file, RequireTable(type), names);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static SortedDictionary<SystemId, SortedDictionary<SystemId, List<SystemId>>> RequireTable(ConnectionType type) =>
        GetTable(type) ?? throw new InvalidOperationException("No path table has this connection type.");

    public static SortedDictionary<SystemId, SortedDictionary<SystemId, List<SystemId>>>? GetTable(ConnectionType type)
    {
        switch (type)
        {
            case ConnectionType.Any:
                return ContentModule.Current._shortestPaths;
            case ConnectionType.JumpGate:
                return ContentModule.Current._legalPaths;
            case ConnectionType.JumpHole:
                return ContentModule.Current._illegalPaths;
            default:
                return null;
        }
    }

    public static void Initialize()
    {
        string folder = "";
        string file = "";

        global::Liberty.Files.FileSystems.FileSystem tableFile = GameApi.GetDataPath();
        file = Path.Combine("Universe", Files[(int)ConnectionType.Any]);
        if (tableFile.GetAttributes(file) != global::Liberty.Files.FileSystems.FileSystem.InvalidValue)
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

    public static int GetPathLength(SystemId origin, SystemId destination, ConnectionType type)
    {
        return FindPath(origin, destination, type)?.Count ?? -1;
    }

    public static List<SystemId> GetPath(SystemId origin, SystemId destination, ConnectionType type)
    {
        List<SystemId>? path = FindPath(origin, destination, type);
        return path != null ? new List<SystemId>(path) : new List<SystemId>();
    }

    public static ObjectId GetNextJump(SystemId origin, SystemId destination, ConnectionType type)
    {
        List<SystemId>? path = FindPath(origin, destination, type);
        SystemId next = path != null && path.Count > 1 ? path[1] : SystemId.None;
        return FindJump(origin, next, type);
    }

    public static void GetJumpPosition(SystemId system, ObjectId jump, ref Vector position)
    {
        StarSystems.ConnectionEnumerator connections = new();
        int index = FindConnection(system, jump, connections);
        if (index < 0)
        {
            return;
        }
        position = connections.Position[index];
    }

    public static bool GetJumpDestination(SystemId system, ObjectId jump, ref SystemId destination)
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

    internal static void Read(IniFileReader ini, SortedDictionary<SystemId, SortedDictionary<SystemId, List<SystemId>>> table)
    {
        SystemId from = SystemId.None;
        SystemId destination = SystemId.None;
        List<SystemId> path = new();
        SortedDictionary<SystemId, List<SystemId>> paths = new();
        while (ini.ReadValue())
        {
            if (ini.IsValue("Path"))
            {
                GameApi.GetSystemId(ref from, ini.GetValueString(0));
                GameApi.GetSystemId(ref destination, ini.GetValueString(1));
                for (uint valueIndex = 2; !ini.IsValueEmpty(valueIndex); valueIndex++)
                {
                    SystemId system = SystemId.None;
                    GameApi.GetSystemId(ref system, ini.GetValueString(valueIndex));
                    path.Add(system);
                }
            }

            paths.TryAdd(destination, path);
            path = new List<SystemId>();
        }

        if (from.IsValid)
        {
            table.TryAdd(from, paths);
        }
    }

    internal static void ReadFile(string folder, string file, SortedDictionary<SystemId, SortedDictionary<SystemId, List<SystemId>>> table)
    {
        string path = Path.Combine(folder, file);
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

    internal static void Load(string folder)
    {
        ContentModule module = ContentModule.Current;
        module._shortestPaths.Clear();
        module._legalPaths.Clear();
        module._illegalPaths.Clear();

        ReadFile(folder, Files[(int)ConnectionType.Any], module._shortestPaths);
        ReadFile(folder, Files[(int)ConnectionType.JumpGate], module._legalPaths);
        ReadFile(folder, Files[(int)ConnectionType.JumpHole], module._illegalPaths);
    }

    internal static List<SystemId>? FindPath(SystemId origin, SystemId destination, ConnectionType type)
    {
        if (GetTable(type) is { } table && table.TryGetValue(origin, out SortedDictionary<SystemId, List<SystemId>>? paths) &&
            paths.TryGetValue(destination, out List<SystemId>? path))
        {
            return path;
        }
        return null;
    }

    internal static ObjectId FindJump(SystemId system, SystemId next, ConnectionType type)
    {
        if (!system.IsValid || !next.IsValid)
        {
            return ObjectId.None;
        }

        StarSystems.ConnectionEnumerator connections = new();
        if (StarSystems.EnumerateConnections(system, connections, type))
        {
            for (uint connectionIndex = 0; connectionIndex < connections.Count; connectionIndex++)
            {
                if (connections.DestinationSystems[connectionIndex] == next)
                {
                    return connections.Gates[connectionIndex];
                }
            }
        }
        return ObjectId.None;
    }

    internal static int FindConnection(SystemId system, ObjectId jump, StarSystems.ConnectionEnumerator connections)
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
