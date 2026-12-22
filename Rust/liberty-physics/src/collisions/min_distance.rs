use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};
use std::sync::atomic::{AtomicI32, Ordering};

use crate::collisions::{
    Collision, CollisionBase, CollisionType, CompactEdge, CompactLedge, ICollisionDelegator,
    MinDistanceEventHint, MinDistanceEventSolver, MinDistanceFunction, MinDistanceManager,
    MinDistanceMinimizer, MinDistanceRecalculationResult, MinDistanceRecalculationType,
    MinDistanceSettings, MinDistanceStatus, RealSynapse, RecursiveMinDistanceState,
    SynapsePolygonStatus,
};
use crate::simulation::{
    ContactPoint, Core, FrictionInfoForCore, FrictionManager, FrictionSystem, HullListener,
    LongTermImpactSolver, MovementTypeExtensions, ObjectType, PhysicsEnvironment, RealObject,
    SimulationUnit, TimeEvent,
};
use crate::utility::{
    FloatPoint, IIndexedVectorListElement, MinList, NumericLimits, OptLink, OptWeakLink,
    PhysicsTime, same,
};

thread_local! {
    static CURRENT_IMPACT_MIN_DISTANCE: RefCell<Option<Rc<dyn Collision>>> = const { RefCell::new(None) };
    static DELETE_AFTER_IMPACT: RefCell<Option<Rc<dyn Collision>>> = const { RefCell::new(None) };
}

pub static UPDATE_EXACT_MIN_DISTANCE_EVENTS_COUNT: AtomicI32 = AtomicI32::new(0);

pub struct MinDistance {
    pub(crate) this: Weak<MinDistance>,
    pub collision: CollisionBase,
    pub min_list_index: Cell<i32>,
    pub next_event_type: Cell<CollisionType>,
    pub synapses_swapped: Cell<bool>,
    pub is_in_phantom_set: Cell<bool>,
    pub function: Cell<MinDistanceFunction>,
    pub recalculation_result: Cell<MinDistanceRecalculationResult>,
    pub disable_halfspace_optimization: Cell<bool>,
    pub status: Cell<MinDistanceStatus>,
    pub(crate) collision_distance_selector_bits: Cell<u32>,
    pub serial_number: Cell<i32>,
    pub synapses: [Rc<RealSynapse>; 2],
    pub sum_extra_radius: Cell<f32>,
    pub length: Cell<f32>,
    pub contact_dot_center_difference: Cell<f32>,
    pub sum_angular_hull_time: Cell<f32>,
    pub contact_plane: Cell<FloatPoint>,
    pub recalculation_time_code: Cell<i32>,
    pub next: OptLink<MinDistance>,
    pub previous: OptWeakLink<MinDistance>,
    pub recursive: Option<RecursiveMinDistanceState>,
}

impl MinDistance {
    pub fn rc(&self) -> Rc<MinDistance> {
        self.this.upgrade().unwrap()
    }

    pub fn get_synapse(&self, synapse_index: i32) -> Rc<RealSynapse> {
        self.synapses[synapse_index as usize].clone()
    }

    pub fn get_sorted_synapse(&self, sorted_index: i32) -> Rc<RealSynapse> {
        let index = if self.synapses_swapped.get() {
            1 - sorted_index
        } else {
            sorted_index
        };
        self.synapses[index as usize].clone()
    }

    pub fn collision_distance(&self) -> f32 {
        MinDistanceSettings::instance().collision_distances.get()
            [self.collision_distance_selector() as usize]
    }

    pub fn is_recursive(&self) -> bool {
        self.recursive.is_some()
    }

    pub fn environment(&self) -> Rc<PhysicsEnvironment> {
        self.get_synapse(0).linked_object().environment.get()
    }

    fn is_collision_event(event_type: CollisionType) -> bool {
        matches!(
            event_type,
            CollisionType::None
                | CollisionType::PointPointCollision
                | CollisionType::PointFaceCollision
                | CollisionType::PointEdgeCollision
                | CollisionType::EdgeEdgeCollision
        )
    }

