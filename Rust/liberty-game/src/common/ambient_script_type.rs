#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum AmbientScriptType {
    #[default]
    None = 0,
    Ambient = 1,
    Traffic = 2,
    OneShot = 3,
}
