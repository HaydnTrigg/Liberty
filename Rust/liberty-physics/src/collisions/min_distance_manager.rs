use std::cell::RefCell;
use std::rc::{Rc, Weak};

use crate::collisions::{
    Collision, CompactLedge, ICollisionDelegator, MinDistance, MinDistanceEventHint,
    MinDistanceFunction, MinDistanceRecalculationResult, MinDistanceStatus, OctreeElement,
};
use crate::simulation::{
    MovementType, MovementTypeExtensions, PhantomController, PhysicsEnvironment, RealObject,
};
use crate::utility::{
    DiffHash, FloatPoint, IDiffHashComparer, IndexedVectorList, ListPool, MinList, NumericLimits,
    OptLink, WeakLink, identity_hash_option, same, same_option,
};

#[derive(Clone, Default)]
pub struct LedgePairKey {
    pub ledges: [Option<Rc<CompactLedge>>; 2],
}

#[derive(Clone, Copy, Debug, Default)]
pub struct LedgePairComparer;

impl LedgePairComparer {
    fn hash_ledge_pair(
        first_ledge: &Option<Rc<CompactLedge>>,
        second_ledge: &Option<Rc<CompactLedge>>,
    ) -> i32 {
        let hash =
            identity_hash_option(first_ledge) ^ identity_hash_option(second_ledge).wrapping_mul(75);
        hash.wrapping_add(1023i32.wrapping_mul(hash >> 8))
    }

    pub fn calculate_hash_index(key: &LedgePairKey) -> i32 {
        Self::hash_ledge_pair(&key.ledges[0], &key.ledges[1])
    }

    pub fn calculate_hash_index_element(collision: &Rc<dyn Collision>, key: &LedgePairKey) -> i32 {
        let _ = key;
        let ledges = collision.get_ledges();
        Self::hash_ledge_pair(&ledges[0], &ledges[1])
    }

    pub fn are_equal(collision: &Rc<dyn Collision>, search: &LedgePairKey) -> bool {
        let ledges = collision.get_ledges();
        same_option(&ledges[0], &search.ledges[0]) && same_option(&ledges[1], &search.ledges[1])
    }
}

impl IDiffHashComparer<Rc<dyn Collision>, LedgePairKey> for LedgePairComparer {
    fn calculate_hash_index(search: &LedgePairKey) -> i32 {
        LedgePairComparer::calculate_hash_index(search)
    }

    fn calculate_hash_index_element(element: &Rc<dyn Collision>, reference: &LedgePairKey) -> i32 {
        LedgePairComparer::calculate_hash_index_element(element, reference)
    }

    fn are_equal(element: &Rc<dyn Collision>, search: &LedgePairKey) -> bool {
        LedgePairComparer::are_equal(element, search)
    }
}

#[derive(Clone, Copy, Debug, Default)]
pub struct ObjectPairComparer;

impl ObjectPairComparer {
    pub fn calculate_hash_index(real_object: &Rc<RealObject>) -> i32 {
        let hash = real_object.serial_number.get();
        hash.wrapping_add(1023i32.wrapping_mul(hash >> 8))
    }

    pub fn calculate_hash_index_element(
        collision: &Rc<dyn Collision>,
        reference_object: &Rc<RealObject>,
    ) -> i32 {
        let objects = collision.get_objects();
        let hash = objects[0].serial_number.get()
            ^ objects[1].serial_number.get()
            ^ reference_object.serial_number.get();
        hash.wrapping_add(1023i32.wrapping_mul(hash >> 8))
    }

    pub fn are_equal(collision: &Rc<dyn Collision>, search: &Rc<RealObject>) -> bool {
        let objects = collision.get_objects();
        if same(&objects[0], search) {
            return true;
        }
        if same(&objects[1], search) {
            return true;
        }
        false
    }
}

impl IDiffHashComparer<Rc<dyn Collision>, Rc<RealObject>> for ObjectPairComparer {
    fn calculate_hash_index(search: &Rc<RealObject>) -> i32 {
        ObjectPairComparer::calculate_hash_index(search)
    }

    fn calculate_hash_index_element(
        element: &Rc<dyn Collision>,
        reference: &Rc<RealObject>,
    ) -> i32 {
        ObjectPairComparer::calculate_hash_index_element(element, reference)
    }

