use std::cell::{Cell, RefCell};
use std::cmp::Ordering;
use std::rc::{Rc, Weak};

use crate::collisions::*;
use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;
use crate::world::*;

pub struct Core {
    this: Weak<Core>,
    pub fast_piling_allowed: Cell<bool>,
    pub physically_unmovable: Cell<bool>,
    pub is_in_revive_list: Cell<bool>,
    pub rotation_inertias_are_equal: Cell<bool>,
    pub upper_limit_radius: Cell<f32>,
    pub max_surface_deviation: Cell<f32>,
    pub rotation_inertia: Cell<FloatPoint>,
    pub rotation_speed_damp_factor: Cell<FloatPoint>,
    pub inverse_rotation_inertia: Cell<FloatPoint>,
    pub speed_damp_factor: Cell<f32>,
    pub inverse_object_diameter: Cell<f32>,
    pub objects: RefCell<Vec<Rc<RealObject>>>,
    pub friction_info: RefCell<CoreFrictionInfo>,
    pub movement_state: Cell<MovementType>,
    pub temporarily_unmovable: Cell<bool>,
    pub time_of_last_psi: Cell<PhysicsTime>,
    pub inverse_delta_time: Cell<f32>,
    pub rotation_speed_change: Cell<FloatPoint>,
    pub speed_change: Cell<FloatPoint>,
    pub rotation_speed: Cell<FloatPoint>,
    pub speed: Cell<FloatPoint>,
    pub position_world_from_core_last_psi: Cell<FloatPoint>,
    pub delta_world_from_core_psis: Cell<FloatPoint>,
    pub rotation_world_from_core_last_psi: Cell<FloatQuaternion>,
    pub rotation_world_from_core_next_psi: Cell<FloatQuaternion>,
    pub world_from_core_last_psi: Cell<TransformMatrix>,
    pub rotation_axis_world_space: Cell<FloatPoint>,
    pub current_speed: Cell<f32>,
    pub absolute_omega: Cell<f32>,
    pub max_surface_rotation_speed: Cell<f32>,
    pub serial_number: Cell<i32>,
    pub controllers_of_core: RefCell<Vec<Rc<dyn IController>>>,
    pub environment: WeakLink<PhysicsEnvironment>,
    pub simulation_unit_of_core: Link<SimulationUnit>,
    pub time_of_calm_reference: Cell<[PhysicsTime; 2]>,
    pub rotation_world_from_core_calm_reference: Cell<[FloatQuaternion; 2]>,
    pub position_world_from_core_calm_reference: Cell<[FloatPoint; 2]>,
    pub union_find_parent: OptLink<Core>,
    pub old_sync_info: Cell<Option<OldSyncRotation>>,
    pub min_distance_event_timestamp: Cell<i32>,
}

impl ISerialNumbered for Core {
    fn serial_number(&self) -> i32 {
        self.serial_number.get()
    }
}

pub struct TestSurfacePoint<'a> {
    pub core: &'a Core,
    pub core_point: &'a FloatPoint,
    pub translation_speed: &'a FloatPoint,
    pub rotation_speed: &'a FloatPoint,
}

impl Core {
    pub const OBJECT_MOVING_FAST_SPEED: f32 = 1.0;
    pub const MINIMAL_TRANSLATION_SPEED_PER_PSI_SHORT: f32 = 0.01;
    pub const MINIMAL_ROTATION_SPEED_PER_PSI_SHORT: f32 = 0.005;
    pub const MINIMAL_TRANSLATION_SPEED_PER_PSI_LONG: f32 = 0.1;
    pub const MINIMAL_ROTATION_SPEED_PER_PSI_LONG: f32 = 0.2;
    pub const FORCED_CALM_DOWN_TIME: f32 = 4.0;
    pub const FREEZE_CHECK_TIME: f32 = 0.3;

    pub fn new(
        real_object: &Rc<RealObject>,
        world_from_object_rotation: &FloatQuaternion,
        position: &FloatPoint,
        physically_unmovable: bool,
    ) -> Rc<Core> {
        let core = Rc::new_cyclic(|this| Core {
            this: this.clone(),
            fast_piling_allowed: Cell::new(false),
            physically_unmovable: Cell::new(false),
            is_in_revive_list: Cell::new(false),
            rotation_inertias_are_equal: Cell::new(false),
            upper_limit_radius: Cell::new(0.0),
            max_surface_deviation: Cell::new(0.0),
            rotation_inertia: Cell::new(FloatPoint::default()),
            rotation_speed_damp_factor: Cell::new(FloatPoint::default()),
            inverse_rotation_inertia: Cell::new(FloatPoint::default()),
            speed_damp_factor: Cell::new(0.0),
            inverse_object_diameter: Cell::new(0.0),
            objects: RefCell::new(Vec::with_capacity(1)),
            friction_info: RefCell::new(CoreFrictionInfo::None),
            movement_state: Cell::new(MovementType::None),
            temporarily_unmovable: Cell::new(false),
            time_of_last_psi: Cell::new(PhysicsTime::default()),
            inverse_delta_time: Cell::new(0.0),
            rotation_speed_change: Cell::new(FloatPoint::default()),
            speed_change: Cell::new(FloatPoint::default()),
            rotation_speed: Cell::new(FloatPoint::default()),
            speed: Cell::new(FloatPoint::default()),
            position_world_from_core_last_psi: Cell::new(FloatPoint::default()),
            delta_world_from_core_psis: Cell::new(FloatPoint::default()),
            rotation_world_from_core_last_psi: Cell::new(FloatQuaternion::default()),
            rotation_world_from_core_next_psi: Cell::new(FloatQuaternion::default()),
            world_from_core_last_psi: Cell::new(TransformMatrix::default()),
            rotation_axis_world_space: Cell::new(FloatPoint::default()),
            current_speed: Cell::new(0.0),
            absolute_omega: Cell::new(0.0),
            max_surface_rotation_speed: Cell::new(0.0),
            serial_number: Cell::new(0),
            controllers_of_core: RefCell::new(Vec::new()),
            environment: WeakLink::empty(),
            simulation_unit_of_core: Link::empty(),
            time_of_calm_reference: Cell::new([PhysicsTime::default(); 2]),
            rotation_world_from_core_calm_reference: Cell::new([FloatQuaternion::default(); 2]),
            position_world_from_core_calm_reference: Cell::new([FloatPoint::default(); 2]),
            union_find_parent: OptLink::none(),
            old_sync_info: Cell::new(None),
            min_distance_event_timestamp: Cell::new(0),
        });

        core.initialize(real_object);
        core.physically_unmovable.set(physically_unmovable);

        core.environment
            .get()
            .simulation_units_manager
            .add_unit_to_manager(&core.simulation_unit_of_core.get());

        let mut rotation_world_from_core_last_psi = *world_from_object_rotation;
        rotation_world_from_core_last_psi.normalize();
        core.rotation_world_from_core_last_psi
            .set(rotation_world_from_core_last_psi);
        core.rotation_world_from_core_next_psi
            .set(rotation_world_from_core_last_psi);
        let mut position_world_from_core_last_psi = core.position_world_from_core_last_psi.get();
        position_world_from_core_last_psi.set(position);
        core.position_world_from_core_last_psi
            .set(position_world_from_core_last_psi);
        let mut delta_world_from_core_psis = core.delta_world_from_core_psis.get();
        delta_world_from_core_psis.set_to_zero();
        core.delta_world_from_core_psis
            .set(delta_world_from_core_psis);

        let mut world_from_core_last_psi = core.world_from_core_last_psi.get();
        rotation_world_from_core_last_psi.get_rotation_matrix(&mut world_from_core_last_psi);
        world_from_core_last_psi.translation.set(position);
        core.world_from_core_last_psi.set(world_from_core_last_psi);

        core.set_radius(1000.0, 1000.0);
        core
    }

