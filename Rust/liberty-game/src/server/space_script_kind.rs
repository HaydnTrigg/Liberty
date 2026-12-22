#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum SpaceScriptKind {
    #[default]
    None = 0,
    AtObject = 1,
    Offset = 2,
}
