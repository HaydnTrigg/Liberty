use crate::common::NetworkQuality;
use crate::common::RemoteMotion;
use crate::common::RemotePhysicsSimulationState;
use glam::{Quat, Vec3};
use std::any::Any;
use std::rc::Rc;

pub trait IRemotePhysicsSimulation: Any {
    fn simulation_state(&self) -> Rc<RemotePhysicsSimulationState>;
    fn predicted(&self) -> RemoteMotion {
        self.simulation_state().predicted.get()
    }
    fn get_simulation_time(&self) -> f64 {
        self.simulation_state().simulation_time.get()
    }
    fn get_sample_count(&self) -> u32 {
        self.simulation_state().sample_count.get()
    }
    fn get_latest_update(&self) -> Vec3 {
        self.simulation_state().sample.get().position
    }
    fn remote_update(&self, motion: RemoteMotion, age: f64) {
        remote_update_own(self, motion, age);
    }
    fn reset(&self, motion: RemoteMotion) {
        self.simulation_state().sync_interval.set(0.0);
        self.remote_update(motion, 0.0);
    }
    fn advance(&self, time: f64) {
        let state = self.simulation_state();
        state
            .simulation_time
            .set(state.simulation_time.get() + time);
        state
            .predicted
            .set(state.sample.get().extrapolate(state.simulation_time.get()));
    }
    fn check_for_sync(
        &self,
        observer: Vec3,
        position: Vec3,
        orientation: Quat,
        quality: NetworkQuality,
    ) -> bool {
        let state = self.simulation_state();
        let divisor = quality.divisor();
        let sync_period = RemotePhysicsSimulationState::SYNC_PERIOD / divisor;
        if state.simulation_time.get() > state.sync_interval.get() {
            state.sync_interval.set(sync_period);
            return true;
        }

        let distance = observer.distance(position);
        let scale = if distance > 500.0 {
            (f64::from(distance) * 0.002).min(10.0)
        } else {
            1.0
        };

        let predicted = state.predicted.get();
        let sync = f64::from(position.distance(predicted.position))
            > RemotePhysicsSimulationState::SYNC_POSITION_TOLERANCE * scale / divisor
            || f64::from(predicted.orientation.angle_between(orientation))
                > RemotePhysicsSimulationState::SYNC_ORIENTATION_TOLERANCE / divisor;
        if sync {
            state.sync_interval.set(sync_period);
        }
        sync
    }
}

fn remote_update_own<This: IRemotePhysicsSimulation + ?Sized>(
    this: &This,
    motion: RemoteMotion,
    age: f64,
) {
    let state = this.simulation_state();
    state.sample.set(motion);
    state
        .sample_count
        .set(state.sample_count.get().wrapping_add(1));
    state.simulation_time.set(age);
    state.predicted.set(motion.extrapolate(age));
}

impl dyn IRemotePhysicsSimulation {
    pub fn remote_update_own(
        this_value: &Rc<dyn IRemotePhysicsSimulation>,
        motion: RemoteMotion,
        age: f64,
    ) {
        remote_update_own(this_value.as_ref(), motion, age);
    }
}