    pub fn rc(&self) -> Rc<Core> {
        self.this.upgrade().unwrap()
    }

    fn is_this(&self, core: &Rc<Core>) -> bool {
        std::ptr::eq(Rc::as_ptr(core), self)
    }

    fn object_count(&self) -> i32 {
        self.objects.borrow().len() as i32
    }

    fn object_at(&self, object_index: i32) -> Rc<RealObject> {
        self.objects.borrow()[object_index as usize].clone()
    }

    fn set_object_movement_state(real_object: &RealObject, movement_state: MovementType) {
        let mut flags = real_object.flags.get();
        flags.object_movement_state = movement_state;
        real_object.flags.set(flags);
    }

    pub fn calculate_rotation_at(&self, current_time: PhysicsTime, rotation: &mut FloatQuaternion) {
        let time_since_last_psi = current_time - self.time_of_last_psi.get();
        rotation.set_interpolate_smoothly(
            &self.rotation_world_from_core_last_psi.get(),
            &self.rotation_world_from_core_next_psi.get(),
            time_since_last_psi * self.inverse_delta_time.get(),
        );
    }

    pub fn calculate_position_at(&self, current_time: PhysicsTime, position: &mut FloatPoint) {
        let time_since_last_psi = current_time - self.time_of_last_psi.get();
        position.add_multiple(
            &self.position_world_from_core_last_psi.get(),
            &self.delta_world_from_core_psis.get(),
            time_since_last_psi,
        );
    }

    pub fn clip_velocity(&self, velocity: &mut FloatPoint, angular_velocity: &mut FloatPoint) {
        let environment = self.environment.get();
        let anomaly_manager = environment.anomaly_manager.clone();
        let square_rotation_speed = angular_velocity.squared_length();
        let max_rotation_speed = anomaly_manager.max_angular_velocity_per_psi.get()
            * environment.inverse_delta_psi_time();
        let squared_max_rotation_speed = max_rotation_speed * max_rotation_speed;
        if square_rotation_speed > squared_max_rotation_speed {
            anomaly_manager.max_angular_velocity_exceeded(self, angular_velocity);
        }

        let max_speed = anomaly_manager.max_velocity.get();
        let squared_max_speed = max_speed * max_speed;
        let square_speed = velocity.squared_length();
        if square_speed > squared_max_speed {
            anomaly_manager.max_velocity_exceeded(velocity);
        }
    }

    pub fn required_old_sync_info(&self) -> OldSyncRotation {
        self.old_sync_info
            .get()
            .unwrap_or_else(|| panic!("The core has no saved rotation state."))
    }

    pub fn calculate_next_psi_matrix(&self, cores_needing_next_psi_matrix: &mut Vec<Rc<Core>>) {
        cores_needing_next_psi_matrix.push(self.rc());
    }

    pub fn ensure_core_in_simulation_delayed(&self) {
        self.environment.get().add_revive_core(&self.rc());
    }

    pub fn revive_simulation_core(&self) -> bool {
        let core = self;

        let mut object_index = core.object_count() - 1;
        while object_index >= 0 {
            let real_object = core.object_at(object_index);
            Core::set_object_movement_state(&real_object, MovementType::Moving);
            object_index -= 1;
        }

        core.initialize_core_for_simulation();
        let environment = self.environment.get();
        let simulation_event = SimulationEvent::new(
            &environment,
            environment.time_of_next_psi.get() - environment.current_time.get(),
        );
        core.calculate_next_psi_matrix_zero_speed(&simulation_event);

        let friction_system_was_grown = core.grow_friction_system();

        let mut object_index = core.object_count() - 1;
        while object_index >= 0 {
            let real_object = core.object_at(object_index);
            core.environment
                .get()
                .world
                .get()
                .object_changed(&real_object, PhysicsObjectEvent::Revived);
            object_index -= 1;
        }

        friction_system_was_grown
    }

    pub fn fire_event_object_frozen(&self) {
        let mut object_index = self.object_count() - 1;
        while object_index >= 0 {
            let real_object = self.object_at(object_index);
            self.environment
                .get()
                .world
                .get()
                .object_changed(&real_object, PhysicsObjectEvent::Frozen);
            object_index -= 1;
        }
    }

    pub fn freeze_simulation_core(&self) {
        let core = self;
        core.stop_physical_movement();

        self.fire_event_object_frozen();
    }

    pub fn get_surface_speed_on_test(
        &self,
        core_point: &FloatPoint,
        center_speed_world: &FloatPoint,
        rotation_speed_core: &FloatPoint,
        speed_world_out: &mut FloatPoint,
    ) {
        let mut speed_core = FloatPoint::default();
        speed_core.calculate_cross_product(rotation_speed_core, core_point);
        self.world_from_core_last_psi
            .get()
            .transform_vector(&speed_core, speed_world_out);
        speed_world_out.add_in_place(center_speed_world);
    }

