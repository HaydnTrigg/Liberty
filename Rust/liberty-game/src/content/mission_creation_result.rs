#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum MissionCreationResult {
    #[default]
    Created = 0,
    NoEnemyFaction = 1,
    NoEncounter = 2,
    NoZone = 3,
}
