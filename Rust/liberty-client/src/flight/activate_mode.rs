#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ActivateMode {
    #[default]
    Off = 0,
    On = 1,
    Toggle = 2,
    Alone = 3,
    AllAlike = 4,
}