    pub fn get_surface_speed_world(
        &self,
        position_world: &FloatPoint,
        speed_world_out: &mut FloatPoint,
    ) {
        let world_from_core_last_psi = self.world_from_core_last_psi.get();
        let mut angular_velocity_world = FloatPoint::default();
        world_from_core_last_psi
            .transform_vector(&self.rotation_speed.get(), &mut angular_velocity_world);
        let relative_position = *position_world - world_from_core_last_psi.translation;
        let mut rotational_speed = FloatPoint::default();
        rotational_speed.calculate_cross_product(&angular_velocity_world, &relative_position);
        speed_world_out.add(&self.speed.get(), &rotational_speed);
    }

    pub fn get_surface_speed_difference_on_test(
        TestSurfacePoint {
            core: this_core,
            core_point: this_core_point,
            translation_speed: this_translation_speed,
            rotation_speed: this_rotation_speed,
        }: TestSurfacePoint,
        TestSurfacePoint {
            core: other_core,
            core_point: other_core_point,
            translation_speed: other_translation_speed,
            rotation_speed: other_rotation_speed,
        }: TestSurfacePoint,
        speed_difference_out: &mut FloatPoint,
    ) {
        let mut this_surface_speed = FloatPoint::default();
        let mut other_surface_speed = FloatPoint::default();
        if !this_core.physically_unmovable.get() {
            this_core.get_surface_speed_on_test(
                this_core_point,
                this_translation_speed,
                this_rotation_speed,
                &mut this_surface_speed,
            );
        } else {
            this_surface_speed.set_to_zero();
        }

        if !other_core.physically_unmovable.get() {
            other_core.get_surface_speed_on_test(
                other_core_point,
                other_translation_speed,
                other_rotation_speed,
                &mut other_surface_speed,
            );
        } else {
            other_surface_speed.set_to_zero();
        }
        speed_difference_out.subtract(&this_surface_speed, &other_surface_speed);
    }

    pub fn calculate_worst_case_virtual_mass(&self, core_point: &FloatPoint) -> f32 {
        let mut worst_direction = FloatPoint::default();
        worst_direction.coordinates[0] = core_point.coordinates[1] * core_point.coordinates[1]
            + core_point.coordinates[2] * core_point.coordinates[2];
        worst_direction.coordinates[1] = core_point.coordinates[0] * core_point.coordinates[0]
            + core_point.coordinates[2] * core_point.coordinates[2];
        worst_direction.coordinates[2] = core_point.coordinates[0] * core_point.coordinates[0]
            + core_point.coordinates[1] * core_point.coordinates[1];
        let direction = worst_direction;
        worst_direction.set_pairwise_product(&direction, &self.inverse_rotation_inertia.get());
        let mut max_inverse_inertia = worst_direction.coordinates[0];
        if worst_direction.coordinates[1] > max_inverse_inertia {
            max_inverse_inertia = worst_direction.coordinates[1];
        }
        if worst_direction.coordinates[2] > max_inverse_inertia {
            max_inverse_inertia = worst_direction.coordinates[2];
        }
        let inverse_virtual_mass = self.inverse_mass() + max_inverse_inertia;

        1.0 / inverse_virtual_mass
    }

    pub fn revive_adjacent_to_unmovable(&self) {
        let mut object_index = self.object_count() - 1;
        while object_index >= 0 {
            let real_object = self.object_at(object_index);
            let mut friction_synapse = real_object.friction_synapses.get();
            while let Some(current_synapse) = friction_synapse {
                let next_synapse = current_synapse.next.get();

                let contact_point = current_synapse.contact_point.get();
                let friction_system = contact_point.friction_system();
                friction_system.union_find_necessary.set(true);
                let mut other_core = contact_point
                    .get_synapse(0)
                    .owner_object
                    .physical_core
                    .get();
                if self.is_this(&other_core) {
                    other_core = contact_point
                        .get_synapse(1)
                        .owner_object
                        .physical_core
                        .get();
                }
                if other_core.physically_unmovable.get() {
                    contact_point.delete();
                } else {
                    other_core.ensure_all_core_objects_in_simulation();
                    contact_point.recalculate_friction_values();
                    let impact_solver = LongTermImpactSolver::new();
                    contact_point.read_materials_for_contact_situation(&impact_solver);
                    contact_point.calculate_worst_case_virtual_mass();
                }
                friction_synapse = next_synapse;
            }
            object_index -= 1;
        }
    }

    pub fn values_changed_recalculate_redundants(&self) {
        self.recalculate_derived_values();

        let object_movement_state;
        if self.physically_unmovable.get() {
            object_movement_state = MovementType::Static;
            self.movement_state.set(MovementType::NotSimulated);
        } else {
            if self.movement_state.get() > MovementType::NotSimulated {
                self.movement_state.set(MovementType::NotSimulated);
            }
            object_movement_state = self.movement_state.get();
        }

        let mut object_index = self.object_count() - 1;
        while object_index >= 0 {
            let real_object = self.object_at(object_index);
            Core::set_object_movement_state(&real_object, object_movement_state);
            object_index -= 1;
        }

        if !self.physically_unmovable.get() {
            self.ensure_core_to_be_in_simulation();

            let mut object_index = self.object_count() - 1;
            while object_index >= 0 {
                let real_object = self.object_at(object_index);
                object_index -= 1;

                let mut friction_synapse = real_object.friction_synapses.get();
                let friction_system = match &friction_synapse {
                    None => continue,
                    Some(first_synapse) => first_synapse.contact_point.get().friction_system(),
                };

                while let Some(current_synapse) = friction_synapse {
                    let contact_point = current_synapse.contact_point.get();
                    let next_friction_system = contact_point.friction_system();
                    if !Rc::ptr_eq(&next_friction_system, &friction_system) {
                        friction_system.merge_friction_system(&next_friction_system);
                    }
                    let impact_solver = LongTermImpactSolver::new();
                    contact_point.recalculate_friction_values();
                    contact_point.read_materials_for_contact_situation(&impact_solver);
                    contact_point.calculate_worst_case_virtual_mass();
                    friction_synapse = current_synapse.next.get();
                }
            }
        } else {
            self.stop_movement_without_collision_recheck();

            self.revive_adjacent_to_unmovable();

            let mut object_index = self.object_count() - 1;
            while object_index >= 0 {
                let real_object = self.object_at(object_index);
                let mut friction_synapse = real_object.friction_synapses.get();
                while let Some(current_synapse) = friction_synapse {
                    let next_synapse = current_synapse.next.get();
                    let contact_point = current_synapse.contact_point.get();
                    let mut _other_core = contact_point
                        .get_synapse(0)
                        .owner_object
                        .physical_core
                        .get();
                    if self.is_this(&_other_core) {
                        _other_core = contact_point
                            .get_synapse(1)
                            .owner_object
                            .physical_core
                            .get();
                    }

                    friction_synapse = next_synapse;
                }
                object_index -= 1;
            }
        }
    }

