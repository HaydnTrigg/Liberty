use std::any::Any;
use std::rc::Rc;

use crate::world::IPhysicsObjectUser;

pub trait IPhysicsPhantomUser: Any {
    fn object_entered(&self, user: &Rc<dyn IPhysicsObjectUser>);

    fn object_left(&self, user: &Rc<dyn IPhysicsObjectUser>);
}
