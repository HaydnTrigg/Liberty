use crate::content::encounters::BattleEncounterDescription;
use crate::content::encounters::EncounterDescription;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EncounterDescriptionReference {
    pub this: Weak<Self>,
    description: RefCell<Option<Rc<dyn EncounterDescription>>>,
}

impl EncounterDescriptionReference {
    pub fn new(description: Rc<dyn EncounterDescription>) -> Rc<Self> {
        description.add_reference();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            description: RefCell::new(Some(description)),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        let description = self.description.borrow().clone();
        if let Some(description) = description {
            description.release();
            *self.description.borrow_mut() = None;
        }
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn description(&self) -> Rc<dyn EncounterDescription> {
        self.description
            .borrow()
            .clone()
            .expect("The reference holds no encounter description.")
    }
    pub fn as_battle(&self) -> Rc<BattleEncounterDescription> {
        (self.description() as Rc<dyn Any>)
            .downcast::<BattleEncounterDescription>()
            .unwrap_or_else(|_| panic!("Specified cast is not valid."))
    }
}
