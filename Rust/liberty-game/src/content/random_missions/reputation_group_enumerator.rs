use crate::common::ReputationGroupId;
use crate::content::VectorSet;
use crate::server::ReputationsEnumerator;
use crate::server::ReputationsEnumeratorBase;
use std::rc::Rc;
use std::rc::Weak;

pub struct ReputationGroupEnumerator {
    pub this: Weak<Self>,
    pub base: ReputationsEnumeratorBase,
    pub groups: Rc<VectorSet<ReputationGroupId>>,
}

impl ReputationGroupEnumerator {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ReputationsEnumeratorBase::new(),
            groups: VectorSet::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ReputationsEnumerator for ReputationGroupEnumerator {
    fn reputations_enumerator_base(&self) -> &ReputationsEnumeratorBase {
        &self.base
    }
    fn reputations_enumerator_rc(&self) -> Rc<dyn ReputationsEnumerator> {
        self.rc()
    }
    fn process(&self, group: ReputationGroupId) -> bool {
        self.groups.add_unique(&group);
        true
    }
}