    fn are_equal(element: &Rc<dyn Collision>, search: &Rc<RealObject>) -> bool {
        ObjectPairComparer::are_equal(element, search)
    }
}

pub struct MinDistanceManager {
    this: Weak<MinDistanceManager>,
    pub environment: WeakLink<PhysicsEnvironment>,
    pub exact_min_distances: OptLink<MinDistance>,
    pub invalid_min_distances: OptLink<MinDistance>,
    colliding_elements: RefCell<Vec<Rc<OctreeElement>>>,
}

pub struct ObjectLedges<'a> {
    pub object: &'a Rc<RealObject>,
    pub single_ledge: Option<&'a Rc<CompactLedge>>,
    pub root_ledge: Option<&'a Rc<CompactLedge>>,
}

impl MinDistanceManager {
    pub fn rc(&self) -> Rc<MinDistanceManager> {
        self.this.upgrade().unwrap()
    }

    pub fn create_exact_min_distances(
        ObjectLedges {
            object: first_object,
            single_ledge: first_single_ledge,
            root_ledge: first_root_ledge,
        }: ObjectLedges,
        ObjectLedges {
            object: second_object,
            single_ledge: second_single_ledge,
            root_ledge: second_root_ledge,
        }: ObjectLedges,
        scan_radius: f32,
        min_distances: &RefCell<IndexedVectorList<Rc<dyn Collision>>>,
        delegator: &Rc<dyn ICollisionDelegator>,
    ) {
        let environment = first_object.environment.get();
        let mut first_ledges = ListPool::<Rc<CompactLedge>>::rent();
        let mut second_ledges = ListPool::<Rc<CompactLedge>>::rent();

        match first_single_ledge {
            None => {
                let mut second_center_in_first_object_space = FloatPoint::default();
                let second_core = second_object.physical_core.get();
                let mut second_center = FloatPoint::default();
                second_core
                    .calculate_position_at(environment.current_time.get(), &mut second_center);
                let first_search_radius: f32 = second_core.upper_limit_radius.get()
                    + first_object.extra_radius.get()
                    + scan_radius;
                let first_object_cache = first_object.get_cache_object_no_lock();
                first_object_cache
                    .world_from_object
                    .get()
                    .inverse_transform_point(
                        &second_center,
                        &mut second_center_in_first_object_space,
                    );
                first_object.surface_manager.get_all_ledges_within_radius(
                    &second_center_in_first_object_space,
                    first_search_radius,
                    first_root_ledge,
                    second_single_ledge,
                    &mut first_ledges,
                );
            }
            Some(first_single_ledge) => {
                first_ledges.push(first_single_ledge.clone());
            }
        }

        match second_single_ledge {
            None => {
                let mut first_center_in_second_object_space = FloatPoint::default();
                let first_core = first_object.physical_core.get();
                let mut first_center = FloatPoint::default();
                first_core.calculate_position_at(environment.current_time.get(), &mut first_center);
                let second_search_radius: f32 = first_core.upper_limit_radius.get()
                    + second_object.extra_radius.get()
                    + scan_radius;
                let second_object_cache = second_object.get_cache_object_no_lock();
                second_object_cache
                    .world_from_object
                    .get()
                    .inverse_transform_point(
                        &first_center,
                        &mut first_center_in_second_object_space,
                    );
                second_object.surface_manager.get_all_ledges_within_radius(
                    &first_center_in_second_object_space,
                    second_search_radius,
                    second_root_ledge,
                    first_single_ledge,
                    &mut second_ledges,
                );
            }
            Some(second_single_ledge) => {
                second_ledges.push(second_single_ledge.clone());
            }
        }

        let mut buffer_size = 1024;

        let mut required_size = (first_ledges.len() as i32)
            .wrapping_mul(second_ledges.len() as i32)
            + min_distances.borrow().count()
            + 1;
        required_size <<= 1;
        while buffer_size > required_size {
            buffer_size >>= 1;
        }

        let mut diff_hash = DiffHash::<LedgePairComparer, Rc<dyn Collision>, LedgePairKey>::new(
            &min_distances.borrow(),
            buffer_size,
            &LedgePairKey::default(),
        );
        let mut new_collisions = ListPool::<Rc<dyn Collision>>::rent();

        let mut first_ledge_index = first_ledges.len() as i32 - 1;
        while first_ledge_index >= 0 {
            let first_ledge = first_ledges[first_ledge_index as usize].clone();
            let first_triangle = first_ledge.first_triangle();
            let mut key = LedgePairKey::default();
            key.ledges[0] = Some(first_ledge.clone());

            let mut second_ledge_index = second_ledges.len() as i32 - 1;
            while second_ledge_index >= 0 {
                let second_ledge = second_ledges[second_ledge_index as usize].clone();
                second_ledge_index -= 1;
                key.ledges[1] = Some(second_ledge.clone());

                if diff_hash
                    .find_and_move_to_front(
                        &mut min_distances.borrow_mut(),
                        &key,
                        &LedgePairKey::default(),
                    )
                    .is_some()
                {
                    continue;
                }

                let new_min_distance = if !first_ledge.is_terminal() || !second_ledge.is_terminal()
                {
                    MinDistance::new_recursive(&environment, delegator.clone())
                } else {
                    MinDistance::new(&environment, delegator.clone())
                };
                let second_triangle = second_ledge.first_triangle();
                new_min_distance.initialize_min_distance(
                    first_object,
                    second_object,
                    &first_triangle.first_edge(),
                    &second_triangle.first_edge(),
                );
                new_collisions.push(new_min_distance);
            }
            first_ledge_index -= 1;
        }
        let mut collision_index = min_distances.borrow().count() - 1;
        while collision_index >= diff_hash.found_count {
            let collision = min_distances.borrow().get(collision_index);
            collision.delete();
            collision_index -= 1;
        }
        let mut collision_index = new_collisions.len() as i32 - 1;
        while collision_index >= 0 {
            let collision = new_collisions[collision_index as usize].clone();
            min_distances.borrow_mut().add(collision);
            collision_index -= 1;
        }
        ListPool::return_list(first_ledges);
        ListPool::return_list(second_ledges);
        ListPool::return_list(new_collisions);
    }

