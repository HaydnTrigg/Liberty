#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ZoneMode {
    #[default]
    KeepIn = 0,
    KeepOut = 1,
    Clear = 2,
}
