
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.IO;
using static Liberty.Game.Content.SystemPaths_cpp;

public static partial class Globals
{
    public static SortedDictionary<uint, SortedDictionary<uint, List<uint>>>? GetSystemPathTable(int type)
    {
        switch (type)
        {
            case (int)CONNECTION_ANY:
                return ContentModule.Current.s_shortest_paths;
            case (int)CONNECTION_JUMP_GATE:
                return ContentModule.Current.s_legal_paths;
            case (int)CONNECTION_JUMP_HOLE:
                return ContentModule.Current.s_illegal_paths;
            default:
                return null;
        }
    }

    public static void InitSystemPaths()
    {
        string folder = "";
        string file = "";

        global::Liberty.Files.FileSystems.FileSystem? table_file = Pub.GetDataPath();
        file = Path.Combine("Universe", SYSTEM_PATH_FILES[(int)CONNECTION_ANY]);
        if (table_file!.GetAttributes(file) != global::Liberty.Files.FileSystems.FileSystem.InvalidValue)
        {
            folder = Path.Combine(table_file.GetFileName(), "Universe");
            LoadSystemPaths(folder);
            return;
        }

        if (GetUserLocalDataPath(ref folder))
        {
            file = Path.Combine(folder, SYSTEM_PATH_FILES[(int)CONNECTION_ANY]);
            if (Path.Exists(file))
            {
                LoadSystemPaths(folder);
                return;
            }
        }

        ComputeSystemPaths(true);
    }

    public static int GetPathLength(uint from, uint to, int type)
    {
        return FindSystemPath(from, to, type)?.Count ?? -1;
    }

    public static List<uint> GetSystemPath(uint from, uint to, int type)
    {
        List<uint>? path = FindSystemPath(from, to, type);
        return path != null ? new List<uint>(path) : new List<uint>();
    }

    public static uint GetNextJump(uint from, uint to, int type)
    {
        List<uint>? path = FindSystemPath(from, to, type);
        uint next = path != null && path.Count > 1 ? path[1] : 0;
        return FindJump(from, next, type);
    }

    public static void GetJumpPosition(uint system, uint jump, ref Vector position)
    {
        Pub.System.ConnectionEnumerator connections = new();
        int index = FindConnection(system, jump, connections);
        if (index < 0)
        {
            return;
        }
        position = connections.position[index];
    }

    public static bool GetJumpDestination(uint system, uint jump, ref uint destination)
    {
        Pub.System.ConnectionEnumerator connections = new();
        int index = FindConnection(system, jump, connections);
        if (index < 0)
        {
            return false;
        }
        destination = connections.system[index];
        return true;
    }
}

internal static partial class SystemPaths_cpp
{

    internal static void ReadSystemPaths(INI_Reader ini, SortedDictionary<uint, SortedDictionary<uint, List<uint>>> table)
    {
        uint from = 0;
        uint to = 0;
        List<uint> path = new();
        SortedDictionary<uint, List<uint>> paths = new();
        while (ini.read_value())
        {
            if (ini.is_value("Path"))
            {
                Pub.GetSystemID(ref from, ini.get_value_string(0));
                Pub.GetSystemID(ref to, ini.get_value_string(1));
                for (uint i = 2; !ini.is_value_empty(i); i++)
                {
                    uint system = 0;
                    Pub.GetSystemID(ref system, ini.get_value_string(i));
                    path.Add(system);
                }
            }

            paths.TryAdd(to, path);
            path = new List<uint>();
        }

        if (!IsNullID(from))
        {
            table.TryAdd(from, paths);
        }
    }

    internal static void ReadSystemPathFile(string? folder, string? file, SortedDictionary<uint, SortedDictionary<uint, List<uint>>> table)
    {
        string path = Path.Combine(folder!, file!);
        INI_Reader ini = new();
        ini.open(path);
        while (ini.read_header())
        {
            if (ini.is_header("SystemConnections"))
            {
                ReadSystemPaths(ini, table);
            }
        }
        ini.close();
    }

    internal static void LoadSystemPaths(string? folder)
    {
        ContentModule module = ContentModule.Current;
        module.s_shortest_paths.Clear();
        module.s_legal_paths.Clear();
        module.s_illegal_paths.Clear();

        ReadSystemPathFile(folder, SYSTEM_PATH_FILES[(int)CONNECTION_ANY], module.s_shortest_paths);
        ReadSystemPathFile(folder, SYSTEM_PATH_FILES[(int)CONNECTION_JUMP_GATE], module.s_legal_paths);
        ReadSystemPathFile(folder, SYSTEM_PATH_FILES[(int)CONNECTION_JUMP_HOLE], module.s_illegal_paths);
    }

    internal static List<uint>? FindSystemPath(uint from, uint to, int type)
    {
        if (GetSystemPathTable(type) is { } table && table.TryGetValue(from, out SortedDictionary<uint, List<uint>>? paths) &&
            paths.TryGetValue(to, out List<uint>? path))
        {
            return path;
        }
        return null;
    }

    internal static uint FindJump(uint system, uint next, int type)
    {
        if (IsNullID(system) || IsNullID(next))
        {
            return 0;
        }

        Pub.System.ConnectionEnumerator connections = new();
        if (Pub.System.EnumerateConnections(system, connections, (ConnectionType)type))
        {
            for (uint i = 0; i < connections.count; i++)
            {
                if (connections.system[i] == next)
                {
                    return connections.@object[i];
                }
            }
        }
        return 0;
    }

    internal static int FindConnection(uint system, uint jump, Pub.System.ConnectionEnumerator connections)
    {
        if (Pub.System.EnumerateConnections(system, connections, CONNECTION_ANY))
        {
            for (uint i = 0; i < connections.count; i++)
            {
                if (connections.@object[i] == jump)
                {
                    return (int)i;
                }
            }
        }
        return -1;
    }
}

public sealed partial class ContentModule
{
    internal readonly SortedDictionary<uint, SortedDictionary<uint, List<uint>>> s_shortest_paths = new();
    internal readonly SortedDictionary<uint, SortedDictionary<uint, List<uint>>> s_legal_paths = new();
    internal readonly SortedDictionary<uint, SortedDictionary<uint, List<uint>>> s_illegal_paths = new();
}
