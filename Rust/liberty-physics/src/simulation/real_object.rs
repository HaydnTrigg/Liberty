use std::cell::Cell;
use std::rc::{Rc, Weak};

use crate::collisions::*;
use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;
use crate::world::*;
use glam::{Affine3, Mat3, Quat, Vec3};

pub struct RealObject {
    this: Weak<RealObject>,
    pub object_type: Cell<ObjectType>,
    pub next_in_cluster: OptLink<RealObject>,
    pub previous_in_cluster: OptWeakLink<RealObject>,
    pub father_cluster: OptWeakLink<Cluster>,
    pub environment: WeakLink<PhysicsEnvironment>,
    pub controller_phantom: OptLink<PhantomController>,
    pub exact_synapses: OptLink<RealSynapse>,
    pub invalid_synapses: OptLink<RealSynapse>,
    pub friction_synapses: OptLink<FrictionSynapse>,
    pub rotation_core_from_object: Cell<Option<Quat>>,
    pub shift_core_from_object: Cell<Vec3>,
    pub cache_object: OptLink<ObjectCache>,
    pub hull_manager: HullManager,
    pub flags: Cell<RealObjectFastFlags>,
    pub surface_manager: Rc<dyn SurfaceManager>,
    pub serial_number: Cell<i32>,
    pub group: Cell<CollisionGroup>,
    default_material: OptLink<Material>,
    pub octree_entry: OptLink<OctreeElement>,
    pub extra_radius: Cell<f32>,
    pub physical_core: Link<Core>,
    pub friction_core: Link<Core>,
    pub original_core: Link<Core>,
    pub client_data: OptWeakLink<dyn IPhysicsObjectUser>,
}

impl ISerialNumbered for RealObject {
    fn serial_number(&self) -> i32 {
        self.serial_number.get()
    }
}

impl HashStoreKey for Rc<RealObject> {
    fn key_number(&self) -> i32 {
        self.serial_number.get()
    }
}

impl RealObject {
    pub fn new(
        cluster: &Rc<Cluster>,
        surface_manager: Rc<dyn SurfaceManager>,
        real_object_template: &RealObjectTemplate,
        world_from_object_rotation: &Quat,
        position: &Vec3,
    ) -> Rc<RealObject> {
        let environment = cluster.environment.get();
        let real_object = Rc::new_cyclic(|this| RealObject {
            this: this.clone(),
            object_type: Cell::new(ObjectType::None),
            next_in_cluster: OptLink::none(),
            previous_in_cluster: OptWeakLink::none(),
            father_cluster: OptWeakLink::none(),
            environment: WeakLink::new(&environment),
            controller_phantom: OptLink::none(),
            exact_synapses: OptLink::none(),
            invalid_synapses: OptLink::none(),
            friction_synapses: OptLink::none(),
            rotation_core_from_object: Cell::new(None),
            shift_core_from_object: Cell::new(Vec3::default()),
            cache_object: OptLink::none(),
            hull_manager: HullManager::new(),
            flags: Cell::new(RealObjectFastFlags::default()),
            surface_manager,
            serial_number: Cell::new(0),
            group: Cell::new(CollisionGroup::default()),
            default_material: OptLink::none(),
            octree_entry: OptLink::none(),
            extra_radius: Cell::new(0.0),
            physical_core: Link::empty(),
            friction_core: Link::empty(),
            original_core: Link::empty(),
            client_data: OptWeakLink::none(),
        });
        cluster.add_object(&real_object);

        real_object
            .serial_number
            .set(real_object.environment.get().next_serial_number());

        real_object.exact_synapses.set(None);
        real_object.invalid_synapses.set(None);
        real_object.friction_synapses.set(None);
        real_object.octree_entry.set(None);
        real_object.flags.set(RealObjectFastFlags::default());
        real_object.rotation_core_from_object.set(None);
        real_object.shift_core_from_object.set(Vec3::ZERO);
        real_object.cache_object.set(None);
        real_object.controller_phantom.set(None);

        real_object.group.set(real_object_template.group);
        real_object.physical_core.set(Core::new(
            &real_object,
            world_from_object_rotation,
            position,
            real_object_template.physically_unmovable,
        ));
        real_object
            .friction_core
            .set(real_object.physical_core.get());
        real_object
            .original_core
            .set(real_object.physical_core.get());

        let mut flags = real_object.flags.get();
        if real_object_template.physically_unmovable {
            flags.object_movement_state = MovementType::Static;
        } else {
            flags.object_movement_state = MovementType::NotSimulated;
        }
        real_object.flags.set(flags);

        real_object
            .default_material
            .set(real_object_template.default_material.clone());
        real_object
    }

