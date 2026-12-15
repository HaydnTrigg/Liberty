namespace Liberty.Game.Content;

public enum MissionFailureReason
{
    None,

    Aborted,

    PlayerDied,

    GroupLivesExhausted,

    CargoDestroyed,

    EscapePodDestroyed,

    DestroyTargetAbandoned,

    TractorTargetAbandoned,

    EscapePodAbandoned,

    EscapePodDestroyedInTransit,

    EscapePodAtWrongBase,

    RanFromBattle,

    GroupRanFromBattle,

    DockedDuringBattle,

    LeftGame,
}
