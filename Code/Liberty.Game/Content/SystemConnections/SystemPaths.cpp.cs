
namespace Liberty.Game.Content;
using static Liberty.Game.Content.SystemPaths_cpp;

public static partial class Globals
{
    public static StdMap<uint, StdMap<uint, StdList<uint>>>? GetSystemPathTable(int type)
    {
        switch (type)
        {
            case (int)CONNECTION_ANY:
                return s_shortest_paths;
            case (int)CONNECTION_JUMP_GATE:
                return s_legal_paths;
            case (int)CONNECTION_JUMP_HOLE:
                return s_illegal_paths;
            default:
                return null;
        }
    }

    public static void InitSystemPaths()
    {
        string folder = "";
        string file = "";

        global::Liberty.Files.FileSystems.FileSystem? data = Pub.GetDataPath();
        file = CRuntime._makepath(null, "Universe", SYSTEM_PATH_FILES[(int)CONNECTION_ANY], null);
        if (data!.GetAttributes(file) != global::Liberty.Files.FileSystems.FileSystem.InvalidValue)
        {
            string directory = Text.Fit(data.GetFileName(), CRuntime.MAX_PATH - 1);
            folder = CRuntime._makepath(null, directory, "Universe", null);
            LoadSystemPaths(folder);
            return;
        }

        if (GetUserLocalDataPath(ref folder))
        {
            file = CRuntime._makepath(null, folder, SYSTEM_PATH_FILES[(int)CONNECTION_ANY], null);
            if (global::System.IO.Path.Exists(file))
            {
                LoadSystemPaths(folder);
                return;
            }
        }

        ComputeSystemPaths(true);
    }

    public static int GetPathLength(uint from, uint to, int type)
    {
        StdList<uint>? path = FindSystemPath(from, to, type);
        return path != null ? path.size() : -1;
    }

    public static StdList<uint> GetSystemPath(uint from, uint to, int type)
    {
        StdList<uint>? path = FindSystemPath(from, to, type);
        return path != null ? path.Clone() : new StdList<uint>();
    }

    public static uint GetNextJump(uint from, uint to, int type)
    {
        StdList<uint> path = GetSystemPath(from, to, type);
        uint next = 0;
        if (path.size() > 1)
        {
            StdList<uint>.Iterator second = path.begin();
            ++second;
            next = second.Value;
        }
        return FindJump(from, next, type);
    }

    public static int GetJumpPosition(uint system, uint jump, ref Vector position)
    {
        Pub.System.ConnectionEnumerator connections = new();
        int index = FindConnection(system, jump, connections);
        if (index < 0)
        {
            return -2;
        }
        position = connections.position[index];
        return 0;
    }

    public static int GetJumpDestination(uint system, uint jump, ref uint destination)
    {
        Pub.System.ConnectionEnumerator connections = new();
        int index = FindConnection(system, jump, connections);
        if (index < 0)
        {
            return -2;
        }
        destination = connections.system[index];
        return 0;
    }
}

internal static partial class SystemPaths_cpp
{
    internal static StdMap<uint, StdMap<uint, StdList<uint>>> s_shortest_paths = new(NewSystemPaths);
    internal static StdMap<uint, StdMap<uint, StdList<uint>>> s_legal_paths = new(NewSystemPaths);
    internal static StdMap<uint, StdMap<uint, StdList<uint>>> s_illegal_paths = new(NewSystemPaths);

    internal static StdMap<uint, StdList<uint>> NewSystemPaths()
    {
        return new StdMap<uint, StdList<uint>>(() => new StdList<uint>());
    }

    internal static void ReadSystemPaths(INI_Reader ini, StdMap<uint, StdMap<uint, StdList<uint>>> table)
    {
        uint from = 0;
        uint to = 0;
        StdList<uint> path = new();
        StdMap<uint, StdList<uint>> paths = NewSystemPaths();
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
                    path.push_back(system);
                }
            }

            paths.insert(new StdPair<uint, StdList<uint>>(to, path.Clone()));
            path.clear();
        }

        if (!IsNullID(from))
        {
            table.insert(new StdPair<uint, StdMap<uint, StdList<uint>>>(from, paths));
        }
    }

    internal static void ReadSystemPathFile(string? folder, string? file, StdMap<uint, StdMap<uint, StdList<uint>>> table)
    {
        string path = CRuntime._makepath(null, folder, file, null);
        using INI_Reader ini = new();
        ini.open(path, false);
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
        s_shortest_paths.clear();
        s_legal_paths.clear();
        s_illegal_paths.clear();

        ReadSystemPathFile(folder, SYSTEM_PATH_FILES[(int)CONNECTION_ANY], s_shortest_paths);
        ReadSystemPathFile(folder, SYSTEM_PATH_FILES[(int)CONNECTION_JUMP_GATE], s_legal_paths);
        ReadSystemPathFile(folder, SYSTEM_PATH_FILES[(int)CONNECTION_JUMP_HOLE], s_illegal_paths);
    }

    internal static StdList<uint>? FindSystemPath(uint from, uint to, int type)
    {
        StdMap<uint, StdMap<uint, StdList<uint>>>? table = GetSystemPathTable(type);
        if (table == null)
        {
            return null;
        }

        StdMap<uint, StdMap<uint, StdList<uint>>>.Iterator start = table.find(from);
        if (start == table.end())
        {
            return null;
        }

        StdMap<uint, StdList<uint>>.Iterator path = start.Value.second.find(to);
        return path != start.Value.second.end() ? path.Value.second : null;
    }

    internal static uint FindJump(uint system, uint next, int type)
    {
        if (IsNullID(system) || IsNullID(next))
        {
            return 0;
        }

        Pub.System.ConnectionEnumerator connections = new();
        if (Pub.System.EnumerateConnections(system, connections, (ConnectionType)type) == 0)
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
        if (Pub.System.EnumerateConnections(system, connections, CONNECTION_ANY) == 0)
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
