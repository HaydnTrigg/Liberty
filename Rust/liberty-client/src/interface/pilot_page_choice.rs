#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum PilotPageChoice {
    Back = -1,
    #[default]
    None = 0,
    Created = 1,
    Failed = 2,
}
