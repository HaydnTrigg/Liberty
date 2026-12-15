using System.Collections.Immutable;
using Liberty.Game.Common;

namespace Liberty.Game.Content.Encounters;

internal static class EncounterCommEventNames
{
    internal static readonly ImmutableArray<Archetype.NameValue<EncounterCommEvent>> s_all =
    [
        new() { Name = "NONE", Value = EncounterCommEvent.None },
        new() { Name = "IN_SPACE_IN_SYSTEM", Value = EncounterCommEvent.InSpaceInSystem },
        new() { Name = "IN_SPACE_NOT_IN_SYSTEM", Value = EncounterCommEvent.InSpaceNotInSystem },
        new() { Name = "LEFT_COMBAT_AREA", Value = EncounterCommEvent.LeftCombatArea },
        new() { Name = "REENTERED_COMBAT_AREA", Value = EncounterCommEvent.ReenteredCombatArea },
        new() { Name = "GLOBAL_SUCCESS", Value = EncounterCommEvent.GlobalSuccess },
        new() { Name = "GLOBAL_FAIL_COMBAT_RANGE", Value = EncounterCommEvent.GlobalFailCombatRange },
        new() { Name = "GLOBAL_FAIL_DESTROYED_CRITICAL_LOOT", Value = EncounterCommEvent.GlobalFailDestroyedCriticalLoot },
        new() { Name = "GLOBAL_FAIL_OTHER", Value = EncounterCommEvent.GlobalFailOther },
        new() { Name = "PLAYER_IN_PRE_BATTLE_SPAWN_RANGE", Value = EncounterCommEvent.PlayerInPreBattleSpawnRange },
        new() { Name = "SUCCESS_KILLED_ALL_GOING_TO_MAIN", Value = EncounterCommEvent.SuccessKilledAllGoingToMain },
        new() { Name = "SUCCESS_NOT_KILLED_ALL_GOING_TO_MAIN", Value = EncounterCommEvent.SuccessNotKilledAllGoingToMain },
        new() { Name = "PLAYER_IN_MAIN_BATTLE_SOLAR_SPAWN_RANGE", Value = EncounterCommEvent.PlayerInMainBattleSolarSpawnRange },
        new() { Name = "PLAYER_IN_MAIN_BATTLE_SHIP_SPAWN_RANGE", Value = EncounterCommEvent.PlayerInMainBattleShipSpawnRange },
        new() { Name = "FIRST_FRIENDLY_SPAWN", Value = EncounterCommEvent.FirstFriendlySpawn },
        new() { Name = "FIRST_BIG_SHIP_SPAWN", Value = EncounterCommEvent.FirstBigShipSpawn },
        new() { Name = "FIRST_DEFENSIVE_SHIP_SPAWN", Value = EncounterCommEvent.FirstDefensiveShipSpawn },
    ];
}
