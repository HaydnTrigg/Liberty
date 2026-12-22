#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum GameEnvironmentKind {
    #[default]
    Space = 0,
    Base = 1,
    Intro = 2,
    MissionBriefing = 3,
}
