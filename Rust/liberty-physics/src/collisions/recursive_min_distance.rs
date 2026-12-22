use std::cell::{Cell, RefCell};
use std::rc::Rc;

use crate::collisions::{
    Collision, CompactLedge, ICollisionDelegator, MinDistance, MinDistanceFunction,
    MinDistanceManager, MinDistanceRecalculationResult, MinDistanceSettings, MinDistanceStatus,
    ObjectLedges, RealSynapse, RecursiveMinDistanceType, SynapsePolygonStatus,
};
use crate::simulation::{HullListener, PhysicsEnvironment};
use crate::utility::IndexedVectorList;

pub type RecursiveMinDistance = MinDistance;

pub struct RecursiveMinDistanceState {
    pub recursive_status: Cell<RecursiveMinDistanceType>,
    pub child_min_distances: RefCell<IndexedVectorList<Rc<dyn Collision>>>,
    pub spawned_min_distance_count: Cell<i32>,
}

impl MinDistance {
    fn recursive_state(&self) -> &RecursiveMinDistanceState {
        self.recursive
            .as_ref()
            .expect("The min distance is not recursive.")
    }

    pub fn recursive_min_distance_rescue_push(&self) {}

    pub fn recursive_do_impact(&self) {
        let environment = self.environment();

        let first_synapse = self.get_synapse(0);
        let second_synapse = self.get_synapse(1);

        if self.get_spawned_min_distance_count()
            > MinDistanceSettings::instance()
                .max_spawned_min_distance_count
                .get()
            || !self.find_recursive_synapse(&first_synapse, &second_synapse)
        {
            self.base_do_impact();
            return;
        }
        let manager = environment.min_distance_manager.get();
        manager.remove_exact_min_distance(&self.rc());

        let mut first_range = 0.0f32;
        let mut second_range = 0.0f32;
        environment
            .range_manager
            .get()
            .get_collision_range_between_objects(
                &first_synapse.linked_object(),
                &second_synapse.linked_object(),
                &mut first_range,
                &mut second_range,
            );
        MinDistanceManager::insert_lazy_hull_min_distance(&self.rc(), first_range + second_range);
        self.status.set(MinDistanceStatus::HullRecursive);
        self.recheck_recursive_children(first_range + second_range);
    }

    fn find_recursive_synapse(
        &self,
        first_synapse: &Rc<RealSynapse>,
        second_synapse: &Rc<RealSynapse>,
    ) -> bool {
        let state = self.recursive_state();
        match first_synapse.status.get() {
            SynapsePolygonStatus::Ball | SynapsePolygonStatus::Point => {
                match second_synapse.status.get() {
                    SynapsePolygonStatus::Ball | SynapsePolygonStatus::Point => false,
                    SynapsePolygonStatus::Edge => {
                        if !second_synapse.edge().is_virtual() {
                            return false;
                        }
                        state
                            .recursive_status
                            .set(RecursiveMinDistanceType::SecondSynapseRecursive);
                        true
                    }
                    SynapsePolygonStatus::Triangle => {
                        if !second_synapse.edge().triangle().is_virtual() {
                            return false;
                        }
                        state
                            .recursive_status
                            .set(RecursiveMinDistanceType::SecondSynapseRecursive);
                        true
                    }
                    _ => unreachable!(),
                }
            }

            SynapsePolygonStatus::Edge => match second_synapse.status.get() {
                SynapsePolygonStatus::Ball | SynapsePolygonStatus::Point => {
                    if !first_synapse.edge().triangle().is_virtual() {
                        return false;
                    }
                    state
                        .recursive_status
                        .set(RecursiveMinDistanceType::FirstSynapseRecursive);
                    true
                }
                SynapsePolygonStatus::Edge => {
                    if !second_synapse.edge().is_virtual() {
                        if !first_synapse.edge().is_virtual() {
                            return false;
                        }
                        state
                            .recursive_status
                            .set(RecursiveMinDistanceType::FirstSynapseRecursive);
                        return true;
                    }
                    if !first_synapse.edge().is_virtual() {
                        state
                            .recursive_status
                            .set(RecursiveMinDistanceType::SecondSynapseRecursive);
                        return true;
                    }
                    let first_ledge = first_synapse.edge().triangle().compact_ledge();
                    let second_ledge = second_synapse.edge().triangle().compact_ledge();

                    let first_node = first_ledge.ledge_tree_node();
                    let second_node = second_ledge.ledge_tree_node();
                    if first_node.radius > second_node.radius {
                        state
                            .recursive_status
                            .set(RecursiveMinDistanceType::FirstSynapseRecursive);
                    } else {
                        state
                            .recursive_status
                            .set(RecursiveMinDistanceType::SecondSynapseRecursive);
                    }
                    true
                }
                _ => unreachable!(),
            },
            SynapsePolygonStatus::Triangle => {
                if !first_synapse.edge().triangle().is_virtual() {
                    return false;
                }
                state
                    .recursive_status
                    .set(RecursiveMinDistanceType::FirstSynapseRecursive);
                true
            }
            _ => unreachable!(),
        }
    }