    pub fn insert_exact_min_distance(&self, new_min_distance: &Rc<MinDistance>) {
        new_min_distance.status.set(MinDistanceStatus::Exact);

        new_min_distance.next.set(self.exact_min_distances.get());
        new_min_distance.previous.set(None);

        if let Some(next) = new_min_distance.next.get() {
            next.previous.set(Some(new_min_distance.clone()));
        }
        self.exact_min_distances.set(Some(new_min_distance.clone()));

        let first_synapse = new_min_distance.get_synapse(0);
        let second_synapse = new_min_distance.get_synapse(1);

        first_synapse.insert_exact_synapse_in_object();
        second_synapse.insert_exact_synapse_in_object();
    }

    pub fn insert_invalid_min_distance(&self, new_min_distance: &Rc<MinDistance>) {
        new_min_distance.status.set(MinDistanceStatus::Invalid);

        new_min_distance.next.set(self.invalid_min_distances.get());
        new_min_distance.previous.set(None);

        if let Some(next) = new_min_distance.next.get() {
            next.previous.set(Some(new_min_distance.clone()));
        }
        self.invalid_min_distances
            .set(Some(new_min_distance.clone()));
        new_min_distance
            .get_synapse(0)
            .insert_invalid_synapse_in_object();
        new_min_distance
            .get_synapse(1)
            .insert_invalid_synapse_in_object();
    }

    pub fn insert_and_recalculate_exact_min_distance(&self, new_min_distance: &Rc<MinDistance>) {
        new_min_distance.status.set(MinDistanceStatus::Exact);

        new_min_distance.next.set(self.exact_min_distances.get());
        new_min_distance.previous.set(None);

        if let Some(next) = new_min_distance.next.get() {
            next.previous.set(Some(new_min_distance.clone()));
        }

        let first_synapse = new_min_distance.get_synapse(0);
        let second_synapse = new_min_distance.get_synapse(1);

        first_synapse.insert_exact_synapse_in_object();
        second_synapse.insert_exact_synapse_in_object();

        self.exact_min_distances.set(Some(new_min_distance.clone()));
        new_min_distance.recalculate_min_distance();

        if new_min_distance.recalculation_result.get() == MinDistanceRecalculationResult::Success {
            let first_core = new_min_distance
                .get_synapse(0)
                .linked_object()
                .physical_core
                .get();
            let second_core = new_min_distance
                .get_synapse(1)
                .linked_object()
                .physical_core
                .get();
            let allow_hull_conversion = first_core.movement_state.get()
                != MovementType::GetMinDistances
                && second_core.movement_state.get() != MovementType::GetMinDistances;
            new_min_distance
                .update_exact_min_distance_events(allow_hull_conversion, MinDistanceEventHint::Now);
        } else {
            new_min_distance.exact_min_distance_went_invalid(self);
        }
    }

