#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(u32)]
pub enum SoundPersistence {
    #[default]
    None = 0,
    Space = 1,
    Gameflow = 2,
}
