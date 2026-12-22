#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ScriptedState {
    #[default]
    Own = 0,
    Taken = 1,
    Released = 2,
}
