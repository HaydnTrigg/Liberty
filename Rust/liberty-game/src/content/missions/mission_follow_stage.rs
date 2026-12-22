#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(u32)]
pub enum MissionFollowStage {
    #[default]
    NotJumping = 0,
    JoinsPlayerAfterJump = 1,
    JumpsInAfterPlayer = 2,
}
