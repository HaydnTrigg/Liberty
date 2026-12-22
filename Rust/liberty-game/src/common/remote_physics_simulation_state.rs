use crate::common::DeadReckonedVector;
use crate::common::IRemotePhysicsSimulation;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct RemotePhysicsSimulationState {
    pub this: Weak<Self>,
    pub position: RefCell<Rc<DeadReckonedVector>>,
    pub orientation_x: RefCell<Rc<DeadReckonedVector>>,
    pub orientation_y: RefCell<Rc<DeadReckonedVector>>,
    pub predicted_velocity: Cell<Vector>,
    pub blend_start_velocity: Cell<Vector>,
    pub blend_end_velocity: Cell<Vector>,
    pub predicted_orientation: Cell<Quaternion>,
    pub predicted_position: Cell<Vector>,
    pub sample_count: Cell<u32>,
    pub simulation_time: Cell<f64>,
    pub converge_time: Cell<f64>,
    pub sync_interval: Cell<f64>,
}

impl RemotePhysicsSimulationState {
    pub const SYNC_POSITION_TOLERANCE: f64 = 2.0;
    pub const SYNC_ORIENTATION_TOLERANCE: f64 = 0.5;
    pub const SYNC_PERIOD: f64 = 5.0;
    pub fn new() -> Rc<Self> {
        let state = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            position: RefCell::new(DeadReckonedVector::new()),
            orientation_x: RefCell::new(DeadReckonedVector::new()),
            orientation_y: RefCell::new(DeadReckonedVector::new()),
            predicted_velocity: Cell::new(Vector::default()),
            blend_start_velocity: Cell::new(Vector::default()),
            blend_end_velocity: Cell::new(Vector::default()),
            predicted_orientation: Cell::new(Quaternion::default()),
            predicted_position: Cell::new(Vector::default()),
            sample_count: Cell::new(0),
            simulation_time: Cell::new(0.0),
            converge_time: Cell::new(0.0),
            sync_interval: Cell::new(0.0),
        });
        state.reset();
        state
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
