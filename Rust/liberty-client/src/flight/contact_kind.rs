#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ContactKind {
    None = -1,
    #[default]
    Ship = 0,
    Planet = 1,
    Station = 2,
    Objective = 3,
    Waypoint = 4,
    Battleship = 5,
    JumpGate = 6,
    TradeLane = 7,
    Freighter = 8,
    Transport = 9,
    Nomad = 10,
    Loot = 11,
    WeaponsPlatform = 12,
    Depot = 13,
    Player = 14,
    GroupPlayer = 15,
}
