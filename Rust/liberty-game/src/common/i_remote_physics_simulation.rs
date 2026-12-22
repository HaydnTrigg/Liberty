use crate::common::DeadReckonedVector;
use crate::common::RemotePhysicsSimulationState;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Vector;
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
    fn predicted_velocity(&self) -> Vector {
        self.simulation_state().predicted_velocity.get()
    }
    fn blend_start_velocity(&self) -> Vector {
        self.simulation_state().blend_start_velocity.get()
    }
    fn blend_end_velocity(&self) -> Vector {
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
    fn get_latest_update(&self) -> Vector {
        self.position().get_sample(0)
    }
    fn reset(&self) {
        let zero = Vector::new(0.0, 0.0, 0.0);

        let state = self.simulation_state();
        state.predicted_velocity.set(zero);
        state.blend_start_velocity.set(zero);
        state.blend_end_velocity.set(zero);
        state.predicted_position.set(zero);
        state.sample_count.set(0);
        state.converge_time.set(0.0);
        state.simulation_time.set(0.0);
        state.sync_interval.set(0.0);
    }
    fn remote_update(&self, position: Vector, orientation: Quaternion, time: f64) {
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
        let mut y_axis = orientation_y.get_projected_position();
        y_axis = y_axis - x_axis * Vector::dot(x_axis, y_axis);
        y_axis *= 1.0 / y_axis.magnitude();
        let z_axis = Vector::cross(x_axis, y_axis);
        state
            .predicted_orientation
            .set(Quaternion::from_matrix(Matrix3::new(
                [x_axis.x, y_axis.x, z_axis.x],
                [x_axis.y, y_axis.y, z_axis.y],
                [x_axis.z, y_axis.z, z_axis.z],
            )));
        state
            .predicted_position
            .set(position_vector.get_projected_position());
        let simulation_time = state.simulation_time.get();
        let converge_time = state.converge_time.get();
        if simulation_time < converge_time {
            state.predicted_velocity.set(Vector::lerp(
                state.blend_start_velocity.get(),
                state.blend_end_velocity.get(),
                (simulation_time / converge_time) as f32,
            ));
        } else {
            state
                .predicted_velocity
                .set(position_vector.project_velocity(simulation_time));
        }
    }
    fn check_for_sync(&self, observer: Vector, position: Vector, orientation: Quaternion) -> bool {
        let state = self.simulation_state();
        if state.simulation_time.get() > state.sync_interval.get() {
            state
                .sync_interval
                .set(RemotePhysicsSimulationState::SYNC_PERIOD);
            return true;
        }

        let mut scale = 1.0;
        let distance = (observer - position).magnitude();
        if distance as f64 > 500.0 {
            scale = distance as f64 * 0.002;
            if scale > 10.0 {
                scale = 10.0;
            }
        }

        let mut sync = false;
        if self.position().position_error(position)
            > RemotePhysicsSimulationState::SYNC_POSITION_TOLERANCE * scale
        {
            sync = true;
        } else {
            let matrix = Matrix3::from_quaternion(orientation);
            if self.orientation_x().angle_error(matrix.get_i())
                > RemotePhysicsSimulationState::SYNC_ORIENTATION_TOLERANCE
                || self.orientation_y().angle_error(matrix.get_j())
                    > RemotePhysicsSimulationState::SYNC_ORIENTATION_TOLERANCE
            {
                sync = true;
            }
        }
        if sync {
            state
                .sync_interval
                .set(RemotePhysicsSimulationState::SYNC_PERIOD);
        }
        sync
    }
}

fn remote_update_own<This: IRemotePhysicsSimulation + ?Sized>(
    this: &This,
    position: Vector,
    orientation: Quaternion,
    time: f64,
) {
    let matrix = Matrix3::from_quaternion(orientation);

    let state = this.simulation_state();
    let position_vector = this.position();
    position_vector.add_sample(position, time);
    this.orientation_x().add_sample(matrix.get_i(), time);
    this.orientation_y().add_sample(matrix.get_j(), time);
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
        position: Vector,
        orientation: Quaternion,
        time: f64,
    ) {
        remote_update_own(this_value.as_ref(), position, orientation, time);
    }
}
