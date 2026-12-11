
namespace Liberty.Game.Server;
using static Liberty.Game.Server.SysDB_cpp;

public static partial class SysDB
{
    public static void Startup()
    {
        global::System.Collections.Generic.SortedDictionary<uint, StarSystem> systems = ServerModule.Current.SysMap;
        for (Universe.ISystem? system = Universe.GetFirstSystem(); system != null; system = Universe.GetNextSystem())
        {
            if (!systems.TryGetValue(system.get_id(), out StarSystem? starSystem))
            {
                starSystem = CopyOfNewSystem();
                systems.Add(system.get_id(), starSystem);
            }
            starSystem.set_system(system.get_id());
        }
    }

    public static void Shutdown()
    {
        ServerModule module = ServerModule.Current;
        foreach (StarSystem system in module.SysMap.Values)
        {
            if (system.started)
            {
                system.shutdown();
            }
        }
        foreach (StarSystem system in global::System.Linq.Enumerable.Reverse(module.SysMap.Values))
        {
            system.Delete();
        }
        module.SysMap.Clear();
        module.globalSolarMap.Clear();
        module.globalNonSolarMap.Clear();
    }

    public static void Update(float delta)
    {
        if (!SinglePlayer())
        {
            AnimDB.Update(delta);
        }

        global::System.Collections.Generic.HashSet<uint> updated = new();
        for (PlayerData? player = ServerModule.Current.Players.traverse_active(null); player != null; player = ServerModule.Current.Players.traverse_active(player))
        {
            if (!updated.Add(player.system))
            {
                continue;
            }

            if (ServerModule.Current.SysMap.TryGetValue(player.system, out StarSystem? system))
            {
                system.update(delta);
            }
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