    pub fn min_distance_rescue_push(&self) {
        if self.is_recursive() {
            self.recursive_min_distance_rescue_push()
        } else {
            self.base_min_distance_rescue_push()
        }
    }

    pub fn base_min_distance_rescue_push(&self) {
        let first_object = self.get_synapse(0).linked_object();
        let second_object = self.get_synapse(1).linked_object();

        first_object
            .environment
            .get()
            .anomaly_manager
            .inter_penetration(self, &first_object, &second_object);
    }

    pub fn recalculate_invalid_min_distance(&self) -> MinDistanceRecalculationType {
        let time_code = self.environment().current_time_code.get();
        if self.recalculation_time_code.get() == time_code {
            return MinDistanceRecalculationType::AlreadyCalculated;
        }
        self.recalculation_time_code.set(time_code);

        let mut minimizer = MinDistanceMinimizer::new(&self.rc());
        minimizer.steps_before_loop_check = 0;

        let result = minimizer.minimize();
        if result == MinDistanceRecalculationType::Success {
            self.recalculation_result
                .set(MinDistanceRecalculationResult::Success);
            return result;
        }
        self.recalculation_result
            .set(MinDistanceRecalculationResult::Intrusion);

        if result == MinDistanceRecalculationType::Backside {
            minimizer.pierce_min_distance();
        } else if result != MinDistanceRecalculationType::EndlessLoop {
            unreachable!();
        }

        if self.function.get() == MinDistanceFunction::Phantom
            || self.status.get() == MinDistanceStatus::HullRecursive
        {
            return result;
        }
        self.min_distance_rescue_push();
        result
    }

    pub fn recalculate_min_distance(&self) -> MinDistanceRecalculationType {
        let time_code = self.environment().current_time_code.get();
        if self.recalculation_time_code.get() == time_code {
            return MinDistanceRecalculationType::AlreadyCalculated;
        }

        self.recalculation_time_code.set(time_code);

        let mut minimizer = MinDistanceMinimizer::new(&self.rc());
        let mut pierce_counter: i32 = 0;
        loop {
            let result = minimizer.minimize();
            if result == MinDistanceRecalculationType::Success {
                self.recalculation_result
                    .set(MinDistanceRecalculationResult::Success);
                return result;
            }
            self.recalculation_result
                .set(MinDistanceRecalculationResult::Intrusion);

            if result == MinDistanceRecalculationType::Backside {
                minimizer.pierce_min_distance();
                pierce_counter += 1;
                if pierce_counter < MinDistanceSettings::MAX_PIERCINGS {
                    continue;
                }
            } else if result != MinDistanceRecalculationType::EndlessLoop {
                unreachable!();
            }

            if self.function.get() == MinDistanceFunction::Phantom
                || self.status.get() == MinDistanceStatus::HullRecursive
            {
                return result;
            }
            self.min_distance_rescue_push();
            return result;
        }
    }

    pub fn current_impact_min_distance() -> Option<Rc<dyn Collision>> {
        CURRENT_IMPACT_MIN_DISTANCE.with(|value| value.borrow().clone())
    }

    pub fn set_current_impact_min_distance(value: Option<Rc<dyn Collision>>) {
        CURRENT_IMPACT_MIN_DISTANCE.with(|current| *current.borrow_mut() = value);
    }

    pub fn delete_after_impact() -> Option<Rc<dyn Collision>> {
        DELETE_AFTER_IMPACT.with(|value| value.borrow().clone())
    }

    pub fn set_delete_after_impact(value: Option<Rc<dyn Collision>>) {
        DELETE_AFTER_IMPACT.with(|current| *current.borrow_mut() = value);
    }

    pub fn holds_impact_min_distance(collision: &Rc<dyn Collision>) -> bool {
        let mut holder = Self::current_impact_min_distance();
        while let Some(current_holder) = holder {
            if same(&current_holder, collision) {
                return true;
            }
            holder = current_holder.delegator().as_collision();
        }
        false
    }

    pub fn new(
        environment: &Rc<PhysicsEnvironment>,
        delegator: Rc<dyn ICollisionDelegator>,
    ) -> Rc<MinDistance> {
        Self::new_with_state(environment, delegator, None)
    }

