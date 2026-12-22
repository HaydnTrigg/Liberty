#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Hash)]
pub enum PhysicsObjectEvent {
    #[default]
    Revived = 0,
    Frozen = 1,
    Deleted = 2,
}
