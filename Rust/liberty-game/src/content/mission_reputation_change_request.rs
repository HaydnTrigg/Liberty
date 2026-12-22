use crate::common::ReputationGroupId;
use crate::common::SystemId;
use crate::content::VectorSet;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionReputationChangeRequest {
    pub this: Weak<Self>,
    pub offered: Cell<bool>,
    pub pending: Cell<bool>,
    pub system: Cell<SystemId>,
    pub groups: Rc<VectorSet<ReputationGroupId>>,
}

impl MissionReputationChangeRequest {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            offered: Cell::new(false),
            pending: Cell::new(false),
            system: Cell::new(SystemId::default()),
            groups: VectorSet::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<MissionReputationChangeRequest>) {
        self.offered.set(other.offered.get());
        self.pending.set(other.pending.get());
        self.system.set(other.system.get());
        self.groups.base.borrow_mut().clear();
        if !Rc::ptr_eq(&self.groups, &other.groups) {
            let groups = other.groups.base.borrow().clone();
            self.groups.base.borrow_mut().extend(groups);
        }
    }
}