    pub(crate) fn new_with_state(
        environment: &Rc<PhysicsEnvironment>,
        delegator: Rc<dyn ICollisionDelegator>,
        recursive: Option<RecursiveMinDistanceState>,
    ) -> Rc<MinDistance> {
        Rc::new_cyclic(|this: &Weak<MinDistance>| MinDistance {
            this: this.clone(),
            collision: CollisionBase::new(delegator),
            min_list_index: Cell::new(MinList::UNUSED),
            next_event_type: Cell::new(CollisionType::None),
            synapses_swapped: Cell::new(false),
            is_in_phantom_set: Cell::new(false),
            function: Cell::new(MinDistanceFunction::Collision),
            recalculation_result: Cell::new(MinDistanceRecalculationResult::Success),
            disable_halfspace_optimization: Cell::new(false),
            status: Cell::new(MinDistanceStatus::Uninitialized),
            collision_distance_selector_bits: Cell::new(
                (MinDistanceSettings::MAX_STEPS_FOR_COLLISION_DISTANCE_DECREASE - 1) as u32 & 0xff,
            ),
            serial_number: Cell::new(environment.next_serial_number()),
            synapses: [RealSynapse::new(this), RealSynapse::new(this)],
            sum_extra_radius: Cell::new(0.0),
            length: Cell::new(0.0),
            contact_dot_center_difference: Cell::new(0.0),
            sum_angular_hull_time: Cell::new(0.0),
            contact_plane: Cell::new(FloatPoint::default()),
            recalculation_time_code: Cell::new(0),
            next: OptLink::none(),
            previous: OptWeakLink::none(),
            recursive,
        })
    }

    pub fn base_delete(&self) {
        let environment = self
            .get_min_distance_synapse(0)
            .linked_object()
            .environment
            .get();

        let manager = environment.min_distance_manager.get();
        let min_distance = self.rc();
        if self.is_in_phantom_set.get() {
            MinDistanceManager::min_distance_left_phantom(&min_distance);
        }

        match self.status.get() {
            MinDistanceStatus::Exact => {
                manager.remove_exact_min_distance(&min_distance);
            }
            MinDistanceStatus::Hull | MinDistanceStatus::HullRecursive => {
                manager.remove_hull_min_distance(&min_distance);
            }
            MinDistanceStatus::Invalid => {
                manager.remove_invalid_min_distance(&min_distance);
            }

            MinDistanceStatus::Uninitialized => {}
        }

        min_distance
            .get_synapse(0)
            .linked_object()
            .surface_manager
            .remove_reference_to_ledge();
        min_distance
            .get_synapse(1)
            .linked_object()
            .surface_manager
            .remove_reference_to_ledge();

        let collision: Rc<dyn Collision> = min_distance.clone();
        self.delegator()
            .collision_is_going_to_be_deleted_event(&collision);

        CollisionBase::delete(self);
    }

    pub fn initialize_min_distance(
        &self,
        first_object: &Rc<RealObject>,
        second_object: &Rc<RealObject>,
        first_edge: &Rc<CompactEdge>,
        second_edge: &Rc<CompactEdge>,
    ) {
        let mut first_synapse = self.get_synapse(0);
        let mut second_synapse = self.get_synapse(1);

        match second_object.object_type.get() {
            ObjectType::Polygon => {
                second_synapse.initialize_synapse(
                    second_object,
                    second_edge,
                    SynapsePolygonStatus::Point,
                );
                second_object.surface_manager.add_reference_to_ledge();
            }
            ObjectType::Ball => {
                if first_object.object_type.get() == ObjectType::Ball {
                    if first_object.serial_number.get() < second_object.serial_number.get() {
                        std::mem::swap(&mut first_synapse, &mut second_synapse);
                    }
                } else {
                    std::mem::swap(&mut first_synapse, &mut second_synapse);
                }
                second_synapse.initialize_synapse(
                    second_object,
                    second_edge,
                    SynapsePolygonStatus::Ball,
                );
            }
            _ => unreachable!(),
        }
        match first_object.object_type.get() {
            ObjectType::Polygon => {
                first_synapse.initialize_synapse(
                    first_object,
                    first_edge,
                    SynapsePolygonStatus::Point,
                );
                first_object.surface_manager.add_reference_to_ledge();
            }
            ObjectType::Ball => {
                first_synapse.initialize_synapse(
                    first_object,
                    first_edge,
                    SynapsePolygonStatus::Ball,
                );
            }
            _ => unreachable!(),
        }

        self.sum_extra_radius
            .set(first_object.extra_radius.get() + second_object.extra_radius.get());

        let manager = first_object.environment.get().min_distance_manager.get();

        if first_object.controller_phantom.is_some() || second_object.controller_phantom.is_some() {
            self.function.set(MinDistanceFunction::Phantom);
            manager.insert_and_recalculate_phantom_min_distance(&self.rc());
        } else {
            manager.insert_and_recalculate_exact_min_distance(&self.rc());
        }
    }

