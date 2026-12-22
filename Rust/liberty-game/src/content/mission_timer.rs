use crate::content::mission_scripts::TriggerAction;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionTimer {
    pub this: Weak<Self>,
    pub time_left: Cell<f32>,
    pub action: RefCell<Option<Rc<dyn TriggerAction>>>,
}

impl MissionTimer {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            time_left: Cell::new(Default::default()),
            action: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
