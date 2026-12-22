use crate::common::ReputationGroupId;
use crate::content::ContentModule;
use crate::server::ReputationsEnumerator;
use crate::server::ReputationsEnumeratorBase;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GroupCollector {
    pub this: Weak<Self>,
    pub base: ReputationsEnumeratorBase,
}

impl GroupCollector {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ReputationsEnumeratorBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ReputationsEnumerator for GroupCollector {
    fn reputations_enumerator_base(&self) -> &ReputationsEnumeratorBase {
        &self.base
    }
    fn reputations_enumerator_rc(&self) -> Rc<dyn ReputationsEnumerator> {
        self.rc()
    }
    fn process(&self, group: ReputationGroupId) -> bool {
        ContentModule::current().faction_groups.add_unique(&group);
        true
    }
}