    pub fn calculate_correct_virtual_mass(
        &self,
        core_point: &FloatPoint,
        direction_core: &FloatPoint,
        direction_world: &FloatPoint,
    ) -> f32 {
        let mut test_center_speed = FloatPoint::default();
        let mut test_rotation_speed = FloatPoint::default();
        self.test_push_core(
            core_point,
            direction_core,
            direction_world,
            &mut test_center_speed,
            &mut test_rotation_speed,
        );

        let mut test_surface_speed = FloatPoint::default();
        self.get_surface_speed_on_test(
            core_point,
            &test_center_speed,
            &test_rotation_speed,
            &mut test_surface_speed,
        );
        let speed_after_test_push = test_surface_speed.length();
        1.0 / speed_after_test_push
    }

    pub fn get_energy_on_test(&self, speed: &FloatPoint, rotation_speed: &FloatPoint) -> f32 {
        let mut energy = speed.squared_length() * self.mass();
        let mut squared_rotation_speed = FloatPoint::default();
        squared_rotation_speed.set_pairwise_product(rotation_speed, rotation_speed);
        energy += squared_rotation_speed.dot_product(&self.rotation_inertia.get());
        0.5 * energy
    }

    pub fn set_radius(&self, upper_limit: f32, max_deviation: f32) {
        self.upper_limit_radius.set(upper_limit);
        self.max_surface_deviation.set(max_deviation);
    }

    pub fn calculate_at_matrix(
        &self,
        current_time: PhysicsTime,
        world_from_core_out: &mut TransformMatrix,
    ) {
        if self.movement_state.get().is_simulated() {
            let time_since_last_psi = current_time - self.time_of_last_psi.get();
            if time_since_last_psi != 0.0 {
                let mut rotation = FloatQuaternion::default();
                rotation.set_interpolate_smoothly(
                    &self.rotation_world_from_core_last_psi.get(),
                    &self.rotation_world_from_core_next_psi.get(),
                    time_since_last_psi * self.inverse_delta_time.get(),
                );
                rotation.get_rotation_matrix(world_from_core_out);
                world_from_core_out.translation.add_multiple(
                    &self.position_world_from_core_last_psi.get(),
                    &self.delta_world_from_core_psis.get(),
                    time_since_last_psi,
                );
                return;
            }
        }
        *world_from_core_out = self.world_from_core_last_psi.get();
    }

    pub fn abort_all_async_pushes(&self) {
        let mut rotation_speed_change = self.rotation_speed_change.get();
        rotation_speed_change.set_to_zero();
        self.rotation_speed_change.set(rotation_speed_change);
        let mut speed_change = self.speed_change.get();
        speed_change.set_to_zero();
        self.speed_change.set(speed_change);
    }

    pub fn global_damp_core(&self, delta_time: f32) {
        let core = self;

        if core.movement_state.get() >= MovementType::Slow {
            let slow_extra_damping = 0.1f32;
            let slow_extra_rotation_damping =
                FloatPoint::new(slow_extra_damping, slow_extra_damping, slow_extra_damping);
            let rotation_damp_factor =
                core.rotation_speed_damp_factor.get() + slow_extra_rotation_damping;

            core.damp_object(
                delta_time,
                &rotation_damp_factor,
                core.speed_damp_factor.get() + slow_extra_damping,
            );
        } else {
            core.damp_object(
                delta_time,
                &core.rotation_speed_damp_factor.get(),
                core.speed_damp_factor.get(),
            );
        }
    }

    pub fn async_center_push_core_multiple_world(&self, delta_speed: &FloatPoint, factor: f32) {
        let mut speed_change = self.speed_change.get();
        speed_change.add_multiple_in_place(delta_speed, factor * self.inverse_mass());
        self.speed_change.set(speed_change);
    }

    pub fn damp_object(
        &self,
        delta_time: f32,
        rotation_factor: &FloatPoint,
        mut speed_factor: f32,
    ) {
        let rotation_damping = *rotation_factor * delta_time;

        let squared_length = rotation_damping.squared_length();

        let mut rotation_scale = FloatPoint::default();
        if squared_length < 0.5 {
            rotation_scale.set_xyz(
                1.0 - rotation_damping.coordinates[0],
                1.0 - rotation_damping.coordinates[1],
                1.0 - rotation_damping.coordinates[2],
            );
        } else {
            rotation_scale.set_xyz(
                (-rotation_damping.coordinates[0]).exp(),
                (-rotation_damping.coordinates[1]).exp(),
                (-rotation_damping.coordinates[2]).exp(),
            );
        }

        let speed_damping = speed_factor * delta_time;
        if speed_damping < 0.9 {
            speed_factor = 1.0 - speed_damping;
        } else {
            speed_factor = (-speed_damping).exp();
        }
        let core = self;
        let mut rotation_speed = core.rotation_speed.get();
        let current_rotation_speed = rotation_speed;
        rotation_speed.set_pairwise_product(&current_rotation_speed, &rotation_scale);
        core.rotation_speed.set(rotation_speed);
        let mut speed = core.speed.get();
        speed.multiply(speed_factor);
        core.speed.set(speed);
    }

    pub fn set_rotation_inertia(&self, rotation_inertia: &FloatPoint) {
        let mut own_rotation_inertia = self.rotation_inertia.get();
        own_rotation_inertia.set(rotation_inertia);
        self.rotation_inertia.set(own_rotation_inertia);
        self.recalculate_derived_values();
    }

    pub fn async_push_core(
        &self,
        core_point: &FloatPoint,
        impulse_in_core: &FloatPoint,
        impulse_in_world: &FloatPoint,
    ) {
        let mut rotation_change = FloatPoint::default();
        let mut center_change = FloatPoint::default();
        self.test_push_core(
            core_point,
            impulse_in_core,
            impulse_in_world,
            &mut center_change,
            &mut rotation_change,
        );

        let mut rotation_speed_change = self.rotation_speed_change.get();
        rotation_speed_change.add_in_place(&rotation_change);
        self.rotation_speed_change.set(rotation_speed_change);
        let mut speed_change = self.speed_change.get();
        speed_change.add_in_place(&center_change);
        self.speed_change.set(speed_change);
    }

