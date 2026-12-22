use std::any::Any;
use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use crate::collisions::*;
use crate::simulation::*;
use crate::utility::*;
use crate::world::*;

pub struct PhantomController {
    this: Weak<PhantomController>,
    pub phantom_object: WeakLink<RealObject>,
    pub collision_state: OptLink<PhysicsCollisionState>,
    pub user: OptWeakLink<dyn IPhysicsPhantomUser>,
    pub intruding_min_distances: RefCell<SerialSet<Rc<MinDistance>>>,
    intruder_min_distance_counts: RefCell<Option<ValueHashStore<Rc<RealObject>, i32>>>,
    pub full_collision: Cell<bool>,
}

impl PhantomController {
    pub const EXIT_POLICY_EXTRA_RADIUS: f32 = 0.5;

    pub fn new(
        real_object: &Rc<RealObject>,
        manage_intruding_objects: bool,
        full_collision: bool,
    ) -> Rc<PhantomController> {
        let phantom_controller = Rc::new_cyclic(|this| PhantomController {
            this: this.clone(),
            phantom_object: WeakLink::new(real_object),
            collision_state: OptLink::none(),
            user: OptWeakLink::none(),
            intruding_min_distances: RefCell::new(SerialSet::new(16)),
            intruder_min_distance_counts: RefCell::new(if manage_intruding_objects {
                Some(ValueHashStore::new(16))
            } else {
                None
            }),
            full_collision: Cell::new(false),
        });

        let phantom_object = phantom_controller.phantom_object.get();
        if phantom_object.flags.get().object_movement_state == MovementType::Static {
            let mut flags = phantom_object.flags.get();
            flags.object_movement_state = MovementType::StaticPhantom;
            phantom_object.flags.set(flags);
            phantom_object
                .environment
                .get()
                .min_distance_manager
                .get()
                .recheck_octree_element(&phantom_object);
        }

        phantom_controller.full_collision.set(full_collision);

        let mut synapse = phantom_object.invalid_synapses.get();
        while let Some(current_synapse) = synapse {
            let min_distance = current_synapse.get_min_distance();
            min_distance.function.set(MinDistanceFunction::Phantom);

            phantom_controller.min_distance_entered_volume(&min_distance);
            min_distance.is_in_phantom_set.set(true);
            synapse = current_synapse.get_next();
        }

        let mut synapse = phantom_object.exact_synapses.get();
        while let Some(current_synapse) = synapse {
            let min_distance = current_synapse.get_min_distance();
            min_distance.function.set(MinDistanceFunction::Phantom);

            if min_distance.length.get() < 0.0 {
                phantom_controller.min_distance_entered_volume(&min_distance);
                min_distance.is_in_phantom_set.set(true);
            } else {
                min_distance.is_in_phantom_set.set(false);
            }
            synapse = current_synapse.get_next();
        }

        let hull_manager = &phantom_object.hull_manager;
        let sorted_synapses = &hull_manager.sorted_synapses;

        let mut listener_enumerator = MinListEnumerator::new(&*sorted_synapses.borrow());
        loop {
            let listener = listener_enumerator.get_next_element(&sorted_synapses.borrow());
            let Some(listener) = listener else {
                break;
            };
            if listener.get_hull_element_type() != HullElementType::Polygon {
                continue;
            }
            let listener: Rc<dyn Any> = listener;
            let synapse = listener
                .downcast::<RealSynapse>()
                .unwrap_or_else(|_| panic!("Unable to cast object to type 'RealSynapse'."));

            let min_distance = synapse.get_min_distance();
            if min_distance.function.get() == MinDistanceFunction::Collision {
                min_distance.function.set(MinDistanceFunction::Phantom);
            }
        }

        phantom_controller
    }

    pub fn rc(&self) -> Rc<PhantomController> {
        self.this.upgrade().unwrap()
    }

    pub fn delete(&self) {
        self.phantom_object.get().controller_phantom.set(None);
        if let Some(intruder_min_distance_counts) =
            self.intruder_min_distance_counts.borrow_mut().as_mut()
        {
            intruder_min_distance_counts.delete();
        }
        *self.intruder_min_distance_counts.borrow_mut() = None;

        self.intruding_min_distances.borrow_mut().delete();
    }

    fn other_object(&self, min_distance: &MinDistance) -> Rc<RealObject> {
        if self
            .phantom_object
            .is(&min_distance.get_synapse(0).linked_object())
        {
            min_distance.get_synapse(1).linked_object()
        } else {
            min_distance.get_synapse(0).linked_object()
        }
    }

    pub fn min_distance_entered_volume(&self, min_distance: &Rc<MinDistance>) {
        self.intruding_min_distances
            .borrow_mut()
            .add_element(min_distance.clone());

        if self.intruder_min_distance_counts.borrow().is_some() {
            let other_object = self.other_object(min_distance);
            let min_distance_count = self
                .intruder_min_distance_counts
                .borrow()
                .as_ref()
                .unwrap()
                .find(&other_object);
            if min_distance_count != 0 {
                self.intruder_min_distance_counts
                    .borrow_mut()
                    .as_mut()
                    .unwrap()
                    .change_value(&other_object, min_distance_count + 1);
            } else {
                self.intruder_min_distance_counts
                    .borrow_mut()
                    .as_mut()
                    .unwrap()
                    .add(other_object.clone(), 1);
                if let Some(client_data) = other_object.client_data.get()
                    && let Some(user) = self.user.get()
                {
                    user.object_entered(&client_data);
                }
            }
        }

        if let Some(collision_state) = self.collision_state.get() {
            collision_state.min_distance_entered_volume(&self.rc(), min_distance);
        }
    }

    pub fn min_distance_left_volume(&self, min_distance: &Rc<MinDistance>) {
        self.intruding_min_distances
            .borrow_mut()
            .remove_element(min_distance);
        if self.intruder_min_distance_counts.borrow().is_some() {
            let other_object = self.other_object(min_distance);
            let min_distance_count = self
                .intruder_min_distance_counts
                .borrow()
                .as_ref()
                .unwrap()
                .find(&other_object);
            if min_distance_count > 1 {
                self.intruder_min_distance_counts
                    .borrow_mut()
                    .as_mut()
                    .unwrap()
                    .change_value(&other_object, min_distance_count - 1);
            } else {
                self.intruder_min_distance_counts
                    .borrow_mut()
                    .as_mut()
                    .unwrap()
                    .remove(&other_object);
                if let Some(client_data) = other_object.client_data.get()
                    && let Some(user) = self.user.get()
                {
                    user.object_left(&client_data);
                }
            }
        }

        if let Some(collision_state) = self.collision_state.get() {
            collision_state.min_distance_left_volume(&self.rc(), min_distance);
        }
    }
}
