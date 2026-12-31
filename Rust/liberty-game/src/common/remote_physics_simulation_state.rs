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

#[derive(Clone, Copy)]
struct SyncTolerance {
    distance: f64,
    period: f64,
    position: f64,
    orientation: f64,
}

impl SyncTolerance {
    const POINTS: [SyncTolerance; 3] = [
        SyncTolerance {
            distance: 500.0,
            period: 1.0,
            position: 3.0,
            orientation: 3.0f64.to_radians(),
        },
        SyncTolerance {
            distance: 2000.0,
            period: 2.0,
            position: 10.0,
            orientation: 5.0f64.to_radians(),
        },
        SyncTolerance {
            distance: 5000.0,
            period: 5.0,
            position: 20.0,
            orientation: 10.0f64.to_radians(),
        },
    ];
    fn at(distance: f64, divisor: f64) -> SyncTolerance {
        let points = Self::POINTS;
        let upper = points
            .iter()
            .position(|point| distance < point.distance)
            .unwrap_or(points.len());
        let point = if upper == 0 {
            points[0]
        } else if upper == points.len() {
            points[points.len() - 1]
        } else {
            let near = points[upper - 1];
            let far = points[upper];
            let share = (distance - near.distance) / (far.distance - near.distance);
            let lerp = |near: f64, far: f64| near + (far - near) * share;
            SyncTolerance {
                distance,
                period: lerp(near.period, far.period),
                position: lerp(near.position, far.position),
                orientation: lerp(near.orientation, far.orientation),
            }
        };
        SyncTolerance {
            distance,
            period: point.period / divisor,
            position: point.position / divisor,
            orientation: point.orientation / divisor,
        }
    }
}

impl RemotePhysicsSimulationState {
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
        let tolerance =
            SyncTolerance::at(f64::from(observer.distance(position)), quality.divisor());
        if self.simulation_time.get() > self.sync_interval.get().min(tolerance.period) {
            self.sync_interval.set(tolerance.period);
            return true;
        }

        let predicted = self.predicted.get();
        let sync = f64::from(position.distance(predicted.position)) > tolerance.position
            || f64::from(predicted.orientation.angle_between(orientation)) > tolerance.orientation;
        if sync {
            self.sync_interval.set(tolerance.period);
        }
        sync
    }
}
