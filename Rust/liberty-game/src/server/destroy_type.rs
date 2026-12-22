#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(u8)]
pub enum DestroyType {
    #[default]
    Vanish = 0,
    Fuse = 1,
    Tractored = 2,
}
