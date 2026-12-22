use std::any::Any;

pub trait IPhysicsObjectUser: Any {
    fn has_part(&self, part: u32) -> bool;
}
