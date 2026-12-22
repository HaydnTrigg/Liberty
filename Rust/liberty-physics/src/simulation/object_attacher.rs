use std::rc::Rc;

use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;
use crate::world::*;

pub struct ObjectAttacher;

impl ObjectAttacher {
    pub fn attach_object(
        parent: &Rc<RealObject>,
        attached_object: &Rc<RealObject>,
        max_distance_to_parent: f32,
    ) {
        let mut max_distance_to_parent = max_distance_to_parent;
        if max_distance_to_parent < 0.0 {
            let time = parent.environment.get().current_time.get();
            let mut parents_mass_center = FloatPoint::default();
            parent
                .physical_core
                .get()
                .calculate_position_at(time, &mut parents_mass_center);

            let mut attached_mass_center = FloatPoint::default();
            attached_object
                .physical_core
                .get()
                .calculate_position_at(time, &mut attached_mass_center);

            max_distance_to_parent = parents_mass_center
                .squared_distance_to(&attached_mass_center)
                .sqrt();
        }

        if parent.flags.get().object_movement_state.is_simulated() {
            if !attached_object
                .flags
                .get()
                .object_movement_state
                .is_simulated()
            {
                attached_object.revive_object_for_simulation();
            }
        } else if attached_object
            .flags
            .get()
            .object_movement_state
            .is_simulated()
        {
            parent.revive_object_for_simulation();
        }

        let old_core = attached_object.physical_core.get();

        let object_cache = attached_object.get_cache_object_no_lock();
        let world_from_object_rotation = object_cache.rotation_world_from_object.get();
        let mut world_from_object_shift = FloatPoint::default();
        world_from_object_shift.set(&object_cache.world_from_object.get().translation);

        let new_core = parent.physical_core.get();

        let radius = max_distance_to_parent + old_core.upper_limit_radius.get();
        if radius > new_core.upper_limit_radius.get() {
            new_core.upper_limit_radius.set(radius);
        }

        let max_surface_deviation = max_distance_to_parent + old_core.max_surface_deviation.get();
        if max_surface_deviation > new_core.max_surface_deviation.get() {
            new_core.max_surface_deviation.set(max_surface_deviation);
        }

        attached_object.unlink_contact_points(true);
        old_core.unlink_object_and_maybe_destroy(attached_object);
        attached_object.physical_core.set(new_core.clone());
        attached_object.friction_core.set(new_core.clone());
        attached_object.original_core.set(new_core.clone());
        new_core.link_object(attached_object);
        let mut flags = attached_object.flags.get();
        flags.object_movement_state = parent.flags.get().object_movement_state;
        attached_object.flags.set(flags);

        ObjectAttacher::reposition_object_in_parent_space(
            None,
            attached_object,
            &world_from_object_rotation,
            &world_from_object_shift,
        );

        new_core.values_changed_recalculate_redundants();
    }

