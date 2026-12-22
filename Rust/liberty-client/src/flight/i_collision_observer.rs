use liberty_game::common::PhysicsSystemCollisionEvent;
use std::any::Any;
use std::rc::Rc;

pub trait ICollisionObserver: Any {
    fn begin(&self);
    fn observe(&self, collision: &Rc<PhysicsSystemCollisionEvent>);
}
