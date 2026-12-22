#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum EncounterCommReceiver {
    #[default]
    None = 0,
    Base = 1,
    BigSolar = 2,
    BigShip = 3,
    DefensiveShip = 4,
    FriendlyShip = 5,
    Player = 6,
    AllPlayers = 7,
    PlayersInRange = 8,
    PlayersOutOfRange = 9,
    PlayersInSystem = 10,
    PlayersOutOfSystem = 11,
}
