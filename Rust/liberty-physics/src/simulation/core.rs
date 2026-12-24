use std::cell::{Cell, RefCell};
use std::cmp::Ordering;
use std::rc::{Rc, Weak};

use crate::collisions::*;
use crate::controllers::*;
use crate::simulation::*;
use crate::utility::*;
use crate::world::*;
use glam::{Affine3, Mat3, Quat, Vec3, Vec4};

pub struct Core {
    this: Weak<Core>,
    pub fast_piling_allowed: Cell<bool>,
    pub physically_unmovable: Cell<bool>,
    pub is_in_revive_list: Cell<bool>,
    pub rotation_inertias_are_equal: Cell<bool>,
    pub upper_limit_radius: Cell<f32>,
    pub max_surface_deviation: Cell<f32>,
    pub rotation_inertia: Cell<Vec4>,
    pub rotation_speed_damp_factor: Cell<Vec3>,
    pub inverse_rotation_inertia: Cell<Vec4>,
    pub speed_damp_factor: Cell<f32>,
    pub inverse_object_diameter: Cell<f32>,
    pub objects: RefCell<Vec<Rc<RealObject>>>,
    pub friction_info: RefCell<CoreFrictionInfo>,
    pub movement_state: Cell<MovementType>,
    pub temporarily_unmovable: Cell<bool>,
    pub time_of_last_psi: Cell<PhysicsTime>,
    pub inverse_delta_time: Cell<f32>,
    pub rotation_speed_change: Cell<Vec3>,
    pub speed_change: Cell<Vec3>,
    pub rotation_speed: Cell<Vec3>,
    pub speed: Cell<Vec3>,
    pub position_world_from_core_last_psi: Cell<Vec3>,
    pub delta_world_from_core_psis: Cell<Vec3>,
    pub rotation_world_from_core_last_psi: Cell<Quat>,
    pub rotation_world_from_core_next_psi: Cell<Quat>,
    pub world_from_core_last_psi: Cell<Affine3>,
    pub rotation_axis_world_space: Cell<Vec3>,
    pub current_speed: Cell<f32>,
    pub absolute_omega: Cell<f32>,
    pub max_surface_rotation_speed: Cell<f32>,
    pub serial_number: Cell<i32>,
    pub controllers_of_core: RefCell<Vec<Rc<dyn IController>>>,
    pub environment: WeakLink<PhysicsEnvironment>,
    pub simulation_unit_of_core: Link<SimulationUnit>,
    pub time_of_calm_reference: Cell<[PhysicsTime; 2]>,
    pub rotation_world_from_core_calm_reference: Cell<[Quat; 2]>,
    pub position_world_from_core_calm_reference: Cell<[Vec3; 2]>,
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
    pub core_point: &'a Vec3,
    pub translation_speed: &'a Vec3,
    pub rotation_speed: &'a Vec3,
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
        world_from_object_rotation: &Quat,
        position: &Vec3,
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
            rotation_inertia: Cell::new(Vec4::ZERO),
            rotation_speed_damp_factor: Cell::new(Vec3::default()),
            inverse_rotation_inertia: Cell::new(Vec4::ZERO),
            speed_damp_factor: Cell::new(0.0),
            inverse_object_diameter: Cell::new(0.0),
            objects: RefCell::new(Vec::with_capacity(1)),
            friction_info: RefCell::new(CoreFrictionInfo::None),
            movement_state: Cell::new(MovementType::None),
            temporarily_unmovable: Cell::new(false),
            time_of_last_psi: Cell::new(PhysicsTime::default()),
            inverse_delta_time: Cell::new(0.0),
            rotation_speed_change: Cell::new(Vec3::default()),
            speed_change: Cell::new(Vec3::default()),
            rotation_speed: Cell::new(Vec3::default()),
            speed: Cell::new(Vec3::default()),
            position_world_from_core_last_psi: Cell::new(Vec3::default()),
            delta_world_from_core_psis: Cell::new(Vec3::default()),
            rotation_world_from_core_last_psi: Cell::new(Quat::default()),
            rotation_world_from_core_next_psi: Cell::new(Quat::default()),
            world_from_core_last_psi: Cell::new(Affine3::default()),
            rotation_axis_world_space: Cell::new(Vec3::default()),
            current_speed: Cell::new(0.0),
            absolute_omega: Cell::new(0.0),
            max_surface_rotation_speed: Cell::new(0.0),
            serial_number: Cell::new(0),
            controllers_of_core: RefCell::new(Vec::new()),
            environment: WeakLink::empty(),
            simulation_unit_of_core: Link::empty(),
            time_of_calm_reference: Cell::new([PhysicsTime::default(); 2]),
            rotation_world_from_core_calm_reference: Cell::new([Quat::default(); 2]),
            position_world_from_core_calm_reference: Cell::new([Vec3::default(); 2]),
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