    pub fn exact_min_distance_went_invalid(&self, manager: &MinDistanceManager) {
        if self.is_recursive() {
            self.recursive_exact_min_distance_went_invalid(manager)
        } else {
            self.base_exact_min_distance_went_invalid(manager)
        }
    }

    pub fn base_exact_min_distance_went_invalid(&self, manager: &MinDistanceManager) {
        manager.remove_exact_min_distance(&self.rc());
        manager.insert_invalid_min_distance(&self.rc());
    }

    pub fn update_exact_min_distance_events(
        &self,
        allow_hull_conversion: bool,
        event_hint: MinDistanceEventHint,
    ) {
        let first_synapse = self.get_sorted_synapse(0);
        let second_synapse = self.get_sorted_synapse(1);
        let first_core = first_synapse.linked_object().physical_core.get();
        let second_core = second_synapse.linked_object().physical_core.get();
        let environment = self.environment();

        let mut event_solver = MinDistanceEventSolver::new(self.rc());
        event_solver.sum_max_surface_rotation_speed = first_core.max_surface_rotation_speed.get()
            + second_core.max_surface_rotation_speed.get();
        event_solver.worst_case_speed = event_solver.sum_max_surface_rotation_speed
            + first_core.current_speed.get()
            + second_core.current_speed.get()
            + 2.0f32 * NumericLimits::FLOAT_EPSILON;

        if self.min_list_index.get() != MinList::UNUSED {
            let time_manager = environment.time_manager.clone();
            time_manager.remove_event(self);
            self.min_list_index.set(MinList::UNUSED);
        }

        let collision_distance = self.collision_distance();
        let hull_check_length = collision_distance
            + environment.delta_psi_time() * event_solver.worst_case_speed * 2.1f32;
        let manager = environment.min_distance_manager.get();

        if self.length.get() > hull_check_length {
            if allow_hull_conversion {
                manager.remove_exact_min_distance(&self.rc());
                MinDistanceManager::insert_hull_min_distance(
                    &self.rc(),
                    self.length.get() - collision_distance,
                );
            }
            return;
        }

        let contact_plane = self.contact_plane.get();
        event_solver.projected_center_speed = second_core.speed.get().dot_product(&contact_plane)
            - first_core.speed.get().dot_product(&contact_plane);

        let mut first_projected_rotation_speed =
            contact_plane.dot_product(&first_core.rotation_axis_world_space.get());
        first_projected_rotation_speed *= first_projected_rotation_speed;
        first_projected_rotation_speed = (1.001f32 - first_projected_rotation_speed).sqrt()
            * first_core.max_surface_rotation_speed.get();

        let mut second_projected_rotation_speed =
            contact_plane.dot_product(&second_core.rotation_axis_world_space.get());
        second_projected_rotation_speed *= second_projected_rotation_speed;
        second_projected_rotation_speed = (1.001f32 - second_projected_rotation_speed).sqrt()
            * second_core.max_surface_rotation_speed.get();
        event_solver.max_collision_speed = first_projected_rotation_speed
            + second_projected_rotation_speed
            + event_solver.projected_center_speed;
        event_solver.current_time = environment.current_time.get();
        event_solver.max_time = environment.time_of_next_psi.get();

        let length = self.length.get();

        if event_solver.max_collision_speed
            < MinDistanceSettings::instance()
                .speed_after_keeper_distance
                .get()
            && event_solver.max_collision_speed < NumericLimits::DOUBLE_EPSILON
        {
            return;
        }

        let time_to_next_psi = event_solver.max_time - event_solver.current_time;
        let max_approach = time_to_next_psi * event_solver.max_collision_speed;
        let safety_distance = self.collision_distance() + max_approach;

        if length >= safety_distance {
            return;
        }

        if self.function.get() == MinDistanceFunction::Phantom {
            return;
        }

        if self.collision_distance_selector() > 0
            && UPDATE_EXACT_MIN_DISTANCE_EVENTS_COUNT.fetch_add(1, Ordering::Relaxed) > 2
        {
            self.set_collision_distance_selector(self.collision_distance_selector() - 1);
            UPDATE_EXACT_MIN_DISTANCE_EVENTS_COUNT.store(0, Ordering::Relaxed);
        }
        event_solver.calculate_time_of_next_event();

        let mut next_event_time: PhysicsTime = event_solver.event_time_out;

        if event_solver.event_type_out != CollisionType::None {
            if next_event_time - event_solver.current_time < NumericLimits::FLOAT_RESOLUTION {
                if event_hint == MinDistanceEventHint::Now {
                    next_event_time = event_solver.current_time;
                } else {
                    let settings = MinDistanceSettings::instance();
                    let distance_above_real_collision =
                        length - settings.real_collision_distance.get();
                    if (event_hint == MinDistanceEventHint::BigDelay)
                        || !Self::is_collision_event(event_solver.event_type_out)
                    {
                        if distance_above_real_collision >= NumericLimits::DOUBLE_RESOLUTION {
                            next_event_time = environment.current_time.get()
                                + distance_above_real_collision / event_solver.worst_case_speed
                                + (settings.event_queue_min_delta_time_base.get() * 1e-4f32)
                                    * environment.delta_psi_time();
                        } else {
                            next_event_time = environment.current_time.get()
                                + (settings.event_queue_min_delta_time_base.get() * 1e-3f32)
                                    * environment.delta_psi_time();
                        }
                    } else if distance_above_real_collision >= NumericLimits::DOUBLE_RESOLUTION {
                        next_event_time = environment.current_time.get()
                            + 0.1f32 * distance_above_real_collision
                                / event_solver.worst_case_speed
                            + (settings.event_queue_min_delta_time_base.get() * 1e-7f32)
                                * environment.delta_psi_time();
                    } else {
                        next_event_time = environment.current_time.get()
                            + (settings.event_queue_min_delta_time_base.get() * 1e-5f32)
                                * environment.delta_psi_time();
                    }

                    if next_event_time - environment.time_of_next_psi.get() >= 0.0f32 {
                        return;
                    }
                }
            }

            let event_time_manager = environment.time_manager.clone();

            let event_time = next_event_time - event_time_manager.base_time.get();
            let event: Rc<dyn TimeEvent> = self.rc();
            let index = event_time_manager
                .events_by_time
                .borrow_mut()
                .add(event, event_time);
            self.min_list_index.set(index as i32);

            self.next_event_type.set(event_solver.event_type_out);
        }
    }