    pub fn async_rotation_push_core_multiple_world(
        &self,
        angular_impulse_world: &FloatPoint,
        factor: f32,
    ) {
        let world_from_core = self.world_from_core_last_psi.get();
        let mut angular_impulse_core = FloatPoint::default();
        world_from_core.inverse_transform_vector(angular_impulse_world, &mut angular_impulse_core);

        let mut angular_velocity_change = FloatPoint::default();
        angular_velocity_change
            .set_pairwise_product(&angular_impulse_core, &self.inverse_rotation_inertia.get());
        let mut rotation_speed_change = self.rotation_speed_change.get();
        rotation_speed_change.add_multiple_in_place(&angular_velocity_change, factor);
        self.rotation_speed_change.set(rotation_speed_change);
    }

    pub fn test_push_core(
        &self,
        core_point: &FloatPoint,
        impulse_in_core: &FloatPoint,
        impulse_in_world: &FloatPoint,
        speed_out: &mut FloatPoint,
        rotation_out: &mut FloatPoint,
    ) {
        let mut angular_impulse = FloatPoint::default();
        angular_impulse.calculate_cross_product(core_point, impulse_in_core);
        rotation_out.set_pairwise_product(&angular_impulse, &self.inverse_rotation_inertia.get());
        speed_out.set_multiple(impulse_in_world, self.inverse_mass());
    }

    pub fn async_rotation_push_core_multiple_core(
        &self,
        normalized_core_axis: &FloatPoint,
        rotation_impulse: f32,
    ) {
        let mut angular_velocity_change = FloatPoint::default();
        angular_velocity_change
            .set_pairwise_product(normalized_core_axis, &self.inverse_rotation_inertia.get());
        let mut rotation_speed_change = self.rotation_speed_change.get();
        rotation_speed_change.add_multiple_in_place(&angular_velocity_change, rotation_impulse);
        self.rotation_speed_change.set(rotation_speed_change);
    }

    pub fn commit_all_async_pushes(&self) {
        let mut rotation_speed = self.rotation_speed.get();
        rotation_speed.add_in_place(&self.rotation_speed_change.get());
        self.rotation_speed.set(rotation_speed);
        let mut speed = self.speed.get();
        speed.add_in_place(&self.speed_change.get());
        self.speed.set(speed);
        let mut speed_change = self.speed_change.get();
        speed_change.set_to_zero();
        self.speed_change.set(speed_change);
        let mut rotation_speed_change = self.rotation_speed_change.get();
        rotation_speed_change.set_to_zero();
        self.rotation_speed_change.set(rotation_speed_change);
    }

    pub fn calculate_next_psi_matrix_zero_speed(&self, simulation_event: &SimulationEvent) {
        self.inverse_delta_time
            .set(simulation_event.inverse_delta_time);

        self.rotation_world_from_core_next_psi
            .set(self.rotation_world_from_core_last_psi.get());

        self.absolute_omega.set(0.0);
        let mut speed = self.speed.get();
        speed.set_to_zero();
        self.speed.set(speed);
        let mut delta_world_from_core_psis = self.delta_world_from_core_psis.get();
        delta_world_from_core_psis.set_to_zero();
        self.delta_world_from_core_psis
            .set(delta_world_from_core_psis);
        self.current_speed.set(0.0);
        self.max_surface_rotation_speed.set(0.0);
        let mut rotation_axis_world_space = self.rotation_axis_world_space.get();
        rotation_axis_world_space.set_xyz(1.0, 0.0, 0.0);
        self.rotation_axis_world_space
            .set(rotation_axis_world_space);
    }

    pub fn link_object(&self, real_object: &Rc<RealObject>) {
        self.objects.borrow_mut().push(real_object.clone());
    }

    pub fn unlink_object_and_maybe_destroy(&self, real_object: &RealObject) {
        self.objects.borrow_mut().remove_last(&real_object.rc());
        if self.object_count() == 0 {
            if self.movement_state.get().is_simulated() {
                self.stop_physical_movement();
            }

            self.delete();
        }
    }

    pub fn stop_movement_without_collision_recheck(&self) {
        self.movement_state.set(MovementType::NotSimulated);
        let mut speed = self.speed.get();
        speed.set_to_zero();
        self.speed.set(speed);
        let mut rotation_speed = self.rotation_speed.get();
        rotation_speed.set_to_zero();
        self.rotation_speed.set(rotation_speed);
        let mut speed_change = self.speed_change.get();
        speed_change.set_to_zero();
        self.speed_change.set(speed_change);
        let mut rotation_speed_change = self.rotation_speed_change.get();
        rotation_speed_change.set_to_zero();
        self.rotation_speed_change.set(rotation_speed_change);
        let mut delta_world_from_core_psis = self.delta_world_from_core_psis.get();
        delta_world_from_core_psis.set_to_zero();
        self.delta_world_from_core_psis
            .set(delta_world_from_core_psis);

        let simulation_event = SimulationEvent::new_psi(&self.environment.get());
        self.calculate_next_psi_matrix_zero_speed(&simulation_event);
    }

    pub fn stop_physical_movement(&self) {
        self.stop_movement_without_collision_recheck();
        let environment = self.environment.get();
        let time = environment.current_time.get();
        let mut object_index = self.object_count() - 1;
        while object_index >= 0 {
            let real_object = self.object_at(object_index);
            Core::set_object_movement_state(&real_object, MovementType::NotSimulated);
            environment
                .min_distance_manager
                .get()
                .recheck_octree_element(&real_object);
            let hull_manager = &real_object.hull_manager;
            hull_manager.exit_hull_for_simulation(time);
            if real_object.cache_object.is_some() {
                ObjectCacheManager::invalid_cache_object(&real_object);
            }
            object_index -= 1;
        }
    }

    pub fn reset_freeze_check_values(&self) {
        let time = self.environment.get().current_time.get();
        let mut time_of_calm_reference = self.time_of_calm_reference.get();
        time_of_calm_reference[0] = PhysicsTime::new(time.time());
        time_of_calm_reference[1] = PhysicsTime::new(time.time());
        self.time_of_calm_reference.set(time_of_calm_reference);
    }