    pub fn rc(&self) -> Rc<RealObject> {
        self.this.upgrade().unwrap()
    }

    fn set_object_movement_state(&self, movement_state: MovementType) {
        let mut flags = self.flags.get();
        flags.object_movement_state = movement_state;
        self.flags.set(flags);
    }

    pub fn get_cache_object(&self) -> Rc<ObjectCache> {
        if self.cache_object.is_none() {
            let environment = self.environment.get();
            self.cache_object.set(Some(
                environment
                    .cache_object_manager
                    .get_cache_object(&self.rc()),
            ));
        }
        let cache_object = self.cache_object.get().unwrap();
        cache_object
            .reference_count
            .set(cache_object.reference_count.get() + 1);
        if self.flags.get().object_movement_state.is_simulated() {
            let environment = self.environment.get();
            if environment.current_time_code.get() > cache_object.valid_until_time_code.get() {
                cache_object.update_cache_object();
            }
        }
        cache_object
    }

    pub fn get_cache_object_no_lock(&self) -> Rc<ObjectCache> {
        if self.cache_object.is_none() {
            let environment = self.environment.get();
            self.cache_object.set(Some(
                environment
                    .cache_object_manager
                    .get_cache_object(&self.rc()),
            ));
        }
        let cache_object = self.cache_object.get().unwrap();
        if self.flags.get().object_movement_state.is_simulated() {
            let environment = self.environment.get();
            if environment.current_time_code.get() > cache_object.valid_until_time_code.get() {
                cache_object.update_cache_object();
            }
        }
        cache_object
    }

    pub fn default_material(&self) -> Rc<Material> {
        self.default_material.require("The object has no material.")
    }

    pub fn set_default_material(&self, value: Rc<Material>) {
        self.default_material.set(Some(value));
    }

    pub fn required_octree_entry(&self) -> Rc<OctreeElement> {
        self.octree_entry
            .require("The object is not in collision detection.")
    }

    pub fn change_mass(&self, new_mass: f32) {
        self.physical_core.get().set_mass(new_mass);
    }

    pub fn enable_collision_detection(&self, enable: bool) {
        if enable {
            if !self.flags.get().collision_detection_enabled {
                self.environment
                    .get()
                    .min_distance_manager
                    .get()
                    .enable_collision_detection_for_object(&self.rc());
                let mut flags = self.flags.get();
                flags.collision_detection_enabled = true;
                self.flags.set(flags);
            }
        } else if self.flags.get().collision_detection_enabled {
            if let Some(octree_entry) = self.octree_entry.get() {
                octree_entry.delete();
            }
            self.octree_entry.set(None);
            let mut flags = self.flags.get();
            flags.collision_detection_enabled = false;
            self.flags.set(flags);
            self.unlink_contact_points(true);
        }
    }

    pub fn ensure_in_simulation_now(&self) {
        if self.physical_core.get().movement_state.get() == MovementType::NotSimulated {
            self.revive_object_for_simulation();
        }
    }

    pub fn set_new_object_from_core(&self, object_from_core: &Affine3) {
        let core_from_object = object_from_core.inverse();
        let mut flags = self.flags.get();
        if core_from_object.translation.length_squared()
            < NumericLimits::WORLD_RESOLUTION * NumericLimits::WORLD_RESOLUTION
        {
            flags.shift_core_from_object_is_zero = true;
            self.shift_core_from_object.set(Vec3::ZERO);
        } else {
            self.shift_core_from_object
                .set(core_from_object.translation);
            flags.shift_core_from_object_is_zero = false;
        }
        self.flags.set(flags);
        let matrix = object_from_core.matrix3;
        if matrix.x_axis.x == 1.0 && matrix.y_axis.y == 1.0 && matrix.z_axis.z == 1.0 {
            self.rotation_core_from_object.set(None);
        } else {
            let core_from_object_rotation = Quat::from_mat3(&core_from_object.matrix3).normalize();
            self.rotation_core_from_object
                .set(Some(core_from_object_rotation));
        }
        if self.cache_object.is_some() {
            ObjectCacheManager::invalid_cache_object(self);
        }
    }