    pub fn hull_manager_is_reset(&self, hull_time_shift: f32, center_hull_time_shift: f32) {
        self.sum_angular_hull_time
            .set(self.sum_angular_hull_time.get() + (hull_time_shift - center_hull_time_shift));
    }

    pub fn min_distance_hull_limit_exceeded_event(&self, hull_intrusion_value: f32) {
        if self.status.get() == MinDistanceStatus::HullRecursive {
            self.recursive_hull_limit_exceeded_event();
            return;
        }

        let first_synapse = self.get_sorted_synapse(0);
        let second_synapse = self.get_sorted_synapse(1);

        let first_object = first_synapse.linked_object();
        let second_object = second_synapse.linked_object();
        let first_hull_manager = &first_object.hull_manager;
        let second_hull_manager = &second_object.hull_manager;

        let first_core = first_object.physical_core.get();

        let second_core = second_object.physical_core.get();

        let current_time = first_object.environment.get().current_time.get();
        let mut first_center = FloatPoint::default();
        first_core.calculate_position_at(current_time, &mut first_center);
        let mut second_center = FloatPoint::default();
        second_core.calculate_position_at(current_time, &mut second_center);

        let center_difference = first_center - second_center;

        let first_speed = first_core.current_speed.get()
            + first_core.max_surface_rotation_speed.get()
            + NumericLimits::DOUBLE_EPSILON;
        let second_speed = second_core.current_speed.get()
            + second_core.max_surface_rotation_speed.get()
            + NumericLimits::DOUBLE_EPSILON;
        let total_speed = first_speed + second_speed;

        if !self.disable_halfspace_optimization.get() {
            let new_contact_dot_center_difference =
                center_difference.dot_product(&self.contact_plane.get());
            let delta_center_distance =
                self.contact_dot_center_difference.get() - new_contact_dot_center_difference;

            let first_angular_hull_time = first_hull_manager.get_angular_hull_time(current_time);
            let second_angular_hull_time = second_hull_manager.get_angular_hull_time(current_time);

            let sum_angular_hull_time = first_angular_hull_time + second_angular_hull_time;
            let angular_movement = sum_angular_hull_time - self.sum_angular_hull_time.get();

            let estimated_distance =
                self.length.get() - angular_movement - delta_center_distance + hull_intrusion_value;
            const LOOK_AHEAD_FACTOR: f32 = 6.0f32;

            if estimated_distance
                > total_speed * first_object.environment.get().delta_psi_time() * LOOK_AHEAD_FACTOR
            {
                self.sum_angular_hull_time.set(sum_angular_hull_time);
                self.contact_dot_center_difference
                    .set(new_contact_dot_center_difference);
                self.length.set(estimated_distance - hull_intrusion_value);

                let distance_factor = estimated_distance / total_speed;
                let first_hull_distance = distance_factor * first_speed;
                let second_hull_distance = distance_factor * second_speed;

                let first_listener: Rc<dyn HullListener> = first_synapse.clone();
                first_synapse.linked_object().hull_manager.update_synapse(
                    first_listener,
                    current_time,
                    first_hull_distance,
                );
                let second_listener: Rc<dyn HullListener> = second_synapse.clone();
                second_synapse.linked_object().hull_manager.update_synapse(
                    second_listener,
                    current_time,
                    second_hull_distance,
                );
                return;
            }
        }

        let manager = first_object.environment.get().min_distance_manager.get();
        manager.remove_hull_min_distance(&self.rc());

        if self.function.get() != MinDistanceFunction::Phantom {
            manager.insert_and_recalculate_exact_min_distance(&self.rc());
        } else {
            manager.insert_and_recalculate_phantom_min_distance(&self.rc());
        }
    }

