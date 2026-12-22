use crate::common::IRemotePhysicsSimulation;
use crate::common::RemotePhysicsSimulationState;
use crate::server::space::ServerObject;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct RemoteObject {
    pub this: Weak<Self>,
    pub object: Rc<dyn ServerObject>,
    pub simulation: Rc<dyn IRemotePhysicsSimulation>,
    pub created: Cell<bool>,
}

impl RemoteObject {
    pub fn new() -> Rc<Self> {
        panic!("A remote object needs its object.")
    }
    pub fn new_object(object: Rc<dyn ServerObject>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object,
            simulation: RemotePhysicsSimulationState::new(),
            created: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.simulation.simulation_state().delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
}
