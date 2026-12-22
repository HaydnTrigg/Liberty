use crate::server::messages::TimerExpiredMessage;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ControllerTimer {
    pub this: Weak<Self>,
    pub controller: Cell<u32>,
    pub expired: Rc<TimerExpiredMessage>,
    pub seconds_left: Cell<f32>,
}

impl ControllerTimer {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            controller: Cell::new(0),
            expired: TimerExpiredMessage::new(),
            seconds_left: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
