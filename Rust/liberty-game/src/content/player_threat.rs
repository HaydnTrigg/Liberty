use crate::content::ControlledObject;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PlayerThreat {
    pub this: Weak<Self>,
    pub npc: Option<Rc<dyn ControlledObject>>,
    pub time_unseen: Cell<f32>,
}

impl PlayerThreat {
    pub fn new(npc: Rc<dyn ControlledObject>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            npc: Some(npc),
            time_unseen: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
