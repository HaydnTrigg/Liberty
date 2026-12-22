use std::rc::{Rc, Weak};

use crate::simulation::*;
use crate::utility::*;

pub struct Cluster {
    this: Weak<Cluster>,
    pub environment: WeakLink<PhysicsEnvironment>,
    pub first_child: OptLink<RealObject>,
}

impl Cluster {
    pub fn new(environment: &Rc<PhysicsEnvironment>) -> Rc<Cluster> {
        Rc::new_cyclic(|this| Cluster {
            this: this.clone(),
            environment: WeakLink::new(environment),
            first_child: OptLink::none(),
        })
    }

    pub fn rc(&self) -> Rc<Cluster> {
        self.this.upgrade().unwrap()
    }

    pub fn delete(&self) {
        while let Some(first_child) = self.first_child.get() {
            first_child.delete();
        }
    }

    pub fn add_object(&self, physics_object: &Rc<RealObject>) {
        physics_object.next_in_cluster.set(self.first_child.get());
        physics_object.previous_in_cluster.set(None);
        if let Some(first_child) = self.first_child.get() {
            first_child
                .previous_in_cluster
                .set(Some(physics_object.clone()));
        }
        self.first_child.set(Some(physics_object.clone()));
        physics_object.father_cluster.set(Some(self.rc()));
    }

    pub fn remove_object(&self, physics_object: &RealObject) {
        match physics_object.previous_in_cluster.get() {
            None => self.first_child.set(physics_object.next_in_cluster.get()),
            Some(previous) => previous
                .next_in_cluster
                .set(physics_object.next_in_cluster.get()),
        }

        if let Some(next) = physics_object.next_in_cluster.get() {
            next.previous_in_cluster
                .set(physics_object.previous_in_cluster.get());
        }
    }
}
