#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Hash)]
pub struct CollisionGroup {
    pub value: u32,
}

impl CollisionGroup {
    pub const NONE: CollisionGroup = CollisionGroup { value: 0 };

    pub const fn new(value: u32) -> CollisionGroup {
        CollisionGroup { value }
    }
}