    pub fn update_exact_min_distance_events_of_object(&self) {
        let mut synapse = self.exact_synapses.get();
        while let Some(current_synapse) = synapse {
            let next_synapse = current_synapse.get_next();
            let min_distance = current_synapse.get_min_distance();
            let first_core = min_distance
                .get_synapse(0)
                .linked_object()
                .physical_core
                .get();
            let second_core = min_distance
                .get_synapse(1)
                .linked_object()
                .physical_core
                .get();
            if first_core.min_distance_event_timestamp.get()
                != second_core.min_distance_event_timestamp.get()
            {
                min_distance.recalculate_min_distance();
                if min_distance.recalculation_result.get()
                    == MinDistanceRecalculationResult::Success
                {
                    min_distance
                        .update_exact_min_distance_events(false, MinDistanceEventHint::BigDelay);
                }
            }
            synapse = next_synapse;
        }
    }

    pub fn disable_simulation(&self) -> bool {
        let core = self.physical_core.get();
        if core.physically_unmovable.get() {
            return true;
        }
        if core.is_in_revive_list.get() {
            core.environment.get().remove_revive_core(&core);
        }

        if core.movement_state.get() < MovementType::NotSimulated {
            let mut object_index = core.objects.borrow().len() as i32 - 1;
            while object_index >= 0 {
                let real_object = core.objects.borrow()[object_index as usize].clone();

                real_object.unlink_contact_points(true);
                object_index -= 1;
            }

            let mut rotation_world_from_core_calm_reference =
                core.rotation_world_from_core_calm_reference.get();
            rotation_world_from_core_calm_reference[0] =
                core.rotation_world_from_core_next_psi.get();
            core.rotation_world_from_core_calm_reference
                .set(rotation_world_from_core_calm_reference);
            let mut position_world_from_core_calm_reference =
                core.position_world_from_core_calm_reference.get();
            position_world_from_core_calm_reference[0] =
                core.position_world_from_core_last_psi.get();
            core.position_world_from_core_calm_reference
                .set(position_world_from_core_calm_reference);
            let now_time = core.environment.get().current_time.get();
            const FORCED_CALM_SECONDS: i32 = 20;
            let calm_reference_time =
                PhysicsTime::new(now_time - PhysicsTime::new(FORCED_CALM_SECONDS as f32));
            let mut time_of_calm_reference = core.time_of_calm_reference.get();
            time_of_calm_reference[0] = calm_reference_time;
            core.time_of_calm_reference.set(time_of_calm_reference);

            core.simulation_unit_of_core.get().do_union_find();

            return core
                .simulation_unit_of_core
                .get()
                .calculate_movement_state(&core.environment.get());
        }
        true
    }

    pub fn revive_object_for_simulation(&self) {
        if self.flags.get().object_movement_state == MovementType::NotSimulated {
            let friction_core = self.friction_core.get();
            friction_core
                .simulation_unit_of_core
                .get()
                .revive_for_simulation(&friction_core.environment.get());
        }
    }

    pub fn delete(&self) {
        if let Some(controller_phantom) = self.controller_phantom.get() {
            controller_phantom.delete();
        }
        self.controller_phantom.set(None);
        self.hull_manager.delete_hull_manager();
        self.clear_internal_references();

        self.environment
            .get()
            .world
            .get()
            .object_changed(&self.rc(), PhysicsObjectEvent::Deleted);

        if self.cache_object.is_some() {
            ObjectCacheManager::invalid_cache_object(self);
        }

        self.physical_core
            .get()
            .unlink_object_and_maybe_destroy(self);

        if !Rc::ptr_eq(&self.original_core.get(), &self.physical_core.get()) {
            self.original_core
                .get()
                .unlink_object_and_maybe_destroy(self);
        }

        if !Rc::ptr_eq(&self.friction_core.get(), &self.original_core.get())
            && !Rc::ptr_eq(&self.friction_core.get(), &self.physical_core.get())
        {
            self.friction_core
                .get()
                .unlink_object_and_maybe_destroy(self);
        }

        self.rotation_core_from_object.set(None);

        self.base_delete();
    }

