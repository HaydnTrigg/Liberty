#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum SceneStringId {
    #[default]
    Greet = 0,
    Walkup = 1,
    Action = 2,
    Offer = 3,
    Decision = 4,
    Accept = 5,
    Decline = 6,
}