    pub fn initialize_core_for_simulation(&self) {
        self.movement_state.set(MovementType::Moving);

        let environment = self.environment.get();
        let time = environment.current_time.get();

        let last_time = PhysicsTime::new(time - PhysicsTime::new(environment.delta_psi_time()));
        self.time_of_last_psi.set(last_time);

        self.reset_freeze_check_values();

        self.time_of_last_psi.set(time);
        let mut object_index = self.object_count() - 1;
        while object_index >= 0 {
            let real_object = self.object_at(object_index);
            Core::set_object_movement_state(&real_object, MovementType::Moving);
            let hull_manager = &real_object.hull_manager;
            hull_manager.initialize_hull_for_simulation();
            real_object.get_all_near_min_distances();
            object_index -= 1;
        }
    }

    pub fn synchronize_with_rotation_z(&self) {
        let mut old_sync_info = OldSyncRotation::new();
        old_sync_info.was_pushed_during_impact_system = false;

        let current_time = self.environment.get().current_time.get();

        old_sync_info.rotation_speed.set(&self.rotation_speed.get());
        old_sync_info.rotation_world_from_core_next_psi =
            self.rotation_world_from_core_next_psi.get();
        self.old_sync_info.set(Some(old_sync_info));

        let mut step_rotation = FloatQuaternion::default();
        step_rotation.set_inverse_product(
            &self.rotation_world_from_core_last_psi.get(),
            &self.rotation_world_from_core_next_psi.get(),
        );
        let mut rotation_world_from_core_next_psi = self.rotation_world_from_core_next_psi.get();
        self.calculate_rotation_at(current_time, &mut rotation_world_from_core_next_psi);
        self.rotation_world_from_core_next_psi
            .set(rotation_world_from_core_next_psi);
        let mut world_from_core_last_psi = self.world_from_core_last_psi.get();
        rotation_world_from_core_next_psi.get_rotation_matrix(&mut world_from_core_last_psi);
        self.calculate_position_at(current_time, &mut world_from_core_last_psi.translation);
        self.world_from_core_last_psi.set(world_from_core_last_psi);

        if !self.rotation_inertias_are_equal.get() {
            let angle_to_speed_factor = 2.0 * self.inverse_delta_time.get();
            let mut rotation_speed = self.rotation_speed.get();
            rotation_speed.set_xyz(
                angle_to_speed_factor * step_rotation.x.asin(),
                angle_to_speed_factor * step_rotation.y.asin(),
                angle_to_speed_factor * step_rotation.z.asin(),
            );
            self.rotation_speed.set(rotation_speed);
        }
    }

    pub fn undo_synchronize_rotation_z(&self) {
        let mut rotation_speed = self.rotation_speed.get();
        rotation_speed.set(&self.required_old_sync_info().rotation_speed);
        self.rotation_speed.set(rotation_speed);
        self.rotation_world_from_core_next_psi.set(
            self.required_old_sync_info()
                .rotation_world_from_core_next_psi,
        );
        self.old_sync_info.set(None);
    }

    pub fn recalculate_derived_values(&self) {
        let mut inverse_inertia = self.inverse_rotation_inertia.get();

        let rotation_inertia = self.rotation_inertia.get();

        inverse_inertia.set_xyz(
            1.0 / rotation_inertia.coordinates[0],
            1.0 / rotation_inertia.coordinates[1],
            1.0 / rotation_inertia.coordinates[2],
        );
        inverse_inertia.hesse_value = 1.0 / self.mass();
        self.inverse_rotation_inertia.set(inverse_inertia);

        let inverse_inertia_differences = FloatPoint::new(
            inverse_inertia.coordinates[1] - inverse_inertia.coordinates[2],
            inverse_inertia.coordinates[2] - inverse_inertia.coordinates[0],
            inverse_inertia.coordinates[0] - inverse_inertia.coordinates[1],
        );

        let squared_difference = inverse_inertia_differences.squared_length();
        let squared_inverse_inertia = inverse_inertia.squared_length();
        const TOLERANCE: f32 = 0.1;
        if squared_difference < squared_inverse_inertia * (TOLERANCE * TOLERANCE) {
            self.rotation_inertias_are_equal.set(true);
        } else {
            self.rotation_inertias_are_equal.set(false);
        }

        self.inverse_object_diameter
            .set(0.5 / self.upper_limit_radius.get());
    }

    pub fn transform_psi_matrices_core(&self, core_transform: &TransformMatrix) {
        let world_from_core_last_psi = self.world_from_core_last_psi.get();
        let mut result = world_from_core_last_psi;
        world_from_core_last_psi.multiply_transform(core_transform, &mut result);
        self.world_from_core_last_psi.set(result);
        let mut position_world_from_core_last_psi = self.position_world_from_core_last_psi.get();
        position_world_from_core_last_psi.set(&result.translation);
        self.position_world_from_core_last_psi
            .set(position_world_from_core_last_psi);
        let mut rotation_world_from_core_last_psi = self.rotation_world_from_core_last_psi.get();
        rotation_world_from_core_last_psi.set_from_matrix(&result);
        self.rotation_world_from_core_last_psi
            .set(rotation_world_from_core_last_psi);
        self.rotation_world_from_core_next_psi
            .set(rotation_world_from_core_last_psi);
    }

