#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum GcsEventKind {
    #[default]
    StationHail = 0,
    Docking = 1,
    Launch = 2,
    PlayerHail = 3,
    Damage = 4,
    Kill = 5,
    Insights = 6,
    Engage = 7,
    AllClear = 8,
    NoEngagement = 9,
    Help = 10,
    CombatDrift = 11,
    Flight = 12,
    FriendlyFire = 13,
    NewLeader = 14,
    ScanAnnounced = 15,
    ScanNothingFound = 16,
    ScanCargoFound = 17,
    ScanCargoDropped = 18,
    ScanRefused = 19,
    ScanAngry = 20,
    ScanSilent = 21,
    ScanCargoLost = 22,
    Chatter = 23,
}