    pub fn delete_silently(&self) {
        self.delete();
    }

    pub fn recalculate_invalid_min_distances_of_object(&self) {
        let mut synapse = self.invalid_synapses.get();
        while let Some(current_synapse) = synapse {
            let next_synapse = current_synapse.get_next();
            synapse = next_synapse;

            let min_distance = current_synapse.get_min_distance();

            min_distance.recalculate_invalid_min_distance();
            if min_distance.recalculation_result.get() == MinDistanceRecalculationResult::Intrusion
            {
                continue;
            }

            let min_distance_manager = self.environment.get().min_distance_manager.get();
            min_distance_manager.remove_invalid_min_distance(&min_distance);
            min_distance_manager.insert_exact_min_distance(&min_distance);

            if min_distance.length.get() < 0.0 {
                continue;
            }
        }
    }

    pub fn recalculate_exact_min_distances_of_object(&self) {
        let min_distance_manager = self.environment.get().min_distance_manager.get();

        let mut synapse = self.exact_synapses.get();
        while let Some(current_synapse) = synapse {
            let next_synapse = current_synapse.get_next();
            let min_distance = current_synapse.get_min_distance();
            min_distance_manager.recalculate_exact_min_distance(&min_distance);
            synapse = next_synapse;
        }
    }

    pub fn get_all_near_min_distances(&self) {
        let saved_movement_state = self.physical_core.get().movement_state.get();

        self.physical_core
            .get()
            .movement_state
            .set(MovementType::GetMinDistances);
        self.physical_core
            .get()
            .environment
            .get()
            .min_distance_manager
            .get()
            .recheck_octree_element(&self.rc());

        self.physical_core
            .get()
            .movement_state
            .set(saved_movement_state);
    }

    pub fn recheck_collision_filter(&self) {
        if self.octree_entry.is_some() {
            self.physical_core
                .get()
                .environment
                .get()
                .min_distance_manager
                .get()
                .recheck_octree_element(&self.rc());
        }
    }

    pub fn unlink_contact_points(&self, silent: bool) {
        while let Some(friction_synapse) = self.friction_synapses.get() {
            let contact_point = friction_synapse.contact_point.get();
            let friction_system = contact_point.friction_system();
            let first_core = contact_point
                .get_synapse(0)
                .owner_object
                .friction_core
                .get();
            let second_core = contact_point
                .get_synapse(1)
                .owner_object
                .friction_core
                .get();
            if !silent {
                first_core.ensure_core_to_be_in_simulation();
                second_core.ensure_core_to_be_in_simulation();
            }
            friction_system.delete_contact_point(&contact_point);
            if friction_system.contact_point_count.get() == 0 {
                friction_system.delete();
            }
        }
    }

    pub fn clear_internal_references(&self) {
        self.unlink_contact_points(true);

        while let Some(synapse) = self.exact_synapses.get() {
            let min_distance = synapse.get_min_distance();
            min_distance.delete();
        }
    }

    pub fn get_world_from_object_at(&self, world_from_object_out: &mut Affine3) {
        self.calculate_at_matrix(
            self.environment.get().current_time.get(),
            world_from_object_out,
        );
    }

    pub fn get_world_from_object_rotation_at(
        &self,
        world_from_object_rotation: &mut Quat,
        position: &mut Vec3,
    ) {
        self.calculate_at_quaternion(
            self.environment.get().current_time.get(),
            world_from_object_rotation,
            position,
        );
    }

