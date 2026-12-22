use std::cell::Cell;
use std::rc::{Rc, Weak};

use crate::simulation::*;
use crate::utility::*;

pub struct PsiTimeEvent {
    this: Weak<PsiTimeEvent>,
    pub min_list_index: Cell<i32>,
}

impl PsiTimeEvent {
    pub fn new() -> Rc<PsiTimeEvent> {
        Rc::new_cyclic(|this| PsiTimeEvent {
            this: this.clone(),
            min_list_index: Cell::new(0),
        })
    }

    pub fn rc(&self) -> Rc<PsiTimeEvent> {
        self.this.upgrade().unwrap()
    }
}

impl TimeEvent for PsiTimeEvent {
    fn min_list_index(&self) -> i32 {
        self.min_list_index.get()
    }

    fn set_min_list_index(&self, index: i32) {
        self.min_list_index.set(index);
    }

    fn simulate_time_event(&self, environment: &Rc<PhysicsEnvironment>) {
        let time_manager = environment.time_manager.clone();
        let delta_psi_time = environment.delta_psi_time();
        environment
            .time_of_last_psi
            .set(environment.current_time.get());
        environment
            .time_of_next_psi
            .set(environment.time_of_last_psi.get() + delta_psi_time);
        let event_time = environment.time_of_last_psi.get().time();
        {
            let mut events_by_time = time_manager.events_by_time.borrow_mut();
            let mut enumerator = MinListEnumerator::new(&*events_by_time);
            while enumerator.has_next_element() {
                let list_element = enumerator.get_next_element_header(&mut events_by_time);
                list_element.value -= event_time;
            }
            events_by_time.min_value -= event_time;
        }
        time_manager
            .base_time
            .set(environment.time_of_last_psi.get());
        environment.simulate_psi();
        time_manager.insert_event(self.rc(), environment.time_of_next_psi.get());
    }
}
