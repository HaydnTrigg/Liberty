#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum PotionStage {
    #[default]
    Waiting = 0,
    Using = 1,
    Pausing = 2,
}