    pub fn exact_phantom_min_distance_went_invalid(&self) {
        let first_synapse = self.get_synapse(0);
        let second_synapse = self.get_synapse(1);

        if self.get_spawned_min_distance_count()
            > MinDistanceSettings::instance()
                .max_spawned_min_distance_count
                .get()
        {
            return;
        }

        let first_ledge = first_synapse.edge().compact_ledge();
        let second_ledge = second_synapse.edge().compact_ledge();

        let state = self.recursive_state();
        if first_ledge.is_terminal() {
            state
                .recursive_status
                .set(RecursiveMinDistanceType::SecondSynapseRecursive);
        } else if second_ledge.is_terminal() {
            state
                .recursive_status
                .set(RecursiveMinDistanceType::FirstSynapseRecursive);
        } else {
            let first_node = first_ledge.ledge_tree_node();
            let second_node = second_ledge.ledge_tree_node();
            if first_node.radius > second_node.radius {
                state
                    .recursive_status
                    .set(RecursiveMinDistanceType::FirstSynapseRecursive);
            } else {
                state
                    .recursive_status
                    .set(RecursiveMinDistanceType::SecondSynapseRecursive);
            }
        }

        let mut first_range = 0.0f32;
        let mut second_range = 0.0f32;
        let environment = first_synapse.linked_object().environment.get();
        environment
            .range_manager
            .get()
            .get_collision_range_between_objects(
                &first_synapse.linked_object(),
                &second_synapse.linked_object(),
                &mut first_range,
                &mut second_range,
            );

        self.status.set(MinDistanceStatus::HullRecursive);

        self.recheck_recursive_children(first_range + second_range);
    }

    pub fn recursive_exact_min_distance_went_invalid(&self, manager: &MinDistanceManager) {
        let first_synapse = self.get_synapse(0);
        let second_synapse = self.get_synapse(1);

        if self.get_spawned_min_distance_count()
            > MinDistanceSettings::instance()
                .max_spawned_min_distance_count
                .get()
        {
            manager.remove_exact_min_distance(&self.rc());
            manager.insert_invalid_min_distance(&self.rc());
            return;
        }

        let first_ledge = first_synapse.edge().compact_ledge();
        let second_ledge = second_synapse.edge().compact_ledge();

        let state = self.recursive_state();
        if first_ledge.is_terminal() {
            state
                .recursive_status
                .set(RecursiveMinDistanceType::SecondSynapseRecursive);
        } else if second_ledge.is_terminal() {
            state
                .recursive_status
                .set(RecursiveMinDistanceType::FirstSynapseRecursive);
        } else {
            let first_node = first_ledge.ledge_tree_node();
            let second_node = second_ledge.ledge_tree_node();
            if first_node.radius > second_node.radius {
                state
                    .recursive_status
                    .set(RecursiveMinDistanceType::FirstSynapseRecursive);
            } else {
                state
                    .recursive_status
                    .set(RecursiveMinDistanceType::SecondSynapseRecursive);
            }
        }
        manager.remove_exact_min_distance(&self.rc());

        let mut first_range = 0.0f32;
        let mut second_range = 0.0f32;
        let environment = first_synapse.linked_object().environment.get();
        environment
            .range_manager
            .get()
            .get_collision_range_between_objects(
                &first_synapse.linked_object(),
                &second_synapse.linked_object(),
                &mut first_range,
                &mut second_range,
            );
        MinDistanceManager::insert_lazy_hull_min_distance(&self.rc(), first_range + second_range);

        self.status.set(MinDistanceStatus::HullRecursive);

        self.recheck_recursive_children(first_range + second_range);
    }

    fn delete_all_children(&self) {
        let state = self.recursive_state();
        let child_count = state.child_min_distances.borrow().count();
        let mut child_index = state.child_min_distances.borrow().count() - 1;
        while child_index >= 0 {
            let child = state.child_min_distances.borrow().get(child_index);
            child.delete();
            child_index -= 1;
        }
        self.change_spawned_min_distance_count(-child_count);
        state.child_min_distances.borrow_mut().clear();
    }

