#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(u8)]
pub enum LoginResponseCode {
    #[default]
    Banned = 0,
    InUse = 1,
    NoPlayer = 2,
    Accepted = 3,
    None = 4,
    NoFolder = 5,
    Locked = 6,
}
