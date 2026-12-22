#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ScriptFleeKind {
    #[default]
    Position = 0,
    Object = 1,
    Clear = 2,
}
