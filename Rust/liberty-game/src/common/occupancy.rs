#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum Occupancy {
    None = -1,
    #[default]
    Npc = 0,
    Player = 1,
    OtherPlayer = 2,
}
