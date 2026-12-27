use crate::common::DeadReckonedVector;
use crate::common::NetworkQuality;
use crate::common::RemotePhysicsSimulationState;
use glam::{Mat3, Quat, Vec3};
use liberty_engine::mathematics::mat3_from_quat;
use std::any::Any;
use std::rc::Rc;

pub trait IRemotePhysicsSimulation: Any {
    fn simulation_state(&self) -> Rc<RemotePhysicsSimulationState>;
    fn position(&self) -> Rc<DeadReckonedVector> {
        self.simulation_state().position.borrow().clone()
    }
    fn orientation_x(&self) -> Rc<DeadReckonedVector> {
        self.simulation_state().orientation_x.borrow().clone()
    }
    fn orientation_y(&self) -> Rc<DeadReckonedVector> {
        self.simulation_state().orientation_y.borrow().clone()
    }
    fn predicted_velocity(&self) -> Vec3 {
        self.simulation_state().predicted_velocity.get()
    }
    fn blend_start_velocity(&self) -> Vec3 {
        self.simulation_state().blend_start_velocity.get()
    }
    fn blend_end_velocity(&self) -> Vec3 {
        self.simulation_state().blend_end_velocity.get()
    }
    fn sample_count(&self) -> u32 {
        self.simulation_state().sample_count.get()
    }
    fn simulation_time(&self) -> f64 {
        self.simulation_state().simulation_time.get()
    }
    fn converge_time(&self) -> f64 {
        self.simulation_state().converge_time.get()
    }
    fn sync_interval(&self) -> f64 {
        self.simulation_state().sync_interval.get()
    }
    fn get_simulation_time(&self) -> f64 {
        self.simulation_time()
    }
    fn get_sample_count(&self) -> u32 {
        self.sample_count()
    }
    fn get_latest_update(&self) -> Vec3 {
        self.position().get_sample(0)
    }
    fn reset(&self) {
        let state = self.simulation_state();
        state.predicted_velocity.set(Vec3::ZERO);
        state.blend_start_velocity.set(Vec3::ZERO);
        state.blend_end_velocity.set(Vec3::ZERO);
        state.predicted_position.set(Vec3::ZERO);
        state.sample_count.set(0);
        state.converge_time.set(0.0);
        state.simulation_time.set(0.0);
        state.sync_interval.set(0.0);
    }
    fn remote_update(&self, position: Vec3, orientation: Quat, time: f64) {
        remote_update_own(self, position, orientation, time);
    }
    fn advance(&self, time: f64) {
        let state = self.simulation_state();
        state
            .simulation_time
            .set(state.simulation_time.get() + time);
        let position_vector = self.position();
        let orientation_x = self.orientation_x();
        let orientation_y = self.orientation_y();
        position_vector.advance(time);
        orientation_x.advance(time);
        orientation_y.advance(time);
        orientation_x.normalize_projected_position();
        orientation_x.normalize_tracked_position();
        orientation_y.normalize_projected_position();
        orientation_y.normalize_tracked_position();

        let x_axis = orientation_x.get_projected_position();
        let y_projected = orientation_y.get_projected_position();
        let y_axis = (y_projected - x_axis * x_axis.dot(y_projected)).normalize();
        let z_axis = x_axis.cross(y_axis);
        state
            .predicted_orientation
            .set(Quat::from_mat3(&Mat3::from_cols(x_axis, y_axis, z_axis)));
        state
            .predicted_position
            .set(position_vector.get_projected_position());
        let simulation_time = state.simulation_time.get();
        let converge_time = state.converge_time.get();
        if simulation_time < converge_time {
            state
                .predicted_velocity
                .set(state.blend_start_velocity.get().lerp(
                    state.blend_end_velocity.get(),
                    (simulation_time / converge_time) as f32,
                ));
        } else {
            state
                .predicted_velocity
                .set(position_vector.project_velocity(simulation_time));
        }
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

        let mut sync = false;
        if self.position().position_error(position)
            > RemotePhysicsSimulationState::SYNC_POSITION_TOLERANCE * scale / divisor
        {
            sync = true;
        } else {
            let matrix = mat3_from_quat(orientation);
            let tolerance = RemotePhysicsSimulationState::SYNC_ORIENTATION_TOLERANCE / divisor;
            if self.orientation_x().angle_error(matrix.x_axis) > tolerance
                || self.orientation_y().angle_error(matrix.y_axis) > tolerance
            {
                sync = true;
            }
        }
        if sync {
            state.sync_interval.set(sync_period);
        }
        sync
    }
}

fn remote_update_own<This: IRemotePhysicsSimulation + ?Sized>(
    this: &This,
    position: Vec3,
    orientation: Quat,
    time: f64,
) {
    let matrix = mat3_from_quat(orientation);

    let state = this.simulation_state();
    let position_vector = this.position();
    position_vector.add_sample(position, time);
    this.orientation_x().add_sample(matrix.x_axis, time);
    this.orientation_y().add_sample(matrix.y_axis, time);
    state
        .sample_count
        .set(state.sample_count.get().wrapping_add(1));
    state
        .blend_start_velocity
        .set(state.predicted_velocity.get());
    state
        .blend_end_velocity
        .set(position_vector.project_velocity(position_vector.converge_time.get()));
    state.converge_time.set(position_vector.converge_time.get());
    state.simulation_time.set(0.0);
}

impl dyn IRemotePhysicsSimulation {
    pub fn remote_update_own(
        this_value: &Rc<dyn IRemotePhysicsSimulation>,
        position: Vec3,
        orientation: Quat,
        time: f64,
    ) {
        remote_update_own(this_value.as_ref(), position, orientation, time);
    }
}