        let rotation_world_from_core_last_psi = world_from_object_rotation.normalize();
        core.rotation_world_from_core_last_psi
            .set(rotation_world_from_core_last_psi);
        core.rotation_world_from_core_next_psi
            .set(rotation_world_from_core_last_psi);
        core.position_world_from_core_last_psi.set(*position);
        core.delta_world_from_core_psis.set(Vec3::ZERO);
        core.world_from_core_last_psi
            .set(Affine3::from_mat3_translation(
                Mat3::from_quat(rotation_world_from_core_last_psi),
                *position,
            ));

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

    pub fn calculate_rotation_at(&self, current_time: PhysicsTime, rotation: &mut Quat) {
        let time_since_last_psi = current_time - self.time_of_last_psi.get();
        *rotation = self.rotation_world_from_core_last_psi.get().slerp(
            self.rotation_world_from_core_next_psi.get(),
            time_since_last_psi * self.inverse_delta_time.get(),
        );
    }

    pub fn calculate_position_at(&self, current_time: PhysicsTime, position: &mut Vec3) {
        let time_since_last_psi = current_time - self.time_of_last_psi.get();
        *position = self.position_world_from_core_last_psi.get()
            + self.delta_world_from_core_psis.get() * time_since_last_psi;
    }

    pub fn clip_velocity(&self, velocity: &mut Vec3, angular_velocity: &mut Vec3) {
        let environment = self.environment.get();
        let anomaly_manager = environment.anomaly_manager.clone();
        let square_rotation_speed = angular_velocity.length_squared();
        let max_rotation_speed = anomaly_manager.max_angular_velocity_per_psi.get()
            * environment.inverse_delta_psi_time();
        let squared_max_rotation_speed = max_rotation_speed * max_rotation_speed;
        if square_rotation_speed > squared_max_rotation_speed {
            anomaly_manager.max_angular_velocity_exceeded(self, angular_velocity);
        }

        let max_speed = anomaly_manager.max_velocity.get();
        let squared_max_speed = max_speed * max_speed;
        let square_speed = velocity.length_squared();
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
        core_point: &Vec3,
        center_speed_world: &Vec3,
        rotation_speed_core: &Vec3,
        speed_world_out: &mut Vec3,
    ) {
        let speed_core = rotation_speed_core.cross(*core_point);
        *speed_world_out = self
            .world_from_core_last_psi
            .get()
            .transform_vector3(speed_core)
            + *center_speed_world;
    }

    pub fn get_surface_speed_world(&self, position_world: &Vec3, speed_world_out: &mut Vec3) {
        let world_from_core_last_psi = self.world_from_core_last_psi.get();
        let angular_velocity_world =
            world_from_core_last_psi.transform_vector3(self.rotation_speed.get());
        let relative_position = *position_world - world_from_core_last_psi.translation;
        *speed_world_out = self.speed.get() + angular_velocity_world.cross(relative_position);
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
        speed_difference_out: &mut Vec3,
    ) {
        let mut this_surface_speed = Vec3::ZERO;
        let mut other_surface_speed = Vec3::ZERO;
        if !this_core.physically_unmovable.get() {
            this_core.get_surface_speed_on_test(
                this_core_point,
                this_translation_speed,
                this_rotation_speed,
                &mut this_surface_speed,
            );
        }

        if !other_core.physically_unmovable.get() {
            other_core.get_surface_speed_on_test(
                other_core_point,
                other_translation_speed,
                other_rotation_speed,
                &mut other_surface_speed,
            );
        }
        *speed_difference_out = this_surface_speed - other_surface_speed;
    }

