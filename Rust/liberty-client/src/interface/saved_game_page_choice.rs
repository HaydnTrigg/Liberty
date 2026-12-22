#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum SavedGamePageChoice {
    None = -1,
    #[default]
    MainMenu = 0,
    Load = 1,
}
