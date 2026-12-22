#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum NavMapMode {
    None = -1,
    #[default]
    Physical = 0,
    Political = 1,
    Patrol = 2,
    Missions = 3,
    Legend = 4,
    Mineable = 5,
    Infocard = 6,
    Bases = 7,
}