    pub fn calculate_worst_case_virtual_mass(&self, core_point: &Vec3) -> f32 {
        let direction = Vec3::new(
            core_point.y * core_point.y + core_point.z * core_point.z,
            core_point.x * core_point.x + core_point.z * core_point.z,
            core_point.x * core_point.x + core_point.y * core_point.y,
        );
        let worst_direction = direction * self.inverse_rotation_inertia.get().truncate();
        let max_inverse_inertia = worst_direction.max_element();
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
        core_point: &Vec3,
        direction_core: &Vec3,
        direction_world: &Vec3,
    ) -> f32 {
        let mut test_center_speed = Vec3::default();
        let mut test_rotation_speed = Vec3::default();
        self.test_push_core(
            core_point,
            direction_core,
            direction_world,
            &mut test_center_speed,
            &mut test_rotation_speed,
        );

        let mut test_surface_speed = Vec3::default();
        self.get_surface_speed_on_test(
            core_point,
            &test_center_speed,
            &test_rotation_speed,
            &mut test_surface_speed,
        );
        let speed_after_test_push = test_surface_speed.length();
        1.0 / speed_after_test_push
    }

    pub fn get_energy_on_test(&self, speed: &Vec3, rotation_speed: &Vec3) -> f32 {
        let mut energy = speed.length_squared() * self.mass();
        energy += (*rotation_speed * *rotation_speed).dot(self.rotation_inertia.get().truncate());
        0.5 * energy
    }

    pub fn set_radius(&self, upper_limit: f32, max_deviation: f32) {
        self.upper_limit_radius.set(upper_limit);
        self.max_surface_deviation.set(max_deviation);
    }

    pub fn calculate_at_matrix(
        &self,
        current_time: PhysicsTime,
        world_from_core_out: &mut Affine3,
    ) {
        if self.movement_state.get().is_simulated() {
            let time_since_last_psi = current_time - self.time_of_last_psi.get();
            if time_since_last_psi != 0.0 {
                let rotation = self.rotation_world_from_core_last_psi.get().slerp(
                    self.rotation_world_from_core_next_psi.get(),
                    time_since_last_psi * self.inverse_delta_time.get(),
                );
                *world_from_core_out = Affine3::from_mat3_translation(
                    Mat3::from_quat(rotation),
                    self.position_world_from_core_last_psi.get()
                        + self.delta_world_from_core_psis.get() * time_since_last_psi,
                );
                return;
            }
        }
        *world_from_core_out = self.world_from_core_last_psi.get();
    }

    pub fn abort_all_async_pushes(&self) {
        self.rotation_speed_change.set(Vec3::ZERO);
        self.speed_change.set(Vec3::ZERO);
    }

