
namespace Liberty.Game.Content;
using static Liberty.Game.Content.ComputePaths_cpp;

public static partial class Globals
{
    internal static bool ComputeSystemPaths_computed = false;

    public static void ComputeSystemPaths(bool save)
    {
        if (ComputeSystemPaths_computed)
        {
            return;
        }

        GetSystemPathTable((int)CONNECTION_JUMP_HOLE)!.clear();
        GetSystemPathTable((int)CONNECTION_JUMP_GATE)!.clear();
        GetSystemPathTable((int)CONNECTION_ANY)!.clear();
        ComputeSystemPaths_computed = true;

        StdVector<uint> systems = new();
        foreach (ref StdPair<uint, SystemInfo> system in GetSystemInfos())
        {
            systems.push_back(system.first);
        }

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
    internal static void GetConnectedSystems(uint system, StdList<uint> systems, int type)
    {
        Pub.System.ConnectionEnumerator connections = new();
        if (Pub.System.EnumerateConnections(system, connections, (ConnectionType)type) != 0)
        {
            return;
        }

        for (uint i = 0; i < connections.count; i++)
        {
            if (!IsGateLocked(ALL_OBJECTS, connections.@object[i]))
            {
                systems.push_back(connections.system[i]);
            }
        }
    }

    internal static void GetShortestPath(StdList<StdList<uint>> paths, StdList<uint> path)
    {
        int shortest = -1;
        foreach (StdList<uint> it in paths)
        {
            int length = it.size();
            if (shortest == -1 || shortest > length)
            {
                path.CopyFrom(it);
                shortest = length;
            }
        }
    }

    internal static void ComputeTable(StdVector<uint> systems, int type)
    {
        StdMap<uint, StdMap<uint, StdList<uint>>> table = GetSystemPathTable(type)!;
        foreach (uint system in systems)
        {
            StdList<StdList<uint>> queue = new();
            StdList<uint> neighbours = new();
            GetConnectedSystems(system, neighbours, type);
            foreach (uint neighbour in neighbours)
            {
                StdList<uint> path = new();
                path.push_back(system);
                path.push_back(neighbour);
                queue.push_back(path);
            }

            while (!queue.empty())
            {
                StdList<uint> path = new();
                GetShortestPath(queue, path);
                uint last = path.back();
                queue.remove_if(item => SamePath(item, path));

                if (GetSystemInfo(last) == null)
                {
                    continue;
                }

                StdMap<uint, StdList<uint>> paths = table[system];
                StdList<uint> self = new();
                self.push_back(system);
                paths.insert(new StdPair<uint, StdList<uint>>(system, self));

                int length = GetPathLength(system, last, type);
                if (length >= 0 && length <= path.size())
                {
                    continue;
                }

                paths[last].CopyFrom(path);

                StdList<uint> next = new();
                GetConnectedSystems(last, next, type);
                foreach (uint neighbour in next)
                {
                    StdList<uint> longer = path.Clone();
                    longer.push_back(neighbour);
                    queue.push_back(longer);
                }
            }
        }
    }

    internal static string? GetSystemName(StdMap<uint, string> names, uint system)
    {
        StdMap<uint, string>.Iterator it = names.find(system);
        return it != names.end() ? it.Value.second : "";
    }

    internal static void WriteSystemPaths(CFile? file, StdMap<uint, StdMap<uint, StdList<uint>>> table, StdMap<uint, string> names)
    {
        foreach (ref StdPair<uint, StdMap<uint, StdList<uint>>> start in table)
        {
            CFile.fprintf(file!, "[SystemConnections]\n\n");
            foreach (ref StdPair<uint, StdList<uint>> path in start.second)
            {
                string? to = GetSystemName(names, path.first);
                string? from = GetSystemName(names, start.first);
                CFile.fprintf(file!, "Path = %s, %s", from, to);
                foreach (uint system in path.second)
                {
                    CFile.fprintf(file!, ", %s", GetSystemName(names, system));
                }
                CFile.fprintf(file!, "\n");
            }
            CFile.fprintf(file!, "\n");
        }
    }

    internal static void SaveSystemPaths()
    {
        StdMap<uint, string> names = new();
        using INI_Reader ini = new();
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
                    string nickname = Text.Fit(ini.get_value_string(0), 16 - 1);
                    uint id = 0;
                    Pub.GetSystemID(ref id, nickname);
                    names.insert(new StdPair<uint, string>(id, nickname));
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
            string path = CRuntime._makepath(null, folder, SYSTEM_PATH_FILES[type], null);
            CFile? file = CFile.fopen(path, "wt");
            if (file != null)
            {
                WriteSystemPaths(file, GetSystemPathTable(type)!, names);
                CFile.fclose(file);
            }
        }
    }

    internal static bool SamePath(StdList<uint> left, StdList<uint> right)
    {
        if (left.size() != right.size())
        {
            return false;
        }
        StdList<uint>.Iterator r = right.begin();
        foreach (uint system in left)
        {
            if (system != r.Value)
            {
                return false;
            }
            ++r;
        }
        return true;
    }
}
