use crate::common::FormattedText;
use crate::server::ObjectiveState;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionObjectiveText {
    pub this: Weak<Self>,
    pub text: Rc<FormattedText>,
    pub state: Cell<ObjectiveState>,
}

impl MissionObjectiveText {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            text: FormattedText::new(),
            state: Cell::new(ObjectiveState::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.text.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
}
