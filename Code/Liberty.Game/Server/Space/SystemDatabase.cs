using System.Collections.Generic;
using System.Linq;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Server.Space;

public static class SystemDatabase
{
    public static void Startup()
    {
        SortedDictionary<SystemId, StarSystem> systems = ServerModule.Current._systemMap;
        for (Universe.StarSystem? system = Universe.GetFirstSystem(); system != null; system = Universe.GetNextSystem())
        {
            if (!systems.TryGetValue(system.GetId(), out StarSystem? starSystem))
            {
                starSystem = CopyOfNewSystem();
                systems.Add(system.GetId(), starSystem);
            }
            starSystem.SetSystem(system.GetId());
        }
    }

    public static void Shutdown()
    {
        ServerModule module = ServerModule.Current;
        foreach (StarSystem system in module._systemMap.Values)
        {
            if (system.Started)
            {
                system.Shutdown();
            }
        }
        foreach (StarSystem system in Enumerable.Reverse(module._systemMap.Values))
        {
            system.Delete();
        }
        module._systemMap.Clear();
        module._globalSolarMap.Clear();
        module._globalNonSolarMap.Clear();
    }

    public static void Update(float delta)
    {
        if (!GameMode.IsSinglePlayer())
        {
            AnimationDatabase.Update(delta);
        }

        HashSet<SystemId> updated = new();
        for (PlayerData? player = ServerModule.Current.Players.NextActivePlayer(null); player != null; player = ServerModule.Current.Players.NextActivePlayer(player))
        {
            if (!updated.Add(player.System))
            {
                continue;
            }

            if (ServerModule.Current._systemMap.TryGetValue(player.System, out StarSystem? system))
            {
                system.Update(delta);
            }
        }
    }

    internal static StarSystem CopyOfNewSystem()
    {
        StarSystem system = new();
        system.Ships = [];
        system.Loot = [];
        system.Solars = [];
        system.Guided = [];
        system.Bullets = [];
        system.Mines = [];
        system.CounterMeasures = [];
        system.Asteroids = [];
        system.Active = [];
        system.Dead = [];
        return system;
    }
}
