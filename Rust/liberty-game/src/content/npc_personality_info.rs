use crate::common::CommReferrableState;
use crate::common::ICommReferrable;
use crate::common::ReputationGroupId;
use crate::content::NpcObjectInfo;
use crate::content::NpcObjectInfoBase;
use crate::server::ShipAiPersonality;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcPersonalityInfo {
    pub this: Weak<Self>,
    pub base: NpcObjectInfoBase,
    pub state_graph: Cell<i32>,
    pub personality: Rc<ShipAiPersonality>,
    pub has_personality: Cell<bool>,
    pub reputation_group: Cell<ReputationGroupId>,
    pub comm_referrable_state: Rc<CommReferrableState>,
}

impl NpcPersonalityInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcObjectInfoBase::new(),
            state_graph: Cell::new(-1),
            personality: ShipAiPersonality::new(),
            has_personality: Cell::new(false),
            reputation_group: Cell::new(ReputationGroupId::none()),
            comm_referrable_state: CommReferrableState::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl NpcObjectInfo for NpcPersonalityInfo {
    fn npc_object_info_base(&self) -> &NpcObjectInfoBase {
        &self.base
    }
    fn npc_object_info_rc(&self) -> Rc<dyn NpcObjectInfo> {
        self.rc()
    }
}

impl ICommReferrable for NpcPersonalityInfo {
    fn comm_referrable_state(&self) -> Rc<CommReferrableState> {
        self.comm_referrable_state.clone()
    }
}
