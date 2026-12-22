#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum GcsHandlerKind {
    #[default]
    Phantom = 0,
    Combat = 1,
    Chatter = 2,
}
