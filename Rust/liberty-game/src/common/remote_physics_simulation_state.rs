use crate::common::IRemotePhysicsSimulation;
use crate::common::RemoteMotion;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct RemotePhysicsSimulationState {
    pub this: Weak<Self>,
    pub sample: Cell<RemoteMotion>,
    pub predicted: Cell<RemoteMotion>,
    pub sample_count: Cell<u32>,
    pub simulation_time: Cell<f64>,
    pub sync_interval: Cell<f64>,
}

impl RemotePhysicsSimulationState {
    pub const SYNC_POSITION_TOLERANCE: f64 = 2.0;
    pub const SYNC_ORIENTATION_TOLERANCE: f64 = 0.5;
    pub const SYNC_PERIOD: f64 = 5.0;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            sample: Cell::new(RemoteMotion::default()),
            predicted: Cell::new(RemoteMotion::default()),
            sample_count: Cell::new(0),
            simulation_time: Cell::new(0.0),
            sync_interval: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {}
    pub fn delete(&self) {
        self.destruct();
    }
}

impl IRemotePhysicsSimulation for RemotePhysicsSimulationState {
    fn simulation_state(&self) -> Rc<RemotePhysicsSimulationState> {
        self.rc()
    }
}
