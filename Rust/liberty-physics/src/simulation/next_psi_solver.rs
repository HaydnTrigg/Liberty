use std::rc::Rc;

use liberty_platform::FloatConversion;

use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;
use glam::{Affine3, Mat3, Quat, Vec3};

fn quat_from_scaled_angles(angles: Vec3, factor: f32) -> Quat {
    let mut xyz = Vec3::from_array((angles * (factor * 0.5)).to_array().map(f32::sin));
    let mut squared_length = xyz.length_squared();
    if squared_length > 1.0 {
        xyz *= (1.0 - NumericLimits::WORLD_RESOLUTION) / squared_length.sqrt();
        squared_length = xyz.length_squared();
    }
    Quat::from_xyzw(xyz.x, xyz.y, xyz.z, (1.0 - squared_length).sqrt())
}

pub struct NextPsiSolver {
    core: Rc<Core>,
}

impl NextPsiSolver {
    pub fn new(core: &Rc<Core>) -> NextPsiSolver {
        NextPsiSolver { core: core.clone() }
    }

    fn calculate_step_rotation(&self, delta_simulation_time: f32, step_rotation: &mut Quat) {
        let core = &self.core;

        if core.rotation_inertias_are_equal.get()
            || core.environment.get().state.get() == EnvironmentState::AnyTime
        {
            *step_rotation =
                quat_from_scaled_angles(core.rotation_speed.get(), delta_simulation_time);
            return;
        }

        const MAX_ANGLE: f32 = 5.0 * 6.0 / 360.0;
        const SQUARED_MAX_ANGLE: f32 = MAX_ANGLE * MAX_ANGLE;

        let squared_rotation_speed = core.rotation_speed.get().length_squared();
        let mut substep_time = delta_simulation_time;
        let squared_angle = squared_rotation_speed * substep_time * substep_time;

        let mut substep_count = 1;
        if squared_angle > 4.0 * SQUARED_MAX_ANGLE {
            substep_count =
                1 + FloatConversion::float_to_int((squared_angle / SQUARED_MAX_ANGLE).sqrt());
            substep_time /= substep_count as f32;
        }

        *step_rotation = quat_from_scaled_angles(core.rotation_speed.get(), substep_time);

        let rotation_inertia = core.rotation_inertia.get();
        let inverse_rotation_inertia = core.inverse_rotation_inertia.get();

        let euler_coefficients = Vec3::new(
            (rotation_inertia[1] - rotation_inertia[2]) * inverse_rotation_inertia[0],
            (rotation_inertia[2] - rotation_inertia[0]) * inverse_rotation_inertia[1],
            (rotation_inertia[0] - rotation_inertia[1]) * inverse_rotation_inertia[2],
        );
        let mut substep = 1;
        loop {
            let rotation_speed = core.rotation_speed.get();
            let gyroscopic_acceleration = Vec3::new(
                rotation_speed[1] * rotation_speed[2] * euler_coefficients[0],
                rotation_speed[2] * rotation_speed[0] * euler_coefficients[1],
                rotation_speed[0] * rotation_speed[1] * euler_coefficients[2],
            );

            core.rotation_speed
                .set(core.rotation_speed.get() + gyroscopic_acceleration * substep_time);
            if substep >= substep_count {
                break;
            }
            let substep_rotation = quat_from_scaled_angles(core.rotation_speed.get(), substep_time);
            *step_rotation = substep_rotation * *step_rotation;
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

        let mut step_rotation = Quat::default();
        self.calculate_step_rotation(simulation_delta_time, &mut step_rotation);

        let environment = core.environment.get();
        let time_since_last_psi = environment.current_time.get() - core.time_of_last_psi.get();
        core.time_of_last_psi.set(environment.current_time.get());
        core.position_world_from_core_last_psi.set(
            core.position_world_from_core_last_psi.get()
                + core.delta_world_from_core_psis.get() * time_since_last_psi,
        );
        core.delta_world_from_core_psis.set(core.speed.get());

        core.rotation_world_from_core_last_psi
            .set(core.rotation_world_from_core_next_psi.get());
        core.rotation_world_from_core_next_psi
            .set((core.rotation_world_from_core_next_psi.get() * step_rotation).normalize());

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

    fn calculate_psi_rotation_axis(&self, step_rotation: &Quat) {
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

            let rotation_axis_core = Vec3::new(step_rotation.x, step_rotation.y, step_rotation.z);
            let rotation_axis_world = core
                .world_from_core_last_psi
                .get()
                .transform_vector3(rotation_axis_core);
            core.rotation_axis_world_space
                .set(rotation_axis_world * inverse_length);
        } else {
            core.absolute_omega.set(0.0);
            core.rotation_axis_world_space.set(Vec3::X);
        }
        core.max_surface_rotation_speed
            .set(core.max_surface_deviation.get() * core.absolute_omega.get());
    }

    pub fn set_transformation(
        &self,
        rotation: &Quat,
        position: &Vec3,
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

        let mut step_rotation = core.rotation_world_from_core_last_psi.get().inverse()
            * core.rotation_world_from_core_next_psi.get();
        core.rotation_world_from_core_last_psi.set(*rotation);

        core.time_of_last_psi
            .set(environment.time_of_last_psi.get());

        let displacement = *position - core.position_world_from_core_last_psi.get();
        let displacement_length: f32 = displacement.length();
        core.position_world_from_core_last_psi.set(*position);
        core.delta_world_from_core_psis.set(Vec3::ZERO);
        core.speed.set(Vec3::ZERO);

        core.world_from_core_last_psi
            .set(Affine3::from_mat3_translation(
                Mat3::from_quat(*rotation),
                *position,
            ));

        if optimize_for_repeated_calls {
            core.current_speed
                .set(displacement_length * core.inverse_delta_time.get());
            self.calculate_psi_rotation_axis(&step_rotation);
        } else {
            core.current_speed.set(0.0);
            step_rotation = Quat::IDENTITY;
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
