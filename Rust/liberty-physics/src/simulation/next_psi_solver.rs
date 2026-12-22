use std::rc::Rc;

use liberty_platform::FloatConversion;

use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;

pub struct NextPsiSolver {
    core: Rc<Core>,
}

impl NextPsiSolver {
    pub fn new(core: &Rc<Core>) -> NextPsiSolver {
        NextPsiSolver { core: core.clone() }
    }

    fn calculate_step_rotation(
        &self,
        delta_simulation_time: f32,
        step_rotation: &mut FloatQuaternion,
    ) {
        let core = &self.core;

        if core.rotation_inertias_are_equal.get()
            || core.environment.get().state.get() == EnvironmentState::AnyTime
        {
            step_rotation.set_from_scaled_angles_with_clip(
                &core.rotation_speed.get(),
                delta_simulation_time,
            );
            return;
        }

        const MAX_ANGLE: f32 = 5.0 * 6.0 / 360.0;
        const SQUARED_MAX_ANGLE: f32 = MAX_ANGLE * MAX_ANGLE;

        let squared_rotation_speed = core.rotation_speed.get().squared_length();
        let mut substep_time = delta_simulation_time;
        let squared_angle = squared_rotation_speed * substep_time * substep_time;

        let mut substep_count = 1;
        if squared_angle > 4.0 * SQUARED_MAX_ANGLE {
            substep_count =
                1 + FloatConversion::float_to_int((squared_angle / SQUARED_MAX_ANGLE).sqrt());
            substep_time /= substep_count as f32;
        }

        step_rotation.set_from_scaled_angles_very_fast(&core.rotation_speed.get(), substep_time);

        let rotation_inertia = core.rotation_inertia.get();
        let inverse_rotation_inertia = core.inverse_rotation_inertia.get();

        let euler_coefficients = FloatPoint::new(
            (rotation_inertia.coordinates[1] - rotation_inertia.coordinates[2])
                * inverse_rotation_inertia.coordinates[0],
            (rotation_inertia.coordinates[2] - rotation_inertia.coordinates[0])
                * inverse_rotation_inertia.coordinates[1],
            (rotation_inertia.coordinates[0] - rotation_inertia.coordinates[1])
                * inverse_rotation_inertia.coordinates[2],
        );
        let mut substep = 1;
        loop {
            let rotation_speed = core.rotation_speed.get();
            let mut gyroscopic_acceleration = FloatPoint::default();
            gyroscopic_acceleration.set_xyz(
                rotation_speed.coordinates[1]
                    * rotation_speed.coordinates[2]
                    * euler_coefficients.coordinates[0],
                rotation_speed.coordinates[2]
                    * rotation_speed.coordinates[0]
                    * euler_coefficients.coordinates[1],
                rotation_speed.coordinates[0]
                    * rotation_speed.coordinates[1]
                    * euler_coefficients.coordinates[2],
            );

            let mut rotation_speed = core.rotation_speed.get();
            rotation_speed.add_multiple_in_place(&gyroscopic_acceleration, substep_time);
            core.rotation_speed.set(rotation_speed);
            if substep >= substep_count {
                break;
            }
            let mut substep_rotation = FloatQuaternion::default();
            substep_rotation
                .set_from_scaled_angles_very_fast(&core.rotation_speed.get(), substep_time);
            let previous_step_rotation = *step_rotation;
            step_rotation.set_product(&substep_rotation, &previous_step_rotation);
            substep += 1;
        }
    }

