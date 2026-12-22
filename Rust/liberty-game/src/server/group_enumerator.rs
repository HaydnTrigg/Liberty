use crate::common::ReputationGroupCallback;
use crate::common::ReputationGroupCallbackBase;
use crate::common::ReputationGroupId;
use crate::server::ReputationsEnumerator;
use std::rc::Rc;
use std::rc::Weak;

pub struct GroupEnumerator {
    pub this: Weak<Self>,
    pub base: ReputationGroupCallbackBase,
    pub enumerator: Rc<dyn ReputationsEnumerator>,
}

impl GroupEnumerator {
    pub fn new(target: Rc<dyn ReputationsEnumerator>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ReputationGroupCallbackBase::new(),
            enumerator: target,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ReputationGroupCallback for GroupEnumerator {
    fn reputation_group_callback_base(&self) -> &ReputationGroupCallbackBase {
        &self.base
    }
    fn reputation_group_callback_rc(&self) -> Rc<dyn ReputationGroupCallback> {
        self.rc()
    }
    fn process(&self, group: ReputationGroupId) -> bool {
        self.enumerator.process(group)
    }
}
