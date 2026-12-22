use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use crate::simulation::*;
use crate::utility::*;

pub struct TimeManager {
    this: Weak<TimeManager>,
    pub events_by_time: RefCell<MinList<Rc<dyn TimeEvent>>>,
    pub psi_event: Rc<PsiTimeEvent>,
    pub base_time: Cell<PhysicsTime>,
}

impl TimeManager {
    pub const MAX_DELTA_PSI_TIME: f32 = 1.0 / 10.0;
    pub const MIN_DELTA_PSI_TIME: f32 = 1.0 / 200.0;

    pub fn new() -> Rc<TimeManager> {
        let time_manager = Rc::new_cyclic(|this| TimeManager {
            this: this.clone(),
            events_by_time: RefCell::new(MinList::new(16)),
            psi_event: PsiTimeEvent::new(),
            base_time: Cell::new(PhysicsTime::default()),
        });

        time_manager.insert_event(time_manager.psi_event.clone(), PhysicsTime::new(0.0));
        time_manager
    }

    pub fn rc(&self) -> Rc<TimeManager> {
        self.this.upgrade().unwrap()
    }

    pub fn delete(&self) {
        while self.events_by_time.borrow().has_elements() {
            self.get_next_event();
        }
    }

    pub fn insert_event(&self, event: Rc<dyn TimeEvent>, time: PhysicsTime) {
        let event_time = time - self.base_time.get();
        let min_list_index = self
            .events_by_time
            .borrow_mut()
            .add(event.clone(), event_time) as i32;
        event.set_min_list_index(min_list_index);
    }

    pub fn remove_event(&self, event: &dyn TimeEvent) {
        let min_list_index = event.min_list_index() as u32;
        self.events_by_time
            .borrow_mut()
            .remove_element(min_list_index);
    }

    fn get_next_event(&self) -> Option<Rc<dyn TimeEvent>> {
        if self.events_by_time.borrow().has_elements() {
            let event = self.events_by_time.borrow().find_min_element();
            let min_list_index = event.min_list_index() as u32;
            self.events_by_time
                .borrow_mut()
                .remove_element(min_list_index);
            return Some(event);
        }
        None
    }

    pub fn simulate_variable_time_step(
        &self,
        environment: &Rc<PhysicsEnvironment>,
        delta_time: f32,
    ) {
        let delta_time = delta_time.clamp(
            TimeManager::MIN_DELTA_PSI_TIME,
            TimeManager::MAX_DELTA_PSI_TIME,
        );

        let mut psi_counter = 0;
        loop {
            let event_time = self.events_by_time.borrow().find_min_value();
            let event = self.events_by_time.borrow().find_min_element();

            self.set_environment_time(environment, self.base_time.get() + event_time);

            if same(&event, &self.psi_event) {
                psi_counter += 1;
                if psi_counter == 2 {
                    break;
                }
                environment.set_delta_psi_time(delta_time);
            }
            let min_list_index = event.min_list_index() as u32;
            self.events_by_time
                .borrow_mut()
                .remove_element(min_list_index);
            event.set_min_list_index(MinList::UNUSED);

            event.simulate_time_event(environment);
        }
    }

    pub fn set_environment_time(&self, environment: &PhysicsEnvironment, time: PhysicsTime) {
        environment.set_current_time(time);
    }
}