    pub fn calculate_next_psi_matrix(
        &self,
        simulation_event: &SimulationEvent,
        active_hull_managers_out: &mut Vec<Rc<RealObject>>,
    ) {
        let core = &self.core;
        let mut speed = core.speed.get();
        let mut rotation_speed = core.rotation_speed.get();
        core.clip_velocity(&mut speed, &mut rotation_speed);
        core.speed.set(speed);
        core.rotation_speed.set(rotation_speed);

        core.current_speed.set(core.speed.get().length());
        let simulation_delta_time = simulation_event.delta_time;
        core.inverse_delta_time
            .set(simulation_event.inverse_delta_time);

        let mut step_rotation = FloatQuaternion::default();
        self.calculate_step_rotation(simulation_delta_time, &mut step_rotation);

        let environment = core.environment.get();
        let time_since_last_psi = environment.current_time.get() - core.time_of_last_psi.get();
        core.time_of_last_psi.set(environment.current_time.get());
        let mut position_world_from_core_last_psi = core.position_world_from_core_last_psi.get();
        position_world_from_core_last_psi
            .add_multiple_in_place(&core.delta_world_from_core_psis.get(), time_since_last_psi);
        core.position_world_from_core_last_psi
            .set(position_world_from_core_last_psi);
        let mut delta_world_from_core_psis = core.delta_world_from_core_psis.get();
        delta_world_from_core_psis.set(&core.speed.get());
        core.delta_world_from_core_psis
            .set(delta_world_from_core_psis);

        core.rotation_world_from_core_last_psi
            .set(core.rotation_world_from_core_next_psi.get());
        let mut rotation_world_from_core_next_psi = core.rotation_world_from_core_next_psi.get();
        let previous_rotation_world_from_core_next_psi = rotation_world_from_core_next_psi;
        rotation_world_from_core_next_psi
            .set_product(&previous_rotation_world_from_core_next_psi, &step_rotation);
        rotation_world_from_core_next_psi.fast_normalize();
        core.rotation_world_from_core_next_psi
            .set(rotation_world_from_core_next_psi);

        self.calculate_psi_rotation_axis(&step_rotation);

        let max_surface_speed = core.max_surface_rotation_speed.get() + core.current_speed.get();
        let mut object_index = core.objects.borrow().len() as i32 - 1;
        while object_index >= 0 {
            let real_object = core.objects.borrow()[object_index as usize].clone();
            let hull_manager = &real_object.hull_manager;
            hull_manager.increase_hull(
                simulation_event.environment.current_time.get(),
                simulation_event.delta_time,
                max_surface_speed,
                core.current_speed.get(),
            );
            if hull_manager.are_events_in_hull() {
                active_hull_managers_out.push(real_object.clone());
            }
            object_index -= 1;
        }
    }

    fn calculate_psi_rotation_axis(&self, step_rotation: &FloatQuaternion) {
        let core = &self.core;
        let squared_length = step_rotation.x * step_rotation.x
            + step_rotation.y * step_rotation.y
            + step_rotation.z * step_rotation.z;
        if squared_length > NumericLimits::DOUBLE_EPSILON {
            let inverse_length = FloatMath::inverse_sqrt(squared_length);
            let half_rotation_angle: f32 =
                FloatMath::asin_upper_bound(squared_length * inverse_length);
            core.absolute_omega
                .set(2.0 * half_rotation_angle * core.inverse_delta_time.get());

            let mut rotation_axis_world = FloatPoint::default();
            let rotation_axis_core =
                FloatPoint::new(step_rotation.x, step_rotation.y, step_rotation.z);
            core.world_from_core_last_psi
                .get()
                .transform_vector(&rotation_axis_core, &mut rotation_axis_world);
            let mut rotation_axis_world_space = core.rotation_axis_world_space.get();
            rotation_axis_world_space.set_multiple(&rotation_axis_world, inverse_length);
            core.rotation_axis_world_space
                .set(rotation_axis_world_space);
        } else {
            core.absolute_omega.set(0.0);
            let mut rotation_axis_world_space = core.rotation_axis_world_space.get();
            rotation_axis_world_space.set_xyz(1.0, 0.0, 0.0);
            core.rotation_axis_world_space
                .set(rotation_axis_world_space);
        }
        core.max_surface_rotation_speed
            .set(core.max_surface_deviation.get() * core.absolute_omega.get());
    }

