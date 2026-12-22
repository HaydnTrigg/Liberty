use crate::common::Reputation;
use crate::common::ReputationGroupCallback;
use crate::common::ReputationGroupCallbackBase;
use crate::common::ReputationGroupId;
use crate::common::ReputationRelation;
use crate::server::CharacterData;
use std::rc::Rc;
use std::rc::Weak;

pub struct CharacterRelationCopier {
    pub this: Weak<Self>,
    pub base: ReputationGroupCallbackBase,
    pub character: Rc<CharacterData>,
    pub affiliation: ReputationGroupId,
}

impl CharacterRelationCopier {
    pub fn new(target: Rc<CharacterData>, group: ReputationGroupId) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ReputationGroupCallbackBase::new(),
            character: target,
            affiliation: group,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ReputationGroupCallback for CharacterRelationCopier {
    fn reputation_group_callback_base(&self) -> &ReputationGroupCallbackBase {
        &self.base
    }
    fn reputation_group_callback_rc(&self) -> Rc<dyn ReputationGroupCallback> {
        self.rc()
    }
    fn process(&self, group: ReputationGroupId) -> bool {
        let mut relation = ReputationRelation {
            group,
            feelings: 0.0,
        };
        Reputation::get_feelings_towards(group, self.affiliation, &mut relation.feelings);
        if relation.feelings >= 1.0 {
            relation.feelings = 0.95;
        }
        self.character.relations.borrow_mut().push(relation);
        true
    }
}
