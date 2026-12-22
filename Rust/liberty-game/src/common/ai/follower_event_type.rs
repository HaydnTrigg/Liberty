#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum FollowerEventType {
    #[default]
    AllFollowers = 0,
    OneFollower = 1,
}