    pub fn try_to_generate_managed_friction(
        &self,
        associated_friction_system: &mut Option<Rc<FrictionSystem>>,
        has_new_contact: &mut bool,
        surviving_simulation_unit: &Rc<SimulationUnit>,
        recalculate_friction_values: bool,
    ) -> Option<Rc<ContactPoint>> {
        let min_distance = self;
        let first_object = self.get_sorted_synapse(0).linked_object();
        let second_object = self.get_sorted_synapse(1).linked_object();

        let first_friction_system: Rc<FrictionSystem>;
        let second_friction_system: Rc<FrictionSystem>;
        let mut first_friction_info: Option<Rc<FrictionInfoForCore>>;
        let mut second_friction_info: Option<Rc<FrictionInfoForCore>>;

        let mut first_core: Rc<Core> = first_object.friction_core.get();
        let mut second_core: Rc<Core> = second_object.friction_core.get();

        if first_core.physically_unmovable.get() {
            std::mem::swap(&mut first_core, &mut second_core);
        }

        first_friction_info = first_core.get_movable_core_friction_info();

        let environment = first_core.environment.get();
        let mut was_generated = false;

        let contact_point: Option<Rc<ContactPoint>> =
            FrictionManager::generate_contact_point(min_distance, &mut was_generated);
        let Some(contact_point) = contact_point else {
            *has_new_contact = false;
            return None;
        };
        if !was_generated {
            debug_assert!(first_friction_info.is_some());
            *associated_friction_system =
                Some(first_friction_info.as_ref().unwrap().owner_system.get());
            *has_new_contact = false;
            if recalculate_friction_values {
                contact_point.recalculate_friction_values();
                contact_point.read_materials_for_contact_situation(&contact_point.contact_info());
            }
            return Some(contact_point);
        }
        if recalculate_friction_values {
            contact_point.recalculate_friction_values();
            contact_point.read_materials_for_contact_situation(&contact_point.contact_info());
        }

        *has_new_contact = true;

        let affected_friction_system: Rc<FrictionSystem>;

        if let Some(first_info) = first_friction_info.clone() {
            first_friction_system = first_info.owner_system.get();
            second_friction_info = second_core.get_friction_info(&first_friction_system);
            if second_friction_info.is_some() {
                first_friction_system.add_contact_to_system(&contact_point);
                first_friction_system.contact_added_update_pair_info(&contact_point);
                affected_friction_system = first_friction_system;
            } else {
                second_friction_info = if second_core.physically_unmovable.get() {
                    None
                } else {
                    second_core.get_movable_core_friction_info()
                };
                if let Some(second_info) = second_friction_info.clone() {
                    first_friction_system.merge_friction_system(&second_info.owner_system.get());
                } else {
                    let new_info = FrictionInfoForCore::new(&first_friction_system);
                    second_friction_info = Some(new_info.clone());
                    second_core.add_friction_info(&new_info);
                    first_friction_system.add_core_to_system(&second_core);
                }

                first_friction_system.add_contact_to_system(&contact_point);
                first_friction_system.contact_added_update_pair_info(&contact_point);
                affected_friction_system = first_friction_system;
            }
        } else {
            second_friction_info = if !second_core.physically_unmovable.get() {
                second_core.get_movable_core_friction_info()
            } else {
                None
            };
            if let Some(second_info) = second_friction_info.clone() {
                second_friction_system = second_info.owner_system.get();
                let new_info = FrictionInfoForCore::new(&second_friction_system);
                first_friction_info = Some(new_info.clone());
                first_core.add_friction_info(&new_info);
                second_friction_system.add_core_to_system(&first_core);
                second_friction_system.add_contact_to_system(&contact_point);
                second_friction_system.contact_added_update_pair_info(&contact_point);
                affected_friction_system = second_friction_system;
            } else {
                let new_system: Rc<FrictionSystem> = FrictionSystem::new(&environment);
                let new_second_info = FrictionInfoForCore::new(&new_system);
                second_friction_info = Some(new_second_info.clone());
                let new_first_info = FrictionInfoForCore::new(&new_system);
                first_friction_info = Some(new_first_info.clone());
                second_core.add_friction_info(&new_second_info);
                first_core.add_friction_info(&new_first_info);

                new_system.add_contact_to_system(&contact_point);
                new_system.contact_added_update_pair_info(&contact_point);
                new_system.add_core_to_system(&first_core);
                new_system.add_core_to_system(&second_core);
                affected_friction_system = new_system;
            }
        }

        first_friction_info
            .as_ref()
            .unwrap()
            .add_contact_point(&contact_point);
        second_friction_info
            .as_ref()
            .unwrap()
            .add_contact_point(&contact_point);

        *associated_friction_system = Some(affected_friction_system);
        contact_point.calculate_worst_case_virtual_mass();

        let first_unit: Rc<SimulationUnit> = first_core.simulation_unit_of_core.get();
        let second_unit: Rc<SimulationUnit> = second_core.simulation_unit_of_core.get();

        if !(second_core.physically_unmovable.get() | first_core.physically_unmovable.get())
            && !Rc::ptr_eq(&first_unit, &second_unit)
        {
            if Rc::ptr_eq(&second_unit, surviving_simulation_unit) {
                second_unit.fuse_with(&first_unit);
                first_unit.delete();
            } else {
                first_unit.fuse_with(&second_unit);
                second_unit.delete();
            }
        }
        Some(contact_point)
    }

