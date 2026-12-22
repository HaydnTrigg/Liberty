#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum MissionFailureReason {
    #[default]
    None = 0,
    Aborted = 1,
    PlayerDied = 2,
    GroupLivesExhausted = 3,
    CargoDestroyed = 4,
    EscapePodDestroyed = 5,
    DestroyTargetAbandoned = 6,
    TractorTargetAbandoned = 7,
    EscapePodAbandoned = 8,
    EscapePodDestroyedInTransit = 9,
    EscapePodAtWrongBase = 10,
    RanFromBattle = 11,
    GroupRanFromBattle = 12,
    DockedDuringBattle = 13,
    LeftGame = 14,
}
