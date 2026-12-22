#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum HotspotMouseEvent {
    #[default]
    Enter = 0,
    Leave = 1,
    Click = 2,
}