    pub fn insert_and_recalculate_phantom_min_distance(&self, new_min_distance: &Rc<MinDistance>) {
        new_min_distance.recalculate_invalid_min_distance();

        let mut uncertainty: f32;
        if new_min_distance.recalculation_result.get() == MinDistanceRecalculationResult::Success {
            if new_min_distance.length.get() > 0.0f32 {
                if new_min_distance.is_in_phantom_set.get() {
                    Self::min_distance_left_phantom(new_min_distance);
                }
                self.insert_exact_min_distance(new_min_distance);
                new_min_distance
                    .update_exact_min_distance_events(true, MinDistanceEventHint::BigDelay);

                return;
            }
            uncertainty = -new_min_distance.length.get();
        } else {
            uncertainty = new_min_distance.sum_extra_radius.get();
        }

        let mut full_collision = false;
        let first_synapse = new_min_distance.get_synapse(0);
        let first_object = first_synapse.linked_object();
        let first_phantom_controller = first_object.controller_phantom.get();
        if let Some(first_phantom_controller) = first_phantom_controller {
            uncertainty += PhantomController::EXIT_POLICY_EXTRA_RADIUS;
            full_collision = first_phantom_controller.full_collision.get();
        } else {
            let second_synapse = new_min_distance.get_synapse(1);
            let second_object = second_synapse.linked_object();
            let second_phantom_controller = second_object.controller_phantom.get();
            if let Some(second_phantom_controller) = second_phantom_controller {
                uncertainty += PhantomController::EXIT_POLICY_EXTRA_RADIUS;
                full_collision = second_phantom_controller.full_collision.get();
            }
        }
        Self::insert_lazy_hull_min_distance(new_min_distance, uncertainty);
        if full_collision {
            if new_min_distance.is_recursive() {
                new_min_distance.exact_phantom_min_distance_went_invalid();
                return;
            }
        } else if new_min_distance.is_in_phantom_set.get() {
            return;
        }
        Self::min_distance_entered_phantom(new_min_distance);
    }

    pub fn recheck_octree_element(&self, real_object: &Rc<RealObject>) {
        self.colliding_elements.borrow_mut().clear();

        let Some(element) = real_object.octree_entry.get() else {
            return;
        };

        let environment = self.environment.get();
        let core = real_object.physical_core.get();

        environment.octree_manager.remove_octree_element(&element);

        let object_position = core.world_from_core_last_psi.get().translation;
        let mut center = element.center.get();
        center.set(&object_position);
        element.center.set(center);

        let hull_manager = real_object;

        let collision_range = environment
            .range_manager
            .get()
            .get_collision_range_in_world(real_object);
        let check_radius = collision_range + core.upper_limit_radius.get();

        let mut colliding_elements = std::mem::take(&mut *self.colliding_elements.borrow_mut());
        let radius: f32 = environment.octree_manager.insert_octree_element(
            Some(&element),
            check_radius,
            check_radius,
            &mut colliding_elements,
        );
        *self.colliding_elements.borrow_mut() = colliding_elements;

        let real_hull_time = radius - core.upper_limit_radius.get();
        element.add_to_hull_manager(hull_manager, real_hull_time);

        let mut buffer_size = 1024;
        let mut required_size = element.object_pair_collisions.borrow().count()
            + self.colliding_elements.borrow().len() as i32
            + 1;
        required_size <<= 2;
        while buffer_size > required_size {
            buffer_size >>= 1;
        }
        let mut diff_hash = DiffHash::<ObjectPairComparer, Rc<dyn Collision>, Rc<RealObject>>::new(
            &element.object_pair_collisions.borrow(),
            buffer_size,
            real_object,
        );

        let mut new_objects = ListPool::<Rc<RealObject>>::rent();

        let mut element_index = self.colliding_elements.borrow().len() as i32 - 1;
        while element_index >= 0 {
            let colliding_element =
                self.colliding_elements.borrow()[element_index as usize].clone();
            element_index -= 1;

            let first_object = real_object.clone();
            let second_object = colliding_element.real_object.get();
            if !first_object.flags.get().object_movement_state.can_collide()
                && !second_object
                    .flags
                    .get()
                    .object_movement_state
                    .can_collide()
            {
                continue;
            }
            if same(
                &first_object.friction_core.get(),
                &second_object.friction_core.get(),
            ) {
                continue;
            }

            if !environment
                .world
                .get()
                .check_objects_for_collision_detection(&first_object, &second_object)
            {
                continue;
            }
            if diff_hash
                .find_and_move_to_front(
                    &mut element.object_pair_collisions.borrow_mut(),
                    &second_object,
                    &first_object,
                )
                .is_some()
            {
                continue;
            }
            new_objects.push(second_object);
        }
        self.colliding_elements.borrow_mut().clear();
        let mut collision_index = element.object_pair_collisions.borrow().count() - 1;
        while collision_index >= diff_hash.found_count {
            let collision = element.object_pair_collisions.borrow().get(collision_index);
            collision_index -= 1;
            if MinDistance::holds_impact_min_distance(&collision) {
                MinDistance::set_delete_after_impact(Some(collision));
                continue;
            }
            collision.delete();
        }
        let mut object_index = new_objects.len() as i32 - 1;
        while object_index >= 0 {
            let second_object = new_objects[object_index as usize].clone();
            environment
                .collision_delegator_root
                .delegate_collisions_for_object(real_object, &second_object);
            object_index -= 1;
        }
        ListPool::return_list(new_objects);
    }

