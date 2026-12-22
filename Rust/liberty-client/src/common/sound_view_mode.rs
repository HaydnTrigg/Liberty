#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum SoundViewMode {
    #[default]
    None = 0,
    Outside = 1,
    Cockpit = 2,
    CutScene = 3,
}
