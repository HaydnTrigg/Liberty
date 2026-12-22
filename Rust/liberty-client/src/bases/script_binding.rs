#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ScriptBinding {
    #[default]
    None = 0,
    FirstCharacter = 1,
    ByName = 2,
}