    pub fn enable_collision_detection_for_object(&self, real_object: &Rc<RealObject>) {
        if let Some(octree_entry) = real_object.octree_entry.get() {
            octree_entry.delete();
        }
        real_object.octree_entry.set(None);
        real_object
            .octree_entry
            .set(Some(OctreeElement::new(real_object)));
        self.recheck_octree_element(real_object);
    }

    pub fn recalculate_all_exact_min_distance_events(&self) {
        let mut min_distance = self.exact_min_distances.get();
        while let Some(current_min_distance) = min_distance {
            let next_min_distance = current_min_distance.next.get();
            current_min_distance
                .update_exact_min_distance_events(true, MinDistanceEventHint::SmallDelay);
            min_distance = next_min_distance;
        }
    }

    pub fn recalculate_all_exact_min_distances(&self) {
        let mut min_distance = self.exact_min_distances.get();
        while let Some(current_min_distance) = min_distance {
            let next_min_distance = current_min_distance.next.get();
            self.recalculate_exact_min_distance(&current_min_distance);
            min_distance = next_min_distance;
        }
    }

    pub fn remove_exact_min_distance(&self, min_distance: &Rc<MinDistance>) {
        if min_distance.min_list_index.get() != MinList::UNUSED {
            let time_manager = self.environment.get().time_manager.clone();
            time_manager.remove_event(&**min_distance);
            min_distance.min_list_index.set(MinList::UNUSED);
        }

        if let Some(next) = min_distance.next.get() {
            next.previous.set(min_distance.previous.get());
        }
        if let Some(previous) = min_distance.previous.get() {
            previous.next.set(min_distance.next.get());
        } else {
            self.exact_min_distances.set(min_distance.next.get());
        }

        min_distance
            .get_synapse(0)
            .remove_exact_synapse_from_object();
        min_distance
            .get_synapse(1)
            .remove_exact_synapse_from_object();
    }

    pub fn remove_invalid_min_distance(&self, min_distance: &Rc<MinDistance>) {
        if let Some(next) = min_distance.next.get() {
            next.previous.set(min_distance.previous.get());
        }
        if let Some(previous) = min_distance.previous.get() {
            previous.next.set(min_distance.next.get());
        } else {
            self.invalid_min_distances.set(min_distance.next.get());
        }
        min_distance
            .get_synapse(0)
            .remove_invalid_synapse_from_object();
        min_distance
            .get_synapse(1)
            .remove_invalid_synapse_from_object();
    }

    pub fn remove_hull_min_distance(&self, min_distance: &Rc<MinDistance>) {
        let first_synapse = min_distance.get_synapse(0);
        let second_synapse = min_distance.get_synapse(1);
        first_synapse
            .linked_object()
            .hull_manager
            .remove_synapse(&*first_synapse);
        second_synapse
            .linked_object()
            .hull_manager
            .remove_synapse(&*second_synapse);
    }

