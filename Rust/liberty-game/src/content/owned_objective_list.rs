use crate::content::missions::ObjectiveList;
use crate::content::missions::ObjectiveListBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct OwnedObjectiveList {
    pub this: Weak<Self>,
    pub base: ObjectiveListBase,
}

impl OwnedObjectiveList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ObjectiveListBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<OwnedObjectiveList> {
        let copy = OwnedObjectiveList::new();
        copy.copy_from_owned_objective_list(&self.rc());
        copy
    }
    pub fn copy_from_owned_objective_list(&self, other: &Rc<OwnedObjectiveList>) {
        let other: Rc<dyn ObjectiveList> = other.clone();
        self.copy_from(&other);
    }
}

impl ObjectiveList for OwnedObjectiveList {
    fn objective_list_base(&self) -> &ObjectiveListBase {
        &self.base
    }
    fn objective_list_rc(&self) -> Rc<dyn ObjectiveList> {
        self.rc()
    }
}
