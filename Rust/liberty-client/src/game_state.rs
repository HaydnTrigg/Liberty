#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum GameState {
    #[default]
    None = 0,
    Quit = 1,
    Space = 2,
    Base = 3,
    RefreshBase = 4,
    Launch = 5,
    Intro = 6,
    Character = 7,
    Briefing = 8,
}