    pub fn insert_hull_min_distance_split(
        min_distance: &Rc<MinDistance>,
        first_hull_time: f32,
        second_hull_time: f32,
    ) {
        min_distance.status.set(MinDistanceStatus::Hull);

        let first_synapse = min_distance.get_synapse(0);
        let second_synapse = min_distance.get_synapse(1);

        let first_center_hull_time = first_synapse.insert_in_hull_manager(first_hull_time);
        let second_center_hull_time = second_synapse.insert_in_hull_manager(second_hull_time);
        min_distance
            .sum_angular_hull_time
            .set(first_center_hull_time + second_center_hull_time);
    }

    pub fn insert_hull_min_distance(min_distance: &Rc<MinDistance>, hull_time: f32) {
        let first_object = min_distance.get_synapse(0).linked_object();
        let second_object = min_distance.get_synapse(1).linked_object();

        if !first_object.flags.get().object_movement_state.is_moving() {
            Self::insert_hull_min_distance_split(min_distance, 0.0f32, hull_time);
        } else if !second_object.flags.get().object_movement_state.is_moving() {
            Self::insert_hull_min_distance_split(min_distance, hull_time, 0.0f32);
        } else {
            let first_core = first_object.physical_core.get();
            let second_core = second_object.physical_core.get();

            let first_speed = first_core.max_surface_rotation_speed.get()
                + first_core.current_speed.get()
                + NumericLimits::FLOAT_EPSILON;
            let second_speed = second_core.max_surface_rotation_speed.get()
                + second_core.current_speed.get()
                + NumericLimits::FLOAT_EPSILON;
            let first_corrected_speed = first_speed + 0.1f32 * second_speed;
            let second_corrected_speed = second_speed + 0.1f32 * first_speed;
            let sum_speed = first_corrected_speed + second_corrected_speed;
            let factor = hull_time / sum_speed;
            Self::insert_hull_min_distance_split(
                min_distance,
                factor * first_corrected_speed,
                factor * second_corrected_speed,
            );
        }
    }

    pub fn insert_lazy_hull_min_distance_split(
        min_distance: &Rc<MinDistance>,
        first_hull_time: f32,
        second_hull_time: f32,
    ) {
        min_distance.status.set(MinDistanceStatus::Hull);

        min_distance
            .get_synapse(0)
            .insert_lazy_in_hull_manager(first_hull_time);
        min_distance
            .get_synapse(1)
            .insert_lazy_in_hull_manager(second_hull_time);
    }

    pub fn insert_lazy_hull_min_distance(min_distance: &Rc<MinDistance>, hull_time: f32) {
        let first_object = min_distance.get_synapse(0).linked_object();
        let second_object = min_distance.get_synapse(1).linked_object();

        if !first_object.flags.get().object_movement_state.is_moving() {
            Self::insert_lazy_hull_min_distance_split(
                min_distance,
                NumericLimits::FLOAT_EPSILON,
                hull_time,
            );
        } else if !second_object.flags.get().object_movement_state.is_moving() {
            Self::insert_lazy_hull_min_distance_split(
                min_distance,
                hull_time,
                NumericLimits::FLOAT_EPSILON,
            );
        } else {
            let first_core = first_object.physical_core.get();
            let second_core = second_object.physical_core.get();

            let first_speed = first_core.max_surface_rotation_speed.get()
                + first_core.current_speed.get()
                + NumericLimits::FLOAT_EPSILON;
            let second_speed = second_core.max_surface_rotation_speed.get()
                + second_core.current_speed.get()
                + NumericLimits::FLOAT_EPSILON;
            let first_corrected_speed = first_speed + 0.1f32 * second_speed;
            let second_corrected_speed = second_speed + 0.1f32 * first_speed;
            let sum_speed = first_corrected_speed + second_corrected_speed;
            let factor = hull_time / sum_speed;
            Self::insert_lazy_hull_min_distance_split(
                min_distance,
                factor * first_corrected_speed,
                factor * second_corrected_speed,
            );
        }
    }

