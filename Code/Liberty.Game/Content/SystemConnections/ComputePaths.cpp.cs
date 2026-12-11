
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System;
using static Liberty.Game.Content.ComputePaths_cpp;

public static partial class Globals
{

    public static void ComputeSystemPaths(bool save)
    {
        if (ContentModule.Current.ComputeSystemPaths_computed)
        {
            return;
        }

        GetSystemPathTable((int)CONNECTION_JUMP_HOLE)!.Clear();
        GetSystemPathTable((int)CONNECTION_JUMP_GATE)!.Clear();
        GetSystemPathTable((int)CONNECTION_ANY)!.Clear();
        ContentModule.Current.ComputeSystemPaths_computed = true;

        List<uint> systems = new(GetSystemInfos().Keys);

        ComputeTable(systems, (int)CONNECTION_ANY);
        ComputeTable(systems, (int)CONNECTION_JUMP_GATE);
        ComputeTable(systems, (int)CONNECTION_JUMP_HOLE);

        if (save)
        {
            SaveSystemPaths();
        }
    }
}

internal static partial class ComputePaths_cpp
{
    internal static void GetConnectedSystems(uint system, List<uint> systems, int type)
    {
        Pub.System.ConnectionEnumerator connections = new();
        if (!Pub.System.EnumerateConnections(system, connections, (ConnectionType)type))
        {
            return;
        }

        for (uint i = 0; i < connections.count; i++)
        {
            if (!IsGateLocked(ALL_OBJECTS, connections.@object[i]))
            {
                systems.Add(connections.system[i]);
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
        SortedDictionary<uint, SortedDictionary<uint, List<uint>>> table = GetSystemPathTable(type)!;
        foreach (uint system in systems)
        {
            List<List<uint>> queue = new();
            List<uint> neighbours = new();
            GetConnectedSystems(system, neighbours, type);
            foreach (uint neighbour in neighbours)
            {
                queue.Add([system, neighbour]);
            }

            while (queue.Count > 0)
            {
                List<uint> path = GetShortestPath(queue);
                uint last = path[^1];
                queue.RemoveAll(item => item.SequenceEqual(path));

                if (GetSystemInfo(last) == null)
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
                foreach (uint neighbour in next)
                {
                    queue.Add([.. path, neighbour]);
                }
            }
        }
    }

    internal static string GetSystemName(Dictionary<uint, string> names, uint system)
    {
        return names.GetValueOrDefault(system, "");
    }

    internal static void WriteSystemPaths(TextWriter file, SortedDictionary<uint, SortedDictionary<uint, List<uint>>> table, Dictionary<uint, string> names)
    {
        foreach ((uint start, SortedDictionary<uint, List<uint>> paths) in table)
        {
            file.WriteLine("[SystemConnections]");
            file.WriteLine();
            foreach ((uint destination, List<uint> path) in paths)
            {
                string to = GetSystemName(names, destination);
                string from = GetSystemName(names, start);
                file.Write($"Path = {from}, {to}");
                foreach (uint system in path)
                {
                    file.Write($", {GetSystemName(names, system)}");
                }
                file.WriteLine();
            }
            file.WriteLine();
        }
    }

    internal static void SaveSystemPaths()
    {
        Dictionary<uint, string> names = new();
        INI_Reader ini = new();
        OpenDataIni("Universe\\universe.ini", ini);
        while (ini.read_header())
        {
            if (!ini.is_header("System"))
            {
                continue;
            }
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    string nickname = ini.get_value_string(0)!;
                    uint id = 0;
                    Pub.GetSystemID(ref id, nickname);
                    names.TryAdd(id, nickname);
                }
            }
        }
        ini.close();

        string folder = "";
        if (!GetUserLocalDataPath(ref folder))
        {
            return;
        }
        foreach (int type in new int[] { (int)CONNECTION_ANY, (int)CONNECTION_JUMP_GATE, (int)CONNECTION_JUMP_HOLE })
        {
            string path = Path.Combine(folder, SYSTEM_PATH_FILES[type]);
            try
            {
                using StreamWriter file = new(path, false, Encoding.Latin1) { NewLine = "\r\n" };
                WriteSystemPaths(file, GetSystemPathTable(type)!, names);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}

public sealed partial class ContentModule
{
    internal bool ComputeSystemPaths_computed = false;
}
