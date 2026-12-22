#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ListKind {
    #[default]
    All = 0,
    Folders = 1,
    Files = 2,
}
