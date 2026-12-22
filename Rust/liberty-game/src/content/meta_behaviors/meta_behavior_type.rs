#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum MetaBehaviorType {
    #[default]
    None = 0,
    Nothing = 1,
    Trade = 2,
    PatrolPath = 3,
    Wander = 4,
    GotoGuide = 5,
    DockGuide = 6,
    PatrolGuide = 7,
}
