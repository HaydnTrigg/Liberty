use std::cell::{Cell, RefCell};
use std::rc::Rc;

use liberty_platform::FloatConversion;

use crate::simulation::*;
use crate::utility::*;

pub struct HullManager {
    pub last_update_time: Cell<PhysicsTime>,
    pub gradient: Cell<f32>,
    pub center_gradient: Cell<f32>,
    pub hull_value_at_last_update: Cell<f32>,
    pub hull_center_value_at_last_update: Cell<f32>,
    pub hull_value_next_psi: Cell<f32>,
    pub time_of_next_reset: Cell<i32>,
    pub sorted_synapses: RefCell<MinList<Rc<dyn HullListener>>>,
}

impl HullManager {
    pub const MAX_TIME_WITHOUT_RESET: f32 = 10.0;
    pub const GRADIENT_FACTOR: f32 = 1.00001;

    pub fn are_events_in_hull(&self) -> bool {
        self.sorted_synapses.borrow().find_min_value() - self.hull_value_next_psi.get() < 0.0
    }

    pub fn check_hull_synapses(&self) {
        let mut remaining_events = 100;
        loop {
            let excess_value =
                self.sorted_synapses.borrow().find_min_value() - self.hull_value_next_psi.get();
            if excess_value >= 0.0 || excess_value.is_nan() {
                break;
            }
            let listener = self.sorted_synapses.borrow().find_min_element();
            listener.hull_limit_exceeded_event(excess_value);
            let events_before = remaining_events;
            remaining_events -= 1;
            if events_before < 0 {
                break;
            }
        }
    }

    pub fn increase_hull(
        &self,
        current_time: PhysicsTime,
        delta_time: f32,
        gradient: f32,
        center_gradient: f32,
    ) {
        let elapsed_time = current_time - self.last_update_time.get();
        self.hull_value_at_last_update
            .set(self.hull_value_at_last_update.get() + self.gradient.get() * elapsed_time);
        self.hull_center_value_at_last_update.set(
            self.hull_center_value_at_last_update.get() + self.center_gradient.get() * elapsed_time,
        );
        self.last_update_time.set(current_time);
        self.gradient.set(gradient * HullManager::GRADIENT_FACTOR);
        self.center_gradient.set(center_gradient);

        let delta = delta_time * self.gradient.get();
        self.hull_value_next_psi
            .set(self.hull_value_at_last_update.get() + delta);
    }

    pub fn check_for_reset(&self) {
        if self.last_update_time.get().seconds() > self.time_of_next_reset.get() as f32 {
            self.reset_times();
            self.time_of_next_reset.set(FloatConversion::float_to_int(
                self.last_update_time.get().seconds() + HullManager::MAX_TIME_WITHOUT_RESET,
            ));
        }
    }

    pub fn insert_synapse(
        &self,
        synapse: Rc<dyn HullListener>,
        current_time: PhysicsTime,
        delta_valid_hull_time: f32,
    ) -> f32 {
        let time_since_last_update = current_time - self.last_update_time.get();
        let hull_value =
            self.hull_value_at_last_update.get() + self.gradient.get() * time_since_last_update;
        let min_list_index = self
            .sorted_synapses
            .borrow_mut()
            .add(synapse.clone(), hull_value + delta_valid_hull_time);
        synapse.set_min_list_index(min_list_index);
        (self.hull_value_at_last_update.get() - self.hull_center_value_at_last_update.get())
            + (self.gradient.get() - self.center_gradient.get()) * time_since_last_update
    }

    pub fn insert_lazy_synapse(
        &self,
        synapse: Rc<dyn HullListener>,
        delta_valid_hull_time: f32,
    ) -> f32 {
        let hull_value = self.hull_value_next_psi.get();
        let min_list_index = self
            .sorted_synapses
            .borrow_mut()
            .add(synapse.clone(), hull_value + delta_valid_hull_time);
        synapse.set_min_list_index(min_list_index);
        self.hull_center_value_at_last_update.get()
    }

    pub fn remove_synapse(&self, synapse: &dyn HullListener) {
        let min_list_index = synapse.min_list_index();
        self.sorted_synapses
            .borrow_mut()
            .remove_element(min_list_index);
    }

    pub fn update_synapse(
        &self,
        synapse: Rc<dyn HullListener>,
        current_time: PhysicsTime,
        delta_valid_hull_time: f32,
    ) {
        let old_min_list_index = synapse.min_list_index();
        self.sorted_synapses
            .borrow_mut()
            .remove_element(old_min_list_index);
        let time_since_last_update = current_time - self.last_update_time.get();
        let hull_value =
            self.hull_value_at_last_update.get() + self.gradient.get() * time_since_last_update;
        let min_list_index = self
            .sorted_synapses
            .borrow_mut()
            .add(synapse.clone(), hull_value + delta_valid_hull_time);
        synapse.set_min_list_index(min_list_index);
    }

    pub fn get_angular_hull_time(&self, current_time: PhysicsTime) -> f32 {
        (current_time - self.last_update_time.get())
            * (self.gradient.get() - self.center_gradient.get())
            + (self.hull_value_at_last_update.get() - self.hull_center_value_at_last_update.get())
    }

    pub fn initialize_hull_for_simulation(&self) {}

    pub fn exit_hull_for_simulation(&self, current_time: PhysicsTime) {
        self.hull_value_at_last_update.set(
            self.hull_value_at_last_update.get()
                + self.gradient.get() * (current_time - self.last_update_time.get()),
        );
        self.hull_center_value_at_last_update.set(
            self.hull_center_value_at_last_update.get()
                + self.center_gradient.get() * (current_time - self.last_update_time.get()),
        );
        self.gradient.set(0.0);
        self.center_gradient.set(0.0);
        self.reset_times();
    }

    pub fn jump_add_hull(&self, delta_hull_value: f32, delta_center_value: f32) {
        let hull_value_next_psi = self.hull_value_next_psi.get() + delta_hull_value;
        self.hull_value_next_psi.set(hull_value_next_psi);
        self.hull_value_at_last_update.set(hull_value_next_psi);
        self.hull_center_value_at_last_update
            .set(self.hull_center_value_at_last_update.get() + delta_center_value);
        self.gradient.set(0.0);
        self.center_gradient.set(0.0);
    }

    pub fn delete_hull_manager(&self) {
        while self.sorted_synapses.borrow().has_elements() {
            let listener = self.sorted_synapses.borrow().find_min_element();
            listener.hull_manager_is_going_to_be_deleted_event();
        }
    }

    fn reset_times(&self) {
        let value_shift = -self.hull_value_at_last_update.get();
        let center_value_shift = -self.hull_center_value_at_last_update.get();
        let mut listener_enumerator = MinListEnumerator::new(&*self.sorted_synapses.borrow());

        while listener_enumerator.has_next_element() {
            let listener = {
                let mut sorted_synapses = self.sorted_synapses.borrow_mut();
                let list_element =
                    listener_enumerator.get_next_element_header(&mut sorted_synapses);
                let listener = list_element
                    .element
                    .clone()
                    .expect("Object reference not set to an instance of an object.");
                list_element.value += value_shift;
                listener
            };
            listener.hull_manager_is_reset(value_shift, center_value_shift);
        }
        self.sorted_synapses.borrow_mut().min_value += value_shift;
        self.hull_value_at_last_update.set(0.0);
        self.hull_center_value_at_last_update.set(0.0);
        self.hull_value_next_psi
            .set(self.hull_value_next_psi.get() + value_shift);
    }
}
