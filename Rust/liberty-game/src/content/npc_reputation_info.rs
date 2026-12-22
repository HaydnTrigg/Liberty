use crate::common::FormattedText;
use crate::common::Gender;
use crate::common::ReputationGroupId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcReputationInfo {
    pub this: Weak<Self>,
    pub name: Rc<FormattedText>,
    pub call_sign: Rc<FormattedText>,
    pub gender: Cell<Gender>,
    pub affiliation: Cell<ReputationGroupId>,
}

impl NpcReputationInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: FormattedText::new(),
            call_sign: FormattedText::new(),
            gender: Cell::new(Gender::default()),
            affiliation: Cell::new(ReputationGroupId::none()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {}
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn copy_from(&self, other: &Rc<NpcReputationInfo>) {
        self.name.copy_from(&other.name);
        self.call_sign.copy_from(&other.call_sign);
        self.gender.set(other.gender.get());
        self.affiliation.set(other.affiliation.get());
    }
}
