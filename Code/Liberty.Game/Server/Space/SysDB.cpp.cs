
namespace Liberty.Game.Server;
using static Liberty.Game.Server.SysDB_cpp;

public static partial class SysDB
{
    public static void Startup(uint arg0)
    {
        for (Universe.ISystem? system = Universe.GetFirstSystem(); system != null; system = Universe.GetNextSystem())
        {
            StdPair<StdMap<uint, StarSystem>.Iterator, bool> result = SysMap.insert(new StdPair<uint, StarSystem>(system.get_id(), CopyOfNewSystem()));
            result.first.Value.second.set_system(system.get_id());
        }
    }

    public static void Shutdown()
    {
        foreach (ref var entry in SysMap)
        {
            if (entry.second.started)
            {
                entry.second.shutdown();
            }
        }
        for (var it = SysMap.rbegin(); it != SysMap.rend(); ++it)
        {
            it.Value.second.Delete();
        }
        SysMap.clear();
        globalSolarMap.Clear();
        globalNonSolarMap.Clear();
    }

    public static void Update(float delta)
    {
        if (!SinglePlayer())
        {
            AnimDB.Update(delta);
        }

        StdVector<uint> updated = new();
        for (PlayerData? player = Players.traverse_active(null); player != null; player = Players.traverse_active(player))
        {
            if (Std.find(updated.begin(), updated.end(), player.system) != updated.end())
            {
                continue;
            }

            StdMap<uint, StarSystem>.Iterator it = SysMap.find(player.system);
            if (it != SysMap.end())
            {
                it.Value.second.update(delta);
            }
            updated.push_back(player.system);
        }
    }
}

internal static partial class SysDB_cpp
{
    internal static StarSystem CopyOfNewSystem()
    {
        StarSystem system = new();
        system.ships = system.ships.Clone();
        system.loot = system.loot.Clone();
        system.solars = system.solars.Clone();
        system.guided = system.guided.Clone();
        system.bullets = system.bullets.Clone();
        system.mines = system.mines.Clone();
        system.counterMeasures = system.counterMeasures.Clone();
        system.asteroids = system.asteroids.Clone();
        system.active = system.active.Clone();
        system.dead = system.dead.Clone();
        return system;
    }
}