    pub fn detach_object(
        attached_object: &Rc<RealObject>,
        real_object_template: &RealObjectTemplate,
    ) {
        attached_object.unlink_contact_points(true);

        let environment = attached_object.environment.get();
        let old_core = attached_object.physical_core.get();

        let mut position_world = FloatPoint::default();

        let object_cache = attached_object.get_cache_object_no_lock();
        let world_from_object_rotation = object_cache.rotation_world_from_object.get();
        position_world.set(&object_cache.world_from_object.get().translation);

        let mut speed_world = FloatPoint::default();
        old_core.get_surface_speed_world(&position_world, &mut speed_world);

        let mut rotation_speed_core = FloatPoint::default();
        rotation_speed_core.set(&old_core.rotation_speed.get());

        let core_shift_length = attached_object.shift_core_from_object.get().length();

        if real_object_template.group != CollisionGroup::NONE {
            attached_object.group.set(real_object_template.group);
        }
        let old_core_simulated = old_core.movement_state.get().is_simulated();
        let old_object_count = old_core.objects.borrow().len() as i32;
        old_core.unlink_object_and_maybe_destroy(attached_object);
        let old_core = if old_object_count <= 1 {
            None
        } else {
            Some(old_core)
        };
        if let Some(old_core) = &old_core {
            old_core.values_changed_recalculate_redundants();
        }
        let mut flags = attached_object.flags.get();
        flags.object_movement_state = MovementType::NotSimulated;
        attached_object.flags.set(flags);
        attached_object.physical_core.set(Core::new(
            attached_object,
            &world_from_object_rotation,
            &position_world,
            false,
        ));

        attached_object
            .friction_core
            .set(attached_object.physical_core.get());
        attached_object
            .original_core
            .set(attached_object.physical_core.get());

        if let Some(default_material) = &real_object_template.default_material {
            attached_object.set_default_material(default_material.clone());
        }

        attached_object
            .extra_radius
            .set(real_object_template.extra_radius);
        attached_object.initialize_object_core(&environment, real_object_template);

        if old_core_simulated {
            attached_object
                .physical_core
                .get()
                .fire_event_object_frozen();
            attached_object.ensure_in_simulation_now();

            let physical_core = attached_object.physical_core.get();
            let mut speed = physical_core.speed.get();
            speed.set(&speed_world);
            physical_core.speed.set(speed);
            let mut rotation_speed = physical_core.rotation_speed.get();
            rotation_speed.set(&rotation_speed_core);
            physical_core.rotation_speed.set(rotation_speed);

            let delta_time_till_next_psi =
                environment.time_of_next_psi.get() - environment.current_time.get();
            let mut active_hull_managers: Vec<Rc<RealObject>> = Vec::with_capacity(128);
            let new_core = attached_object.physical_core.get();
            if !new_core.physically_unmovable.get() {
                let hull_manager = &attached_object.hull_manager;
                hull_manager.jump_add_hull(core_shift_length, 0.0);

                let simulation_event = SimulationEvent::new(&environment, delta_time_till_next_psi);
                let solver = NextPsiSolver::new(&new_core);
                solver.calculate_next_psi_matrix(&simulation_event, &mut active_hull_managers);
                new_core.old_sync_info.set(None);
                NextPsiSolver::commit_all_hull_managers(&active_hull_managers);
                attached_object.recalculate_exact_min_distances_of_object();
                attached_object.update_exact_min_distance_events_of_object();
            }
        }
    }

    pub fn reposition_object_in_parent_space(
        parent: Option<&Rc<RealObject>>,
        attached_object: &Rc<RealObject>,
        parent_from_attached_rotation: &FloatQuaternion,
        parent_from_attached_shift: &FloatPoint,
    ) -> ResultCode {
        let mut world_from_parent = TransformMatrix::default();
        if let Some(parent) = parent {
            let object_cache = parent.get_cache_object_no_lock();
            world_from_parent = object_cache.world_from_object.get();
        } else {
            world_from_parent.set_identity();
        }

        let mut parent_from_attached = TransformMatrix::default();
        parent_from_attached_rotation.get_rotation_matrix(&mut parent_from_attached);
        parent_from_attached
            .translation
            .set(parent_from_attached_shift);

        let mut world_from_attached = TransformMatrix::default();
        world_from_parent.multiply_transform(&parent_from_attached, &mut world_from_attached);

        let mut world_from_core = TransformMatrix::default();
        let current_time = attached_object.environment.get().current_time.get();
        let mut world_from_core_rotation = FloatQuaternion::default();
        attached_object
            .physical_core
            .get()
            .calculate_rotation_at(current_time, &mut world_from_core_rotation);
        world_from_core_rotation.get_rotation_matrix(&mut world_from_core);
        attached_object
            .physical_core
            .get()
            .calculate_position_at(current_time, &mut world_from_core.translation);

        let mut attached_from_core = TransformMatrix::default();
        world_from_attached.inverse_multiply_transform(&world_from_core, &mut attached_from_core);

        attached_object.set_new_object_from_core(&attached_from_core);

        let hull_jump = 0.01f32;
        let center_movement = 0.0f32;

        let hull_manager = &attached_object.hull_manager;
        hull_manager.jump_add_hull(hull_jump, center_movement);

        ObjectCacheManager::invalid_cache_object(attached_object);
        attached_object.recalculate_exact_min_distances_of_object();
        attached_object.recalculate_invalid_min_distances_of_object();

        hull_manager.check_hull_synapses();
        hull_manager.check_for_reset();

        ResultCode::Success
    }
}
