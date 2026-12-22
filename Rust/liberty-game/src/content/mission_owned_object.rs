use crate::content::ControlledObject;
use crate::content::missions::MissionFollowStage;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionOwnedObject {
    pub this: Weak<Self>,
    pub object: RefCell<Option<Rc<dyn ControlledObject>>>,
    pub follow_stage: Cell<MissionFollowStage>,
}

impl MissionOwnedObject {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object: RefCell::new(Default::default()),
            follow_stage: Cell::new(Default::default()),
        })
    }
    pub fn new_object(object: Rc<dyn ControlledObject>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object: RefCell::new(Some(object)),
            follow_stage: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_object(&self) -> Rc<dyn ControlledObject> {
        self.object
            .borrow()
            .clone()
            .expect("The record has no object.")
    }
}
