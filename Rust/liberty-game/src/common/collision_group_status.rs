#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum CollisionGroupStatus {
    #[default]
    Alive = 0,
    Dead = 1,
    Destroyed = 2,
}