    pub fn min_distance_entered_phantom(min_distance: &Rc<MinDistance>) {
        if !min_distance.is_in_phantom_set.get() {
            min_distance.is_in_phantom_set.set(true);
            min_distance.disable_halfspace_optimization.set(true);
            let first_object = min_distance.get_synapse(0).linked_object();
            if let Some(first_phantom_controller) = first_object.controller_phantom.get() {
                first_phantom_controller.min_distance_entered_volume(min_distance);
            }
            let second_object = min_distance.get_synapse(1).linked_object();
            if let Some(second_phantom_controller) = second_object.controller_phantom.get() {
                second_phantom_controller.min_distance_entered_volume(min_distance);
            }
        }
    }

    pub fn min_distance_left_phantom(min_distance: &Rc<MinDistance>) {
        if min_distance.is_in_phantom_set.get() {
            min_distance.disable_halfspace_optimization.set(false);
            min_distance.is_in_phantom_set.set(false);
            let first_synapse = min_distance.get_synapse(0);
            if let Some(first_phantom_controller) =
                first_synapse.linked_object().controller_phantom.get()
            {
                first_phantom_controller.min_distance_left_volume(min_distance);
            }
            let second_synapse = min_distance.get_synapse(1);
            if let Some(second_phantom_controller) =
                second_synapse.linked_object().controller_phantom.get()
            {
                second_phantom_controller.min_distance_left_volume(min_distance);
            }
        }
    }

    pub fn new(environment: &Weak<PhysicsEnvironment>) -> Rc<MinDistanceManager> {
        Rc::new_cyclic(|this| MinDistanceManager {
            this: this.clone(),
            environment: WeakLink::from_weak(environment.clone()),
            exact_min_distances: OptLink::none(),
            invalid_min_distances: OptLink::none(),
            colliding_elements: RefCell::new(Vec::with_capacity(128)),
        })
    }

    pub fn delete(&self) {
        let mut min_distance = self.exact_min_distances.get();
        while let Some(current_min_distance) = min_distance {
            let next_min_distance = current_min_distance.next.get();
            current_min_distance.delete();
            min_distance = next_min_distance;
        }

        let mut min_distance = self.invalid_min_distances.get();
        while let Some(current_min_distance) = min_distance {
            let next_min_distance = current_min_distance.next.get();
            current_min_distance.delete();
            min_distance = next_min_distance;
        }
    }

    pub fn recalculate_exact_min_distance(&self, min_distance: &Rc<MinDistance>) {
        min_distance.recalculate_min_distance();
        if min_distance.function.get() == MinDistanceFunction::Collision {
            if min_distance.recalculation_result.get() == MinDistanceRecalculationResult::Success {
                return;
            }
            min_distance.exact_min_distance_went_invalid(self);
            return;
        }

        let mut uncertainty: f32;

        if min_distance.recalculation_result.get() == MinDistanceRecalculationResult::Success {
            if min_distance.length.get() > 0.0f32 {
                if min_distance.is_in_phantom_set.get() {
                    Self::min_distance_left_phantom(min_distance);
                }
                return;
            }
            uncertainty = -min_distance.length.get();
        } else {
            uncertainty = min_distance.sum_extra_radius.get();
        }

        let first_object = min_distance.get_synapse(0).linked_object();
        let second_object = min_distance.get_synapse(1).linked_object();

        let first_phantom = first_object.controller_phantom.get();
        let second_phantom = second_object.controller_phantom.get();
        if first_phantom.is_some() && second_phantom.is_some() {
            return;
        }

        let phantom = first_phantom
            .or(second_phantom)
            .unwrap_or_else(|| panic!("Neither object is a phantom."));
        uncertainty += PhantomController::EXIT_POLICY_EXTRA_RADIUS;
        let full_collision = phantom.full_collision.get();

        if !min_distance.is_recursive() {
            if !min_distance.is_in_phantom_set.get() {
                Self::min_distance_entered_phantom(min_distance);
                self.remove_exact_min_distance(min_distance);
                Self::insert_lazy_hull_min_distance(min_distance, uncertainty);
            }
        } else if full_collision {
            min_distance.exact_min_distance_went_invalid(self);
        } else if !min_distance.is_in_phantom_set.get() {
            Self::min_distance_entered_phantom(min_distance);
            self.remove_exact_min_distance(min_distance);
            Self::insert_lazy_hull_min_distance(min_distance, uncertainty);
        }
    }
}
