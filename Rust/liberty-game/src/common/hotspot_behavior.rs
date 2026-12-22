#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum HotspotBehavior {
    #[default]
    None = 0,
    ExitDoor = 1,
    NewsVendor = 2,
    MissionVendor = 3,
    Launch = 4,
    StartDealer = 5,
    FrontDesk = 6,
    StartShipDealer = 7,
    StartEquipDealer = 8,
    MoveRight = 9,
    MoveLeft = 10,
    VirtualRoom = 11,
    Repair = 12,
}
