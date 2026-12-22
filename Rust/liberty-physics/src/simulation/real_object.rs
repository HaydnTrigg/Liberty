use std::cell::Cell;
use std::rc::{Rc, Weak};

use crate::collisions::*;
use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;
use crate::world::*;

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
    pub rotation_core_from_object: Cell<Option<FloatQuaternion>>,
    pub shift_core_from_object: Cell<FloatPoint>,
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
        world_from_object_rotation: &FloatQuaternion,
        position: &FloatPoint,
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
            shift_core_from_object: Cell::new(FloatPoint::default()),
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
        let mut shift_core_from_object = real_object.shift_core_from_object.get();
        shift_core_from_object.set_to_zero();
        real_object
            .shift_core_from_object
            .set(shift_core_from_object);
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

    pub fn set_new_object_from_core(&self, object_from_core: &TransformMatrix) {
        let mut core_from_object = TransformMatrix::default();
        core_from_object.set_orthonormal_inverse(object_from_core);
        let mut flags = self.flags.get();
        let mut shift_core_from_object = self.shift_core_from_object.get();
        if core_from_object.translation.squared_length()
            < NumericLimits::WORLD_RESOLUTION * NumericLimits::WORLD_RESOLUTION
        {
            flags.shift_core_from_object_is_zero = true;
            shift_core_from_object.set_to_zero();
        } else {
            shift_core_from_object.set(&core_from_object.translation);
            flags.shift_core_from_object_is_zero = false;
        }
        self.flags.set(flags);
        self.shift_core_from_object.set(shift_core_from_object);
        let transform = object_from_core;
        if transform.get_element(0, 0) == 1.0
            && transform.get_element(1, 1) == 1.0
            && transform.get_element(2, 2) == 1.0
        {
            self.rotation_core_from_object.set(None);
        } else {
            let mut core_from_object_rotation = FloatQuaternion::default();
            core_from_object_rotation.set_from_matrix(&core_from_object);
            core_from_object_rotation.normalize();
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
            rotation_world_from_core_calm_reference[0]
                .set(&core.rotation_world_from_core_next_psi.get());
            core.rotation_world_from_core_calm_reference
                .set(rotation_world_from_core_calm_reference);
            let mut position_world_from_core_calm_reference =
                core.position_world_from_core_calm_reference.get();
            position_world_from_core_calm_reference[0]
                .set(&core.position_world_from_core_last_psi.get());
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

    pub fn get_world_from_object_at(&self, world_from_object_out: &mut TransformMatrix) {
        self.calculate_at_matrix(
            self.environment.get().current_time.get(),
            world_from_object_out,
        );
    }

    pub fn get_world_from_object_rotation_at(
        &self,
        world_from_object_rotation: &mut FloatQuaternion,
        position: &mut FloatPoint,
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
        world_from_object_out: &mut TransformMatrix,
    ) {
        let mut world_from_object_rotation = FloatQuaternion::default();
        let core = self.physical_core.get();
        core.calculate_rotation_at(current_time, &mut world_from_object_rotation);
        core.calculate_position_at(current_time, &mut world_from_object_out.translation);
        world_from_object_rotation.get_rotation_matrix(world_from_object_out);

        if !self.flags.get().shift_core_from_object_is_zero {
            let transform = *world_from_object_out;
            transform.transform_point(
                &self.shift_core_from_object.get(),
                &mut world_from_object_out.translation,
            );
        }

        if let Some(core_from_object_rotation) = self.rotation_core_from_object.get() {
            let rotation = world_from_object_rotation;
            world_from_object_rotation.set_product(&rotation, &core_from_object_rotation);
            world_from_object_rotation.get_rotation_matrix(world_from_object_out);
        }
    }

    pub fn calculate_at_quaternion(
        &self,
        current_time: PhysicsTime,
        world_from_object_rotation_out: &mut FloatQuaternion,
        position_out: &mut FloatPoint,
    ) {
        let core = self.physical_core.get();
        core.calculate_rotation_at(current_time, world_from_object_rotation_out);
        core.calculate_position_at(current_time, position_out);

        if !self.flags.get().shift_core_from_object_is_zero {
            let mut world_from_object = TransformMatrix::default();
            world_from_object_rotation_out.get_rotation_matrix(&mut world_from_object);
            world_from_object.translation.set(position_out);
            world_from_object.transform_point(&self.shift_core_from_object.get(), position_out);
        }

        if let Some(core_from_object_rotation) = self.rotation_core_from_object.get() {
            let rotation = *world_from_object_rotation_out;
            world_from_object_rotation_out.set_product(&rotation, &core_from_object_rotation);
        }
    }

    pub fn initialize_object_core(
        &self,
        environment: &Rc<PhysicsEnvironment>,
        real_object_template: &RealObjectTemplate,
    ) {
        let mut mass_center = FloatPoint::default();
        let mut mass_axis = FloatQuaternion::default();
        let mut object_from_core = TransformMatrix::default();
        mass_axis.set_identity();

        let object_type = self.object_type.get();

        if let Some(mass_center_override) = real_object_template.mass_center_override {
            mass_center.set(&mass_center_override.translation);
        } else {
            self.surface_manager.get_mass_center(&mut mass_center);
        }

        mass_axis.get_rotation_matrix(&mut object_from_core);
        object_from_core.translation.set(&mass_center);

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
        let mut rotation_inertia = core.rotation_inertia.get();

        if real_object_template.rotation_inertia_is_factor {
            let mut shape_rotation_inertia = FloatPoint::default();
            match object_type {
                ObjectType::Polygon => {
                    self.surface_manager
                        .get_rotation_inertia(&mut shape_rotation_inertia);
                }
                ObjectType::Ball => {
                    let ball_inertia = (2.0f32 / 5.0f32) * radius * radius;
                    shape_rotation_inertia.set_xyz(ball_inertia, ball_inertia, ball_inertia);
                }
                _ => unreachable!(),
            }

            rotation_inertia.set_pairwise_product(
                &shape_rotation_inertia,
                &real_object_template.rotation_inertia,
            );
            rotation_inertia.multiply(mass);
        } else {
            rotation_inertia.set(&real_object_template.rotation_inertia);
        }

        if real_object_template.auto_check_rotation_inertia != 0.0 {
            let min_inertia_value =
                rotation_inertia.length() * real_object_template.auto_check_rotation_inertia;
            let mut axis = 0;
            while axis < 3 {
                if rotation_inertia.coordinates[axis] < min_inertia_value {
                    rotation_inertia.coordinates[axis] = min_inertia_value;
                }
                axis += 1;
            }
        }

        rotation_inertia.hesse_value = mass;
        core.rotation_inertia.set(rotation_inertia);

        core.speed_damp_factor
            .set(real_object_template.speed_damp_factor);
        let mut rotation_speed_damp_factor = core.rotation_speed_damp_factor.get();
        rotation_speed_damp_factor.set(&real_object_template.rotation_speed_damp_factor);
        core.rotation_speed_damp_factor
            .set(rotation_speed_damp_factor);

        let mut core_from_object = TransformMatrix::default();
        core_from_object.set_orthonormal_inverse(&object_from_core);

        let mut rotation_speed = core.rotation_speed.get();
        rotation_speed.set_to_zero();
        core.rotation_speed.set(rotation_speed);
        let mut speed = core.speed.get();
        speed.set_to_zero();
        core.speed.set(speed);

        core.recalculate_derived_values();
        core.transform_psi_matrices_core(&object_from_core);
        let simulation_event = SimulationEvent::new(
            environment,
            environment.time_of_next_psi.get() - environment.current_time.get(),
        );
        core.calculate_next_psi_matrix_zero_speed(&simulation_event);
    }

    pub fn get_geometric_center_world_space(&self, geometric_center_out: &mut FloatPoint) {
        let world_from_core = self.physical_core.get().world_from_core_last_psi.get();
        geometric_center_out.set(&world_from_core.translation);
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
        world_from_object_rotation: &FloatQuaternion,
        world_from_object_position: &FloatPoint,
        optimize_for_repeated_calls: bool,
    ) {
        let core = self.physical_core.get();
        let mut world_from_core_rotation = *world_from_object_rotation;
        let mut world_from_core_position = *world_from_object_position;

        if !self.flags.get().shift_core_from_object_is_zero {
            let mut world_from_object = TransformMatrix::default();
            world_from_object_rotation.get_rotation_matrix(&mut world_from_object);

            world_from_object
                .translation
                .set(world_from_object_position);
            let mut inverse_core_from_object_shift = FloatPoint::default();
            inverse_core_from_object_shift.set_negative(&self.shift_core_from_object.get());
            world_from_object.transform_point(
                &inverse_core_from_object_shift,
                &mut world_from_core_position,
            );
        }

        if let Some(core_from_object_rotation) = self.rotation_core_from_object.get() {
            world_from_core_rotation
                .set_unit_quotient(world_from_object_rotation, &core_from_object_rotation);
        }

        let solver = NextPsiSolver::new(&core);
        solver.set_transformation(
            &world_from_core_rotation,
            &world_from_core_position,
            optimize_for_repeated_calls,
        );
    }

    pub fn async_add_speed_object_world(&self, speed: &FloatPoint) {
        self.ensure_in_simulation();
        let core = self.physical_core.get();
        let mut speed_change = core.speed_change.get();
        speed_change.add_in_place(speed);
        core.speed_change.set(speed_change);
    }

    pub fn async_add_rotation_speed_object_core(&self, rotation_speed: &FloatPoint) {
        self.ensure_in_simulation();
        let core = self.physical_core.get();
        let mut rotation_speed_change = core.rotation_speed_change.get();
        rotation_speed_change.add_in_place(rotation_speed);
        core.rotation_speed_change.set(rotation_speed_change);
    }

    pub fn async_push_object_world(&self, position_world: &FloatPoint, impulse_world: &FloatPoint) {
        self.ensure_in_simulation();
        let core = self.physical_core.get();
        let mut world_from_core = TransformMatrix::default();
        core.calculate_at_matrix(
            self.environment.get().current_time.get(),
            &mut world_from_core,
        );

        let mut impulse_core = FloatPoint::default();
        let mut position_core = FloatPoint::default();
        world_from_core.inverse_transform_point(position_world, &mut position_core);
        world_from_core.inverse_transform_vector(impulse_world, &mut impulse_core);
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