    pub fn global_damp_core(&self, delta_time: f32) {
        let core = self;

        if core.movement_state.get() >= MovementType::Slow {
            let slow_extra_damping = 0.1f32;
            let rotation_damp_factor =
                core.rotation_speed_damp_factor.get() + Vec3::splat(slow_extra_damping);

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

    pub fn async_center_push_core_multiple_world(&self, delta_speed: &Vec3, factor: f32) {
        self.speed_change
            .update(|speed_change| speed_change + *delta_speed * (factor * self.inverse_mass()));
    }

    pub fn damp_object(&self, delta_time: f32, rotation_factor: &Vec3, mut speed_factor: f32) {
        let rotation_damping = *rotation_factor * delta_time;

        let rotation_scale = if rotation_damping.length_squared() < 0.5 {
            Vec3::ONE - rotation_damping
        } else {
            (-rotation_damping).exp()
        };

        let speed_damping = speed_factor * delta_time;
        if speed_damping < 0.9 {
            speed_factor = 1.0 - speed_damping;
        } else {
            speed_factor = (-speed_damping).exp();
        }
        let core = self;
        core.rotation_speed
            .update(|rotation_speed| rotation_speed * rotation_scale);
        core.speed.update(|speed| speed * speed_factor);
    }

    pub fn set_rotation_inertia(&self, rotation_inertia: Vec4) {
        self.rotation_inertia.set(rotation_inertia);
        self.recalculate_derived_values();
    }

    pub fn async_push_core(
        &self,
        core_point: &Vec3,
        impulse_in_core: &Vec3,
        impulse_in_world: &Vec3,
    ) {
        let mut rotation_change = Vec3::default();
        let mut center_change = Vec3::default();
        self.test_push_core(
            core_point,
            impulse_in_core,
            impulse_in_world,
            &mut center_change,
            &mut rotation_change,
        );

        self.rotation_speed_change
            .update(|rotation_speed_change| rotation_speed_change + rotation_change);
        self.speed_change
            .update(|speed_change| speed_change + center_change);
    }

    pub fn async_rotation_push_core_multiple_world(
        &self,
        angular_impulse_world: &Vec3,
        factor: f32,
    ) {
        let world_from_core = self.world_from_core_last_psi.get();
        let angular_impulse_core = world_from_core.matrix3.transpose() * *angular_impulse_world;

        let angular_velocity_change =
            angular_impulse_core * self.inverse_rotation_inertia.get().truncate();
        self.rotation_speed_change.update(|rotation_speed_change| {
            rotation_speed_change + angular_velocity_change * factor
        });
    }

    pub fn test_push_core(
        &self,
        core_point: &Vec3,
        impulse_in_core: &Vec3,
        impulse_in_world: &Vec3,
        speed_out: &mut Vec3,
        rotation_out: &mut Vec3,
    ) {
        let angular_impulse = core_point.cross(*impulse_in_core);
        *rotation_out = angular_impulse * self.inverse_rotation_inertia.get().truncate();
        *speed_out = *impulse_in_world * self.inverse_mass();
    }

    pub fn async_rotation_push_core_multiple_core(
        &self,
        normalized_core_axis: &Vec3,
        rotation_impulse: f32,
    ) {
        let angular_velocity_change =
            *normalized_core_axis * self.inverse_rotation_inertia.get().truncate();
        self.rotation_speed_change.update(|rotation_speed_change| {
            rotation_speed_change + angular_velocity_change * rotation_impulse
        });
    }

    pub fn commit_all_async_pushes(&self) {
        self.rotation_speed
            .update(|rotation_speed| rotation_speed + self.rotation_speed_change.get());
        self.speed.update(|speed| speed + self.speed_change.get());
        self.speed_change.set(Vec3::ZERO);
        self.rotation_speed_change.set(Vec3::ZERO);
    }

    pub fn calculate_next_psi_matrix_zero_speed(&self, simulation_event: &SimulationEvent) {
        self.inverse_delta_time
            .set(simulation_event.inverse_delta_time);

        self.rotation_world_from_core_next_psi
            .set(self.rotation_world_from_core_last_psi.get());

        self.absolute_omega.set(0.0);
        self.speed.set(Vec3::ZERO);
        self.delta_world_from_core_psis.set(Vec3::ZERO);
        self.current_speed.set(0.0);
        self.max_surface_rotation_speed.set(0.0);
        self.rotation_axis_world_space.set(Vec3::X);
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
        self.speed.set(Vec3::ZERO);
        self.rotation_speed.set(Vec3::ZERO);
        self.speed_change.set(Vec3::ZERO);
        self.rotation_speed_change.set(Vec3::ZERO);
        self.delta_world_from_core_psis.set(Vec3::ZERO);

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

        old_sync_info.rotation_speed = self.rotation_speed.get();
        old_sync_info.rotation_world_from_core_next_psi =
            self.rotation_world_from_core_next_psi.get();
        self.old_sync_info.set(Some(old_sync_info));

        let step_rotation = self.rotation_world_from_core_last_psi.get().inverse()
            * self.rotation_world_from_core_next_psi.get();
        let mut rotation_world_from_core_next_psi = self.rotation_world_from_core_next_psi.get();
        self.calculate_rotation_at(current_time, &mut rotation_world_from_core_next_psi);
        self.rotation_world_from_core_next_psi
            .set(rotation_world_from_core_next_psi);
        let mut world_from_core_last_psi = self.world_from_core_last_psi.get();
        world_from_core_last_psi.matrix3 = Mat3::from_quat(rotation_world_from_core_next_psi);
        self.calculate_position_at(current_time, &mut world_from_core_last_psi.translation);
        self.world_from_core_last_psi.set(world_from_core_last_psi);

        if !self.rotation_inertias_are_equal.get() {
            let angle_to_speed_factor = 2.0 * self.inverse_delta_time.get();
            self.rotation_speed.set(Vec3::new(
                angle_to_speed_factor * step_rotation.x.asin(),
                angle_to_speed_factor * step_rotation.y.asin(),
                angle_to_speed_factor * step_rotation.z.asin(),
            ));
        }
    }

    pub fn undo_synchronize_rotation_z(&self) {
        self.rotation_speed
            .set(self.required_old_sync_info().rotation_speed);
        self.rotation_world_from_core_next_psi.set(
            self.required_old_sync_info()
                .rotation_world_from_core_next_psi,
        );
        self.old_sync_info.set(None);
    }

    pub fn recalculate_derived_values(&self) {
        let inverse_inertia = self.rotation_inertia.get().truncate().recip();
        self.inverse_rotation_inertia
            .set(inverse_inertia.extend(1.0 / self.mass()));

        let inverse_inertia_differences = Vec3::new(
            inverse_inertia.y - inverse_inertia.z,
            inverse_inertia.z - inverse_inertia.x,
            inverse_inertia.x - inverse_inertia.y,
        );

        let squared_difference = inverse_inertia_differences.length_squared();
        let squared_inverse_inertia = inverse_inertia.length_squared();
        const TOLERANCE: f32 = 0.1;
        self.rotation_inertias_are_equal
            .set(squared_difference < squared_inverse_inertia * (TOLERANCE * TOLERANCE));

        self.inverse_object_diameter
            .set(0.5 / self.upper_limit_radius.get());
    }

    pub fn transform_psi_matrices_core(&self, core_transform: &Affine3) {
        let result = self.world_from_core_last_psi.get() * *core_transform;
        self.world_from_core_last_psi.set(result);
        self.position_world_from_core_last_psi
            .set(result.translation);
        let rotation_world_from_core_last_psi = Quat::from_mat3(&result.matrix3);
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
        self.rotation_inertia.set(Vec4::ZERO);
        self.rotation_speed_damp_factor.set(Vec3::default());
        self.inverse_rotation_inertia.set(Vec4::ZERO);
        self.speed_damp_factor.set(0.0);
        self.inverse_object_diameter.set(0.0);
        *self.objects.borrow_mut() = Vec::with_capacity(1);
        *self.friction_info.borrow_mut() = CoreFrictionInfo::None;
        self.movement_state.set(MovementType::None);
        self.temporarily_unmovable.set(false);
        self.time_of_last_psi.set(PhysicsTime::default());
        self.inverse_delta_time.set(0.0);
        self.rotation_speed_change.set(Vec3::default());
        self.speed_change.set(Vec3::default());
        self.rotation_speed.set(Vec3::default());
        self.speed.set(Vec3::default());
        self.position_world_from_core_last_psi.set(Vec3::default());
        self.delta_world_from_core_psis.set(Vec3::default());
        self.rotation_world_from_core_last_psi.set(Quat::default());
        self.rotation_world_from_core_next_psi.set(Quat::default());
        self.world_from_core_last_psi.set(Affine3::default());
        self.rotation_axis_world_space.set(Vec3::default());
        self.current_speed.set(0.0);
        self.absolute_omega.set(0.0);
        self.max_surface_rotation_speed.set(0.0);
        self.serial_number.set(0);
        *self.controllers_of_core.borrow_mut() = Vec::new();
        self.time_of_calm_reference.set([PhysicsTime::default(); 2]);
        self.rotation_world_from_core_calm_reference
            .set([Quat::default(); 2]);
        self.position_world_from_core_calm_reference
            .set([Vec3::default(); 2]);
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
        rotation: &Quat,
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
            .distance_squared(position_reference)
            .partial_cmp(&(max_translation * max_translation))
            != Some(Ordering::Greater)
            && (2.0
                * (1.0 - rotation.dot(rotation_reference).powi(2))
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
        self.rotation_world_from_core_calm_reference
            .update(|mut reference| {
                reference[0] = self.rotation_world_from_core_next_psi.get();
                reference
            });
        self.position_world_from_core_calm_reference
            .update(|mut reference| {
                reference[0] = self.position_world_from_core_last_psi.get();
                reference
            });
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

        self.rotation_world_from_core_calm_reference
            .update(|mut reference| {
                reference[1] = self.rotation_world_from_core_last_psi.get();
                reference
            });
        self.position_world_from_core_calm_reference
            .update(|mut reference| {
                reference[1] = self.position_world_from_core_last_psi.get();
                reference
            });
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
        let rotation_inertia = self.rotation_inertia.get().truncate() * factor;
        self.rotation_inertia.set(rotation_inertia.extend(new_mass));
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