    pub fn initialize(&self, real_object: &Rc<RealObject>) {
        self.fast_piling_allowed.set(false);
        self.physically_unmovable.set(false);
        self.is_in_revive_list.set(false);
        self.rotation_inertias_are_equal.set(false);
        self.upper_limit_radius.set(0.0);
        self.max_surface_deviation.set(0.0);
        self.rotation_inertia.set(FloatPoint::default());
        self.rotation_speed_damp_factor.set(FloatPoint::default());
        self.inverse_rotation_inertia.set(FloatPoint::default());
        self.speed_damp_factor.set(0.0);
        self.inverse_object_diameter.set(0.0);
        *self.objects.borrow_mut() = Vec::with_capacity(1);
        *self.friction_info.borrow_mut() = CoreFrictionInfo::None;
        self.movement_state.set(MovementType::None);
        self.temporarily_unmovable.set(false);
        self.time_of_last_psi.set(PhysicsTime::default());
        self.inverse_delta_time.set(0.0);
        self.rotation_speed_change.set(FloatPoint::default());
        self.speed_change.set(FloatPoint::default());
        self.rotation_speed.set(FloatPoint::default());
        self.speed.set(FloatPoint::default());
        self.position_world_from_core_last_psi
            .set(FloatPoint::default());
        self.delta_world_from_core_psis.set(FloatPoint::default());
        self.rotation_world_from_core_last_psi
            .set(FloatQuaternion::default());
        self.rotation_world_from_core_next_psi
            .set(FloatQuaternion::default());
        self.world_from_core_last_psi
            .set(TransformMatrix::default());
        self.rotation_axis_world_space.set(FloatPoint::default());
        self.current_speed.set(0.0);
        self.absolute_omega.set(0.0);
        self.max_surface_rotation_speed.set(0.0);
        self.serial_number.set(0);
        *self.controllers_of_core.borrow_mut() = Vec::new();
        self.time_of_calm_reference.set([PhysicsTime::default(); 2]);
        self.rotation_world_from_core_calm_reference
            .set([FloatQuaternion::default(); 2]);
        self.position_world_from_core_calm_reference
            .set([FloatPoint::default(); 2]);
        self.union_find_parent.set(None);
        self.old_sync_info.set(None);
        self.min_distance_event_timestamp.set(0);

        self.objects.borrow_mut().push(real_object.clone());
        self.environment.set(real_object.environment.get());
        let environment = self.environment.get();
        self.serial_number.set(environment.next_serial_number());

        let simulation_unit_of_core = SimulationUnit::new();
        self.simulation_unit_of_core
            .set(simulation_unit_of_core.clone());
        simulation_unit_of_core.add_core(&self.rc());
        simulation_unit_of_core
            .movement_type
            .set(MovementType::NotSimulated);
        let standard_gravity_controller: Rc<dyn IController> =
            environment.standard_gravity_controller.clone();
        self.add_core_controller(&standard_gravity_controller);
        self.movement_state.set(MovementType::NotSimulated);
    }

    pub fn delete(&self) {
        self.environment.get().remove_revive_core(self);

        if self.physically_unmovable.get() {
            let mut friction_info = self.friction_info.borrow_mut();
            if let Some(friction_info_hash) = friction_info.friction_info_hash_mut() {
                friction_info_hash.delete();
                friction_info.set_friction_info_hash(None);
            }
        } else {
            let mut controller_index = self.controllers_of_core.borrow().len() as i32 - 1;
            while controller_index >= 0 {
                let controller =
                    self.controllers_of_core.borrow()[controller_index as usize].clone();
                controller.core_is_going_to_be_deleted_event(&self.rc());
                controller_index -= 1;
            }
        }
        if self.simulation_unit_of_core.is_set() {
            self.simulation_unit_of_core.get().remove_core(&self.rc());
        }
    }

    fn stayed_near(
        &self,
        reference: i32,
        rotation: &FloatQuaternion,
        max_translation: f32,
        max_rotation: f32,
    ) -> bool {
        let position_reference =
            self.position_world_from_core_calm_reference.get()[reference as usize];
        let rotation_reference =
            self.rotation_world_from_core_calm_reference.get()[reference as usize];
        let upper_limit_radius = self.upper_limit_radius.get();
        self.position_world_from_core_last_psi
            .get()
            .squared_distance_to(&position_reference)
            .partial_cmp(&(max_translation * max_translation))
            != Some(Ordering::Greater)
            && (rotation.estimate_squared_angle_to(&rotation_reference)
                * upper_limit_radius
                * upper_limit_radius)
                .partial_cmp(&(max_rotation * max_rotation))
                != Some(Ordering::Greater)
    }

    pub fn calculate_movement_state(&self, psi_time: PhysicsTime) -> MovementType {
        if self.stayed_near(
            0,
            &self.rotation_world_from_core_next_psi.get(),
            Core::MINIMAL_TRANSLATION_SPEED_PER_PSI_SHORT,
            Core::MINIMAL_ROTATION_SPEED_PER_PSI_SHORT,
        ) {
            return if psi_time - self.time_of_calm_reference.get()[0] > Core::FREEZE_CHECK_TIME {
                MovementType::Calm
            } else {
                MovementType::Slow
            };
        }
        let mut rotation_world_from_core_calm_reference =
            self.rotation_world_from_core_calm_reference.get();
        rotation_world_from_core_calm_reference[0]
            .set(&self.rotation_world_from_core_next_psi.get());
        self.rotation_world_from_core_calm_reference
            .set(rotation_world_from_core_calm_reference);
        let mut position_world_from_core_calm_reference =
            self.position_world_from_core_calm_reference.get();
        position_world_from_core_calm_reference[0]
            .set(&self.position_world_from_core_last_psi.get());
        self.position_world_from_core_calm_reference
            .set(position_world_from_core_calm_reference);
        let mut time_of_calm_reference = self.time_of_calm_reference.get();
        time_of_calm_reference[0] = PhysicsTime::new(psi_time.time());
        self.time_of_calm_reference.set(time_of_calm_reference);

        if self.stayed_near(
            1,
            &self.rotation_world_from_core_last_psi.get(),
            Core::MINIMAL_TRANSLATION_SPEED_PER_PSI_LONG,
            Core::MINIMAL_ROTATION_SPEED_PER_PSI_LONG,
        ) {
            return if psi_time - self.time_of_calm_reference.get()[1] > Core::FORCED_CALM_DOWN_TIME
            {
                MovementType::Calm
            } else {
                MovementType::Moving
            };
        }

        let mut rotation_world_from_core_calm_reference =
            self.rotation_world_from_core_calm_reference.get();
        rotation_world_from_core_calm_reference[1]
            .set(&self.rotation_world_from_core_last_psi.get());
        self.rotation_world_from_core_calm_reference
            .set(rotation_world_from_core_calm_reference);
        let mut position_world_from_core_calm_reference =
            self.position_world_from_core_calm_reference.get();
        position_world_from_core_calm_reference[1]
            .set(&self.position_world_from_core_last_psi.get());
        self.position_world_from_core_calm_reference
            .set(position_world_from_core_calm_reference);
        let mut time_of_calm_reference = self.time_of_calm_reference.get();
        time_of_calm_reference[1] = PhysicsTime::new(psi_time.time());
        self.time_of_calm_reference.set(time_of_calm_reference);

        MovementType::Moving
    }