    pub fn new_recursive(
        environment: &Rc<PhysicsEnvironment>,
        delegator: Rc<dyn ICollisionDelegator>,
    ) -> Rc<MinDistance> {
        let state = RecursiveMinDistanceState {
            recursive_status: Cell::new(RecursiveMinDistanceType::Normal),
            child_min_distances: RefCell::new(IndexedVectorList::new(0)),
            spawned_min_distance_count: Cell::new(0),
        };
        MinDistance::new_with_state(environment, delegator, Some(state))
    }

    pub fn recursive_delete(&self) {
        self.delete_all_children();
        self.base_delete();
    }

    fn recheck_recursive_children(&self, scan_radius: f32) {
        let first_object = self.get_synapse(0).linked_object();
        let second_object = self.get_synapse(1).linked_object();

        if self.get_spawned_min_distance_count()
            > MinDistanceSettings::instance()
                .max_spawned_min_distance_count
                .get()
        {
            return;
        }

        let state = self.recursive_state();
        let recursive_status = state.recursive_status.get() as i32;
        let mut single_ledges: [Option<Rc<CompactLedge>>; 2] = [None, None];
        let mut root_ledges: [Option<Rc<CompactLedge>>; 2] = [None, None];
        single_ledges[(1 - recursive_status) as usize] = Some(
            self.get_synapse(1 - recursive_status)
                .edge()
                .triangle()
                .compact_ledge(),
        );
        root_ledges[recursive_status as usize] = Some(
            self.get_synapse(recursive_status)
                .edge()
                .triangle()
                .compact_ledge(),
        );

        let mut spawned_count = state.child_min_distances.borrow().count();
        let delegator: Rc<dyn ICollisionDelegator> = self.rc();
        MinDistanceManager::create_exact_min_distances(
            ObjectLedges {
                object: &first_object,
                single_ledge: single_ledges[0].as_ref(),
                root_ledge: root_ledges[0].as_ref(),
            },
            ObjectLedges {
                object: &second_object,
                single_ledge: single_ledges[1].as_ref(),
                root_ledge: root_ledges[1].as_ref(),
            },
            scan_radius,
            &state.child_min_distances,
            &delegator,
        );
        spawned_count = state.child_min_distances.borrow().count() - spawned_count;
        self.change_spawned_min_distance_count(spawned_count);
    }

    fn invalid_min_distance_went_exact(&self) {
        self.delete_all_children();

        let first_object = self.get_synapse(0).linked_object();

        let environment = first_object.environment.get();

        let manager = environment.min_distance_manager.get();

        manager.remove_hull_min_distance(&self.rc());
        manager.insert_exact_min_distance(&self.rc());

        self.function.set(MinDistanceFunction::Collision);
    }

    pub fn recursive_hull_limit_exceeded_event(&self) {
        self.recalculate_invalid_min_distance();
        if self.recalculation_result.get() == MinDistanceRecalculationResult::Success
            && self.length.get() > MinDistanceSettings::instance().friction_distance.get()
        {
            self.invalid_min_distance_went_exact();
            return;
        }

        let first_object = self.get_synapse(0).linked_object();
        let second_object = self.get_synapse(1).linked_object();
        let mut first_range = 0.0f32;
        let mut second_range = 0.0f32;
        let environment = first_object.environment.get();
        environment
            .range_manager
            .get()
            .get_collision_range_between_objects(
                &first_object,
                &second_object,
                &mut first_range,
                &mut second_range,
            );

        self.recheck_recursive_children(first_range + second_range);

        let current_time = environment.current_time.get();
        let first_listener: Rc<dyn HullListener> = self.get_synapse(0);
        first_object
            .hull_manager
            .update_synapse(first_listener, current_time, first_range);
        let second_listener: Rc<dyn HullListener> = self.get_synapse(1);
        second_object
            .hull_manager
            .update_synapse(second_listener, current_time, second_range);
    }
}

impl ICollisionDelegator for MinDistance {
    fn collision_is_going_to_be_deleted_event(&self, collision: &Rc<dyn Collision>) {
        self.recursive_state()
            .child_min_distances
            .borrow_mut()
            .remove_and_allow_resort(collision);
    }

    fn change_spawned_min_distance_count(&self, change: i32) {
        let state = self.recursive_state();
        state
            .spawned_min_distance_count
            .set(state.spawned_min_distance_count.get() + change);
        self.collision
            .delegator
            .change_spawned_min_distance_count(change);
    }

    fn get_spawned_min_distance_count(&self) -> i32 {
        if self.collision.delegator.get_spawned_min_distance_count() > 0 {
            self.collision.delegator.get_spawned_min_distance_count()
        } else {
            self.recursive_state().spawned_min_distance_count.get()
        }
    }

    fn as_collision(&self) -> Option<Rc<dyn Collision>> {
        Some(self.rc())
    }
}
