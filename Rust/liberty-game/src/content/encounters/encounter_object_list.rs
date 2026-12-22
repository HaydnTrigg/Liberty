use crate::common::ObjectId;
use crate::content::encounters::EncounterObject;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EncounterObjectList {
    pub this: Weak<Self>,
    pub base: RefCell<Vec<Rc<dyn EncounterObject>>>,
}

impl EncounterObjectList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete_all(&self) {
        let objects = self.base.borrow().clone();
        for encounter_object in objects {
            encounter_object.delete();
        }
    }
    pub fn find(&self, object_id: ObjectId) -> Option<Rc<dyn EncounterObject>> {
        if object_id == ObjectId::none() {
            return None;
        }
        for encounter_object in self.base.borrow().iter() {
            if encounter_object.encounter_object_base().object.get() == object_id {
                return Some(encounter_object.clone());
            }
        }
        None
    }
    pub fn require(&self, object_id: ObjectId) -> Rc<dyn EncounterObject> {
        self.find(object_id)
            .unwrap_or_else(|| panic!("The encounter has no object {}.", object_id.value))
    }
}