    pub fn update_exact_min_distance_events_of_core(&self) {
        self.min_distance_event_timestamp.set(
            self.environment
                .get()
                .min_distance_event_timestamp_reference
                .get(),
        );
        let mut object_index = self.object_count() - 1;
        while object_index >= 0 {
            let real_object = self.object_at(object_index);
            real_object.update_exact_min_distance_events_of_object();
            object_index -= 1;
        }
    }

    pub fn set_mass(&self, new_mass: f32) {
        let factor = new_mass / self.mass();
        let mut rotation_inertia = self.rotation_inertia.get();
        rotation_inertia.multiply(factor);
        rotation_inertia.hesse_value = new_mass;
        self.rotation_inertia.set(rotation_inertia);
        self.recalculate_derived_values();
    }

    pub fn get_friction_info(
        &self,
        friction_system: &Rc<FrictionSystem>,
    ) -> Option<Rc<FrictionInfoForCore>> {
        if self.physically_unmovable.get() {
            let friction_info = self.friction_info.borrow();
            let friction_hash = friction_info.friction_info_hash();
            if let Some(friction_hash) = friction_hash {
                friction_hash.find_friction_info(friction_system)
            } else {
                None
            }
        } else {
            let friction_info = self.friction_info.borrow().movable_core_friction_info();
            if let Some(friction_info) = friction_info
                && friction_info.owner_system.is(friction_system)
            {
                return Some(friction_info);
            }
            None
        }
    }

    pub fn require_friction_info(
        &self,
        friction_system: &Rc<FrictionSystem>,
    ) -> Rc<FrictionInfoForCore> {
        self.get_friction_info(friction_system)
            .unwrap_or_else(|| panic!("The core is not in the friction system."))
    }

    pub fn get_movable_core_friction_info(&self) -> Option<Rc<FrictionInfoForCore>> {
        self.friction_info.borrow().movable_core_friction_info()
    }

    pub fn add_friction_info(&self, friction_info: &Rc<FrictionInfoForCore>) {
        let mut core_friction_info = self.friction_info.borrow_mut();
        if self.physically_unmovable.get() {
            if core_friction_info.friction_info_hash().is_none() {
                core_friction_info.set_friction_info_hash(Some(FrictionHash::new(2)));
            }
            core_friction_info
                .friction_info_hash_mut()
                .unwrap()
                .add_friction_info(friction_info);
        } else {
            core_friction_info.set_movable_core_friction_info(Some(friction_info.clone()));
        }
    }

    pub fn unlink_friction_info(&self, friction_info: &Rc<FrictionInfoForCore>) {
        let mut core_friction_info = self.friction_info.borrow_mut();
        if self.physically_unmovable.get() {
            let friction_hash = core_friction_info.friction_info_hash_mut();
            debug_assert!(friction_hash.is_some());
            friction_hash
                .expect("Object reference not set to an instance of an object.")
                .remove_friction_info(friction_info);
        } else {
            core_friction_info.set_movable_core_friction_info(None);
        }
    }

    pub fn delete_friction_info(&self, friction_info: &Rc<FrictionInfoForCore>) {
        self.unlink_friction_info(friction_info);
    }

    pub fn ensure_core_to_be_in_simulation(&self) {
        if self.physically_unmovable.get() {
            return;
        }

        if self.movement_state.get() == MovementType::NotSimulated {
            let environment = self.environment.get();
            self.simulation_unit_of_core
                .get()
                .revive_for_simulation(&environment);
        } else {
            self.simulation_unit_of_core.get().ensure_cores_movement();
        }
    }

    pub fn ensure_all_core_objects_in_simulation(&self) {
        let mut object_index = self.object_count() - 1;
        while object_index >= 0 {
            let real_object = self.object_at(object_index);
            real_object.ensure_in_simulation();
            object_index -= 1;
        }
    }

    pub fn union_find_get_father(&self) -> Rc<Core> {
        let mut current = Some(self.rc());
        let mut root = self.rc();
        while let Some(current_core) = current {
            current = current_core.union_find_parent.get();
            root = current_core;
        }
        root
    }

    pub fn grow_friction_system(&self) -> bool {
        let mut grew_new_contact_point = false;

        let start_core = self.rc();
        let mut object_index = self.object_count() - 1;
        while object_index >= 0 {
            let real_object = self.object_at(object_index);
            object_index -= 1;

            let mut synapse = real_object.exact_synapses.get();
            while let Some(current_synapse) = synapse {
                let next_synapse = current_synapse.get_next();
                synapse = next_synapse;
                let min_distance = current_synapse.get_min_distance();

                if min_distance.function.get() != MinDistanceFunction::Collision {
                    continue;
                }

                let mut other_core = min_distance
                    .get_synapse(0)
                    .linked_object()
                    .physical_core
                    .get();
                if Rc::ptr_eq(&other_core, &start_core) {
                    other_core = min_distance
                        .get_synapse(1)
                        .linked_object()
                        .physical_core
                        .get();
                }
                if other_core.physically_unmovable.get() {
                    if self.physically_unmovable.get() {
                        min_distance.delete();
                    }
                    continue;
                }

                let friction_info = other_core.get_movable_core_friction_info();
                if friction_info.is_some() {
                    continue;
                }

                min_distance.recalculate_min_distance();
                if min_distance.recalculation_result.get()
                    != MinDistanceRecalculationResult::Success
                {
                    continue;
                }

                let distance = min_distance.length.get();

                if distance
                    < MinDistanceSettings::instance()
                        .max_distance_for_friction
                        .get()
                {
                    let mut affected_friction_system: Option<Rc<FrictionSystem>> = None;
                    let mut has_new_contact_point = false;
                    min_distance.try_to_generate_managed_friction(
                        &mut affected_friction_system,
                        &mut has_new_contact_point,
                        &self.simulation_unit_of_core.get(),
                        true,
                    );
                    if has_new_contact_point {
                        grew_new_contact_point = true;
                        other_core.reset_freeze_check_values();
                    }
                }
            }
        }

        grew_new_contact_point
    }

    pub fn remove_core_controller(&self, controller: &Rc<dyn IController>) {
        self.controllers_of_core
            .borrow_mut()
            .remove_last(controller);
        self.simulation_unit_of_core
            .get()
            .remove_controller_of_core(&self.rc(), controller);
    }

    pub fn add_core_controller(&self, controller: &Rc<dyn IController>) {
        self.controllers_of_core
            .borrow_mut()
            .push(controller.clone());
        self.simulation_unit_of_core
            .get()
            .add_controller_of_core(&self.rc(), controller);
    }
}
