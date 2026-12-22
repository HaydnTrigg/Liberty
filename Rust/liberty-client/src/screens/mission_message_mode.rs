#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum MissionMessageMode {
    #[default]
    None = 0,
    Scan = 1,
    Popup = 2,
}