    pub fn calculate_at_matrix(
        &self,
        current_time: PhysicsTime,
        world_from_object_out: &mut Affine3,
    ) {
        let mut world_from_object_rotation = Quat::default();
        let core = self.physical_core.get();
        core.calculate_rotation_at(current_time, &mut world_from_object_rotation);
        core.calculate_position_at(current_time, &mut world_from_object_out.translation);
        world_from_object_out.matrix3 = Mat3::from_quat(world_from_object_rotation);

        if !self.flags.get().shift_core_from_object_is_zero {
            world_from_object_out.translation =
                world_from_object_out.transform_point3(self.shift_core_from_object.get());
        }

        if let Some(core_from_object_rotation) = self.rotation_core_from_object.get() {
            world_from_object_rotation *= core_from_object_rotation;
            world_from_object_out.matrix3 = Mat3::from_quat(world_from_object_rotation);
        }
    }

    pub fn calculate_at_quaternion(
        &self,
        current_time: PhysicsTime,
        world_from_object_rotation_out: &mut Quat,
        position_out: &mut Vec3,
    ) {
        let core = self.physical_core.get();
        core.calculate_rotation_at(current_time, world_from_object_rotation_out);
        core.calculate_position_at(current_time, position_out);

        if !self.flags.get().shift_core_from_object_is_zero {
            let world_from_object = Affine3::from_mat3_translation(
                Mat3::from_quat(*world_from_object_rotation_out),
                *position_out,
            );
            *position_out = world_from_object.transform_point3(self.shift_core_from_object.get());
        }

        if let Some(core_from_object_rotation) = self.rotation_core_from_object.get() {
            *world_from_object_rotation_out *= core_from_object_rotation;
        }
    }

    pub fn initialize_object_core(
        &self,
        environment: &Rc<PhysicsEnvironment>,
        real_object_template: &RealObjectTemplate,
    ) {
        let mut mass_center = Vec3::ZERO;

        let object_type = self.object_type.get();

        if let Some(mass_center_override) = real_object_template.mass_center_override {
            mass_center = mass_center_override.translation;
        } else {
            self.surface_manager.get_mass_center(&mut mass_center);
        }

        let object_from_core = Affine3::from_translation(mass_center);

        self.set_new_object_from_core(&object_from_core);

        let core = self.physical_core.get();

        let mut radius = 0.0f32;
        let mut radius_deviation = 0.0f32;
        match object_type {
            ObjectType::Polygon => {
                self.surface_manager
                    .get_radius_and_radius_deviation_to_given_center(
                        &mass_center,
                        &mut radius,
                        &mut radius_deviation,
                    );
            }
            ObjectType::Ball => {
                radius = 0.0;
                radius_deviation = 0.0;
            }
            _ => unreachable!(),
        }
        radius += self.extra_radius.get();

        core.set_radius(radius, radius_deviation);

        let mut mass = real_object_template.mass;
        if real_object_template.mass < NumericLimits::WORLD_RESOLUTION {
            mass = 1.0;
        }
        let mut rotation_inertia = if real_object_template.rotation_inertia_is_factor {
            let shape_rotation_inertia = match object_type {
                ObjectType::Polygon => {
                    let mut shape_rotation_inertia = Vec3::ZERO;
                    self.surface_manager
                        .get_rotation_inertia(&mut shape_rotation_inertia);
                    shape_rotation_inertia
                }
                ObjectType::Ball => Vec3::splat((2.0f32 / 5.0f32) * radius * radius),
                _ => unreachable!(),
            };
            shape_rotation_inertia * real_object_template.rotation_inertia * mass
        } else {
            real_object_template.rotation_inertia
        };

        if real_object_template.auto_check_rotation_inertia != 0.0 {
            let min_inertia_value =
                rotation_inertia.length() * real_object_template.auto_check_rotation_inertia;
            rotation_inertia = rotation_inertia.max(Vec3::splat(min_inertia_value));
        }

        core.rotation_inertia.set(rotation_inertia.extend(mass));

        core.speed_damp_factor
            .set(real_object_template.speed_damp_factor);
        core.rotation_speed_damp_factor
            .set(real_object_template.rotation_speed_damp_factor);

        core.rotation_speed.set(Vec3::ZERO);
        core.speed.set(Vec3::ZERO);

        core.recalculate_derived_values();
        core.transform_psi_matrices_core(&object_from_core);
        let simulation_event = SimulationEvent::new(
            environment,
            environment.time_of_next_psi.get() - environment.current_time.get(),
        );
        core.calculate_next_psi_matrix_zero_speed(&simulation_event);
    }

