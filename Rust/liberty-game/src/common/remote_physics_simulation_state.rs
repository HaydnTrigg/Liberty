use crate::common::NetworkQuality;
use crate::common::RemoteMotion;
use glam::{Quat, Vec3};
use std::cell::Cell;
use std::rc::Rc;

pub struct RemotePhysicsSimulationState {
    pub sample: Cell<RemoteMotion>,
    pub predicted: Cell<RemoteMotion>,
    pub simulation_time: Cell<f64>,
    pub sync_interval: Cell<f64>,
}

impl RemotePhysicsSimulationState {
    pub const SYNC_POSITION_TOLERANCE: f64 = 2.0;
    pub const SYNC_ORIENTATION_TOLERANCE: f64 = 0.5;
    pub const SYNC_PERIOD: f64 = 5.0;
    pub fn new() -> Rc<Self> {
        Rc::new(Self {
            sample: Cell::new(RemoteMotion::default()),
            predicted: Cell::new(RemoteMotion::default()),
            simulation_time: Cell::new(0.0),
            sync_interval: Cell::new(0.0),
        })
    }
    pub fn get_simulation_time(&self) -> f64 {
        self.simulation_time.get()
    }
    pub fn remote_update(&self, motion: RemoteMotion) {
        self.sample.set(motion);
        self.predicted.set(motion);
        self.simulation_time.set(0.0);
    }
    pub fn reset(&self, motion: RemoteMotion) {
        self.sync_interval.set(0.0);
        self.remote_update(motion);
    }
    pub fn advance(&self, time: f64) {
        self.simulation_time.set(self.simulation_time.get() + time);
        self.predicted
            .set(self.sample.get().extrapolate(self.simulation_time.get()));
    }
    pub fn check_for_sync(
        &self,
        observer: Vec3,
        position: Vec3,
        orientation: Quat,
        quality: NetworkQuality,
    ) -> bool {
        let divisor = quality.divisor();
        let sync_period = Self::SYNC_PERIOD / divisor;
        if self.simulation_time.get() > self.sync_interval.get() {
            self.sync_interval.set(sync_period);
            return true;
        }

        let distance = observer.distance(position);
        let scale = if distance > 500.0 {
            (f64::from(distance) * 0.002).min(10.0)
        } else {
            1.0
        };

        let predicted = self.predicted.get();
        let sync = f64::from(position.distance(predicted.position))
            > Self::SYNC_POSITION_TOLERANCE * scale / divisor
            || f64::from(predicted.orientation.angle_between(orientation))
                > Self::SYNC_ORIENTATION_TOLERANCE / divisor;
        if sync {
            self.sync_interval.set(sync_period);
        }
        sync
    }
}
