using System.Collections.Immutable;

namespace Liberty.Game.Content.Encounters;

public static class EncounterCommEvent
{
    public const int InSpaceInSystem = 1;
    public const int InSpaceNotInSystem = 2;
    public const int PlayerInPreBattleSpawnRange = 3;
    public const int SuccessKilledAllGoingToMain = 4;
    public const int SuccessNotKilledAllGoingToMain = 5;
    public const int PlayerInMainBattleSolarSpawnRange = 6;
    public const int PlayerInMainBattleShipSpawnRange = 7;
    public const int FirstFriendlySpawn = 8;
    public const int FirstDefensiveShipSpawn = 9;
    public const int FirstBigShipSpawn = 10;
    public const int LeftCombatArea = 11;
    public const int ReenteredCombatArea = 12;
    public const int GlobalSuccess = 13;
    public const int GlobalFailCombatRange = 14;
    public const int GlobalFailDestroyedCriticalLoot = 15;
    public const int GlobalFailOther = 16;

    public static readonly ImmutableArray<NamedValue> Names =
    [
        new NamedValue { Name = "NONE", Value = 0 },
        new NamedValue { Name = "IN_SPACE_IN_SYSTEM", Value = EncounterCommEvent.InSpaceInSystem },
        new NamedValue { Name = "IN_SPACE_NOT_IN_SYSTEM", Value = EncounterCommEvent.InSpaceNotInSystem },
        new NamedValue { Name = "LEFT_COMBAT_AREA", Value = EncounterCommEvent.LeftCombatArea },
        new NamedValue { Name = "REENTERED_COMBAT_AREA", Value = EncounterCommEvent.ReenteredCombatArea },
        new NamedValue { Name = "GLOBAL_SUCCESS", Value = EncounterCommEvent.GlobalSuccess },
        new NamedValue { Name = "GLOBAL_FAIL_COMBAT_RANGE", Value = EncounterCommEvent.GlobalFailCombatRange },
        new NamedValue { Name = "GLOBAL_FAIL_DESTROYED_CRITICAL_LOOT", Value = EncounterCommEvent.GlobalFailDestroyedCriticalLoot },
        new NamedValue { Name = "GLOBAL_FAIL_OTHER", Value = EncounterCommEvent.GlobalFailOther },
        new NamedValue { Name = "PLAYER_IN_PRE_BATTLE_SPAWN_RANGE", Value = EncounterCommEvent.PlayerInPreBattleSpawnRange },
        new NamedValue { Name = "SUCCESS_KILLED_ALL_GOING_TO_MAIN", Value = EncounterCommEvent.SuccessKilledAllGoingToMain },
        new NamedValue { Name = "SUCCESS_NOT_KILLED_ALL_GOING_TO_MAIN", Value = EncounterCommEvent.SuccessNotKilledAllGoingToMain },
        new NamedValue { Name = "PLAYER_IN_MAIN_BATTLE_SOLAR_SPAWN_RANGE", Value = EncounterCommEvent.PlayerInMainBattleSolarSpawnRange },
        new NamedValue { Name = "PLAYER_IN_MAIN_BATTLE_SHIP_SPAWN_RANGE", Value = EncounterCommEvent.PlayerInMainBattleShipSpawnRange },
        new NamedValue { Name = "FIRST_FRIENDLY_SPAWN", Value = EncounterCommEvent.FirstFriendlySpawn },
        new NamedValue { Name = "FIRST_BIG_SHIP_SPAWN", Value = EncounterCommEvent.FirstBigShipSpawn },
        new NamedValue { Name = "FIRST_DEFENSIVE_SHIP_SPAWN", Value = EncounterCommEvent.FirstDefensiveShipSpawn },
    ];
}
