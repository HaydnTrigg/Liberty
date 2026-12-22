#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum EncounterTextParameter {
    #[default]
    None = 0,
    OfferGroup = 1,
    HostileGroup = 2,
    BigSolar = 3,
    OtherSolar = 4,
    CriticalLoot = 5,
    TargetFullName = 6,
    RewardMoney = 7,
    FactionReward = 8,
    FactionHit = 9,
    TimeToReturnToBattle = 10,
    MissionDifficulty = 11,
    OfferBase = 12,
    TargetZone = 13,
    TargetSystem = 14,
}
