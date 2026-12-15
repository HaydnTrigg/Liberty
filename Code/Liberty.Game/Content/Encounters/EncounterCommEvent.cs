namespace Liberty.Game.Content.Encounters;

public enum EncounterCommEvent
{
    None,

    InSpaceInSystem,
    InSpaceNotInSystem,
    PlayerInPreBattleSpawnRange,
    SuccessKilledAllGoingToMain,
    SuccessNotKilledAllGoingToMain,
    PlayerInMainBattleSolarSpawnRange,
    PlayerInMainBattleShipSpawnRange,
    FirstFriendlySpawn,
    FirstDefensiveShipSpawn,
    FirstBigShipSpawn,
    LeftCombatArea,
    ReenteredCombatArea,
    GlobalSuccess,
    GlobalFailCombatRange,
    GlobalFailDestroyedCriticalLoot,
    GlobalFailOther,
}
