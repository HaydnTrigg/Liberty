#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum PauseAction {
    #[default]
    None = 0,
    Resume = 1,
    Save = 2,
    Load = 3,
    Options = 4,
    Quit = 5,
    SelectCharacter = 6,
    LeaveServer = 7,
}
