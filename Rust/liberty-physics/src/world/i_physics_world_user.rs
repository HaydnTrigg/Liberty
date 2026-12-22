use std::any::Any;
use std::rc::Rc;

use crate::world::{IPhysicsObjectUser, PhysicsCollision, PhysicsObjectEvent};

pub trait IPhysicsWorldUser: Any {
    fn can_collide(
        &self,
        first: Option<&Rc<dyn IPhysicsObjectUser>>,
        second: Option<&Rc<dyn IPhysicsObjectUser>>,
    ) -> bool;

    fn object_changed(
        &self,
        user: Option<&Rc<dyn IPhysicsObjectUser>>,
        object_event: PhysicsObjectEvent,
    );

    fn collided(&self, collision: &PhysicsCollision);
}