    pub fn do_impact(&self) {
        if self.is_recursive() {
            self.recursive_do_impact()
        } else {
            self.base_do_impact()
        }
    }

    pub fn base_do_impact(&self) {
        let environment: Rc<PhysicsEnvironment> = self.environment();

        let mut objects: [Option<Rc<RealObject>>; 2] = [None, None];

        let mut synapse_index: i32 = 0;
        while synapse_index < 2 {
            let synapse = self.get_synapse(synapse_index);
            let real_object = synapse.linked_object();
            objects[synapse_index as usize] = Some(real_object.clone());
            real_object.revive_object_for_simulation();
            synapse_index += 1;
        }

        let objects: [Rc<RealObject>; 2] = objects.map(|real_object| real_object.unwrap());

        let mut object_index: i32 = 0;
        while object_index < 2 {
            let core = objects[object_index as usize].physical_core.get();
            if core.movement_state.get().is_simulated() {
                core.synchronize_with_rotation_z();
            }
            object_index += 1;
        }

        environment.min_distance_event_timestamp_reference.set(
            environment
                .min_distance_event_timestamp_reference
                .get()
                .wrapping_add(1),
        );

        LongTermImpactSolver::do_impact_of_two_objects(&self.rc(), &objects[0], &objects[1]);
    }
}