    pub fn set_transformation(
        &self,
        rotation: &FloatQuaternion,
        position: &FloatPoint,
        optimize_for_repeated_calls: bool,
    ) {
        let core = &self.core;
        let environment = core.environment.get();
        let current_time = environment.current_time.get();

        environment.set_current_time(current_time);

        let mut simulation_delta_time = current_time - core.time_of_last_psi.get();

        if simulation_delta_time >= environment.delta_psi_time() {
            core.inverse_delta_time.set(1.0 / simulation_delta_time);
        } else {
            simulation_delta_time = environment.delta_psi_time();
            core.inverse_delta_time
                .set(environment.inverse_delta_psi_time());
        }

        core.time_of_last_psi.set(current_time);

        core.rotation_world_from_core_next_psi.set(*rotation);

        let mut step_rotation = FloatQuaternion::default();
        step_rotation.set_inverse_product(
            &core.rotation_world_from_core_last_psi.get(),
            &core.rotation_world_from_core_next_psi.get(),
        );
        core.rotation_world_from_core_last_psi.set(*rotation);

        core.time_of_last_psi
            .set(environment.time_of_last_psi.get());

        let displacement = *position - core.position_world_from_core_last_psi.get();
        let displacement_length: f32 = displacement.length();
        let mut position_world_from_core_last_psi = core.position_world_from_core_last_psi.get();
        position_world_from_core_last_psi.set(position);
        core.position_world_from_core_last_psi
            .set(position_world_from_core_last_psi);
        let mut delta_world_from_core_psis = core.delta_world_from_core_psis.get();
        delta_world_from_core_psis.set_to_zero();
        core.delta_world_from_core_psis
            .set(delta_world_from_core_psis);
        let mut speed = core.speed.get();
        speed.set_to_zero();
        core.speed.set(speed);

        let mut world_from_core_last_psi = core.world_from_core_last_psi.get();
        world_from_core_last_psi.translation.set(position);
        rotation.get_rotation_matrix(&mut world_from_core_last_psi);
        core.world_from_core_last_psi.set(world_from_core_last_psi);

        if optimize_for_repeated_calls {
            core.current_speed
                .set(displacement_length * core.inverse_delta_time.get());
            self.calculate_psi_rotation_axis(&step_rotation);
        } else {
            core.current_speed.set(0.0);
            step_rotation.set_identity();
            self.calculate_psi_rotation_axis(&step_rotation);
        }

        let hull_jump = core.max_surface_deviation.get()
            * core.max_surface_rotation_speed.get()
            * simulation_delta_time
            + displacement_length;

        let mut object_index = core.objects.borrow().len() as i32 - 1;
        while object_index >= 0 {
            let real_object = core.objects.borrow()[object_index as usize].clone();

            let hull_manager = &real_object.hull_manager;
            hull_manager.jump_add_hull(hull_jump, displacement_length);

            if !real_object.flags.get().object_movement_state.is_simulated() {
                ObjectCacheManager::invalid_cache_object(&real_object);
                real_object.recalculate_exact_min_distances_of_object();
                real_object.recalculate_invalid_min_distances_of_object();
            }

            if !optimize_for_repeated_calls {
                environment
                    .min_distance_manager
                    .get()
                    .recheck_octree_element(&real_object);
            }

            hull_manager.check_hull_synapses();
            hull_manager.check_for_reset();
            object_index -= 1;
        }

        core.current_speed.set(0.0);
        core.absolute_omega.set(0.0);
        core.max_surface_rotation_speed.set(0.0);
    }

    pub fn calculate_all_next_psi_matrices(
        environment: &Rc<PhysicsEnvironment>,
        cores_needing_next_psi: &[Rc<Core>],
        active_hulls_out: &mut Vec<Rc<RealObject>>,
    ) {
        let simulation_event = SimulationEvent::new(environment, environment.delta_psi_time());
        let mut core_index = cores_needing_next_psi.len() as i32 - 1;
        while core_index >= 0 {
            let core = &cores_needing_next_psi[core_index as usize];
            let solver = NextPsiSolver::new(core);
            solver.calculate_next_psi_matrix(&simulation_event, active_hulls_out);
            core_index -= 1;
        }
    }

    pub fn commit_all_hull_managers(active_hull_managers: &[Rc<RealObject>]) {
        let mut manager_index = active_hull_managers.len() as i32 - 1;
        while manager_index >= 0 {
            let hull_manager = &active_hull_managers[manager_index as usize].hull_manager;
            hull_manager.check_hull_synapses();
            hull_manager.check_for_reset();
            manager_index -= 1;
        }
    }
}
