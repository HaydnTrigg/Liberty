#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum IntroReturnMode {
    #[default]
    None = 0,
    Characters = 1,
    Respawn = 2,
    ServerList = 3,
}
