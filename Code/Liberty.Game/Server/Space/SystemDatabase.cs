using Liberty.Game.Server.Players;

namespace Liberty.Game.Server.Space;

public static class SystemDatabase
{
    public const uint SolarIdBit = 0x80000000;

    public static void Startup()
    {
        global::System.Collections.Generic.SortedDictionary<uint, StarSystem> systems = ServerModule.Current._systemMap;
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
        foreach (StarSystem system in global::System.Linq.Enumerable.Reverse(module._systemMap.Values))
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

        global::System.Collections.Generic.HashSet<uint> updated = new();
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
        system.Ships = system.Ships.Clone();
        system.Loot = system.Loot.Clone();
        system.Solars = system.Solars.Clone();
        system.Guided = system.Guided.Clone();
        system.Bullets = system.Bullets.Clone();
        system.Mines = system.Mines.Clone();
        system.CounterMeasures = system.CounterMeasures.Clone();
        system.Asteroids = system.Asteroids.Clone();
        system.Active = system.Active.Clone();
        system.Dead = system.Dead.Clone();
        return system;
    }
}