impl TimeEvent for MinDistance {
    fn min_list_index(&self) -> i32 {
        self.min_list_index.get()
    }

    fn set_min_list_index(&self, index: i32) {
        self.min_list_index.set(index);
    }

    fn simulate_time_event(&self, _environment: &Rc<PhysicsEnvironment>) {
        let min_distance = self;

        min_distance.recalculate_min_distance();

        if min_distance.recalculation_result.get() == MinDistanceRecalculationResult::Success {
            if Self::is_collision_event(min_distance.next_event_type.get()) {
                let length = min_distance.length.get();
                let impact_distance = self.collision_distance()
                    + MinDistanceSettings::instance()
                        .min_distance_change_force_distance
                        .get();
                if length < impact_distance {
                    let current: Rc<dyn Collision> = min_distance.rc();
                    MinDistance::set_current_impact_min_distance(Some(current));
                    min_distance.do_impact();
                    MinDistance::set_current_impact_min_distance(None);
                    if let Some(dropped) = MinDistance::delete_after_impact() {
                        MinDistance::set_delete_after_impact(None);
                        dropped.delete();
                    }
                } else {
                    min_distance
                        .update_exact_min_distance_events(false, MinDistanceEventHint::BigDelay);
                }
            } else {
                min_distance
                    .update_exact_min_distance_events(false, MinDistanceEventHint::SmallDelay);
            }
        }
    }
}

impl IIndexedVectorListElement for MinDistance {
    fn get_index_in_list(&self, list_slot: i32) -> i32 {
        self.collision.get_index_in_list(list_slot)
    }

    fn set_index_in_list(&self, old_index: i32, new_index: i32) {
        self.collision.set_index_in_list(old_index, new_index);
    }
}

impl Collision for MinDistance {
    fn collision_base(&self) -> &CollisionBase {
        &self.collision
    }

    fn get_objects(&self) -> [Rc<RealObject>; 2] {
        [
            self.get_min_distance_synapse(0).linked_object(),
            self.get_min_distance_synapse(1).linked_object(),
        ]
    }

    fn get_ledges(&self) -> [Option<Rc<CompactLedge>>; 2] {
        [
            Some(self.get_min_distance_synapse(0).edge().compact_ledge()),
            Some(self.get_min_distance_synapse(1).edge().compact_ledge()),
        ]
    }

    fn delete(&self) {
        if self.is_recursive() {
            self.recursive_delete()
        } else {
            self.base_delete()
        }
    }

    fn as_min_distance(&self) -> Option<Rc<MinDistance>> {
        Some(self.rc())
    }
}