    pub fn get_geometric_center_world_space(&self, geometric_center_out: &mut Vec3) {
        let world_from_core = self.physical_core.get().world_from_core_last_psi.get();
        *geometric_center_out = world_from_core.translation;
    }

    pub fn get_geometric_radius(&self) -> f32 {
        self.physical_core.get().upper_limit_radius.get()
    }

    pub fn convert_phantom_to_object(&self) -> ResultCode {
        let collision_was_enabled = self.flags.get().collision_detection_enabled;
        self.enable_collision_detection(false);
        if let Some(controller_phantom) = self.controller_phantom.get() {
            controller_phantom.delete();
        }
        self.controller_phantom.set(None);
        if self.flags.get().object_movement_state == MovementType::StaticPhantom {
            self.set_object_movement_state(MovementType::Static);
        }
        if collision_was_enabled {
            self.enable_collision_detection(collision_was_enabled);
        }
        ResultCode::Success
    }

    pub fn convert_to_phantom(
        &self,
        manage_intruding_objects: bool,
        full_collision: bool,
    ) -> Rc<PhantomController> {
        if let Some(controller_phantom) = self.controller_phantom.get() {
            controller_phantom.delete();
        }
        self.controller_phantom.set(None);
        let controller_phantom =
            PhantomController::new(&self.rc(), manage_intruding_objects, full_collision);
        self.controller_phantom
            .set(Some(controller_phantom.clone()));
        controller_phantom
    }

    pub fn beam_object_to_new_position(
        &self,
        world_from_object_rotation: &Quat,
        world_from_object_position: &Vec3,
        optimize_for_repeated_calls: bool,
    ) {
        let core = self.physical_core.get();
        let mut world_from_core_rotation = *world_from_object_rotation;
        let mut world_from_core_position = *world_from_object_position;

        if !self.flags.get().shift_core_from_object_is_zero {
            let world_from_object = Affine3::from_mat3_translation(
                Mat3::from_quat(*world_from_object_rotation),
                *world_from_object_position,
            );
            world_from_core_position =
                world_from_object.transform_point3(-self.shift_core_from_object.get());
        }

        if let Some(core_from_object_rotation) = self.rotation_core_from_object.get() {
            world_from_core_rotation =
                *world_from_object_rotation * core_from_object_rotation.inverse();
        }

        let solver = NextPsiSolver::new(&core);
        solver.set_transformation(
            &world_from_core_rotation,
            &world_from_core_position,
            optimize_for_repeated_calls,
        );
    }

    pub fn async_add_speed_object_world(&self, speed: &Vec3) {
        self.ensure_in_simulation();
        let core = self.physical_core.get();
        core.speed_change.set(core.speed_change.get() + *speed);
    }

    pub fn async_add_rotation_speed_object_core(&self, rotation_speed: &Vec3) {
        self.ensure_in_simulation();
        let core = self.physical_core.get();
        core.rotation_speed_change
            .set(core.rotation_speed_change.get() + *rotation_speed);
    }

    pub fn async_push_object_world(&self, position_world: &Vec3, impulse_world: &Vec3) {
        self.ensure_in_simulation();
        let core = self.physical_core.get();
        let mut world_from_core = Affine3::default();
        core.calculate_at_matrix(
            self.environment.get().current_time.get(),
            &mut world_from_core,
        );

        let rotation_core_from_world = world_from_core.matrix3.transpose();
        let position_core =
            rotation_core_from_world * (*position_world - world_from_core.translation);
        let impulse_core = rotation_core_from_world * *impulse_world;
        core.async_push_core(&position_core, &impulse_core, impulse_world);
    }

    pub fn ensure_in_simulation(&self) {
        if self.flags.get().object_movement_state != MovementType::NotSimulated {
            self.physical_core.get().reset_freeze_check_values();
        } else {
            self.environment
                .get()
                .add_revive_core(&self.friction_core.get());
        }
    }
}
