#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, PartialOrd, Ord, Hash)]
pub enum ThornState {
    #[default]
    Invalid,
    Ready,
    Stopped,
    Complete,
    Playing,
    Looping,
}
