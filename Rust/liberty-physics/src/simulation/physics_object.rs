use std::rc::Rc;

use crate::simulation::*;

pub type PhysicsObject = RealObject;

impl RealObject {
    pub fn to_polygon(&self) -> Rc<RealObject> {
        self.rc()
    }

    pub fn to_real(&self) -> Rc<RealObject> {
        self.rc()
    }

    pub fn to_ball(&self) -> Rc<RealObject> {
        self.rc()
    }

    pub fn base_delete(&self) {
        if let Some(father_cluster) = self.father_cluster.get() {
            father_cluster.remove_object(self);
        }
    }
}
