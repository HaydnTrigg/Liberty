use crate::common::BaseId;
use crate::common::CommReferrableState;
use crate::common::ICommReferrable;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::ReputationGroupId;
use crate::common::ai::CombatState;
use crate::content::ControlledObject;
use crate::content::ControlledObjectBase;
use crate::content::IReferenceCounted;
use crate::content::NameLimits;
use crate::content::NpcObjectInfo;
use crate::content::NpcPersonalityInfo;
use crate::content::ObjectIds;
use crate::content::ReputationInstance;
use crate::content::ReputationInstanceBase;
use crate::content::bases::BaseInfo;
use crate::content::messages::CombatStateMessage;
use crate::content::personalities::Pilots;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::GameApi;
use crate::server::Reputations;
use crate::server::ShipAi;
use crate::server::ShipAiIContentCallback;
use crate::server::ShipAiOperation;
use crate::server::ShipAiPersonality;
use crate::server::ShipAiSetPersonalityParameters;
use crate::server::StateGraphs;
use crate::server::StateGraphsGraphType;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NpcPersonality {
    pub this: Weak<Self>,
    pub base: ControlledObjectBase,
    pub in_combat: Cell<bool>,
    pub state_graph: i32,
    pub personality: Rc<ShipAiPersonality>,
    pub has_personality: bool,
    pub comm_referrable_state: Rc<CommReferrableState>,
}

impl NpcPersonality {
    pub fn new(info: &Rc<NpcPersonalityInfo>) -> Rc<Self> {
        let object_info: Rc<dyn NpcObjectInfo> = info.clone();
        let personality = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ControlledObjectBase::new(&object_info),
            in_combat: Cell::new(false),
            state_graph: info.state_graph.get(),
            personality: ShipAiPersonality::new(),
            has_personality: info.has_personality.get(),
            comm_referrable_state: CommReferrableState::new(),
        });
        if personality.has_personality {
            personality.personality.copy_from(&info.personality);
        }

        personality
            .base
            .id
            .set(ObjectId::from_nickname(Some(&personality.base.nickname)));
        let prefix = info
            .comm_referrable_state
            .message_id_prefix
            .borrow()
            .clone();
        *personality
            .comm_referrable_state
            .message_id_prefix
            .borrow_mut() =
            NameLimits::cut(Some(&prefix), NameLimits::LONG_NAME).unwrap_or_default();

        if personality.base.id.get().is_valid()
            && info.reputation_group.get() != ReputationGroupId::none()
        {
            *personality.base.reputation.borrow_mut() =
                Some(NpcPersonalityNpcPersonalityReputation::new(
                    &personality.base.nickname,
                    info.reputation_group.get(),
                ));
        } else {
            *personality.base.reputation.borrow_mut() = None;
        }
        personality
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn read_value(ini: &mut IniReader, info: &Rc<NpcPersonalityInfo>) {
        if ini.is_value("nickname") {
            *info.base.nickname.borrow_mut() = ini.value();
        } else if ini.is_value("base") {
            if info.base.base_2.borrow().is_none() {
                let mut base = BaseId::none();
                GameApi::get_base_id(&mut base, Some(&ini.value()));
                *info.base.base_2.borrow_mut() = BaseInfo::find(base);
            }
        } else if ini.is_value("reputation") {
            let mut group = info.reputation_group.get();
            Reputations::get_reputation_group(&mut group, Some(&ini.value()));
            info.reputation_group.set(group);
        } else if info.read_comm_ini_data(ini) {
        } else if ini.is_value("pilot") {
            if Pilots::load_personality(NicknameId::create(Some(&ini.value())), &info.personality) {
                info.has_personality.set(true);
            }
        } else if ini.is_value("behavior") {
            info.state_graph.set(StateGraphs::get_state_graph(
                Some(&ini.value()),
                StateGraphsGraphType::Leader,
            ));
        }
    }
    pub fn delete_reputation(&self) {
        let reputation = self.base.reputation.borrow().clone();
        if let Some(reputation) = reputation {
            reputation.delete();
        }
        *self.base.reputation.borrow_mut() = None;
    }
    pub fn submit_state(&self, submit: bool) {
        if self.base.reputation.borrow().is_some() && submit && self.state_graph != -1 {
            let parameters = ShipAiSetPersonalityParameters::new();
            parameters.state_graph.set(self.state_graph);
            *parameters.content_callback.borrow_mut() = Some(self.rc());
            *parameters.directive_callback.borrow_mut() = None;
            parameters.personality_valid.set(self.has_personality);
            if self.has_personality {
                parameters.personality.copy_from(&self.personality);
            }
            ShipAi::submit_state(self.base.id.get(), &(parameters as Rc<dyn ShipAiOperation>));
        }
    }
    pub fn is_in_combat(&self) -> bool {
        self.in_combat.get()
    }
}

impl ControlledObject for NpcPersonality {
    fn controlled_object_base(&self) -> &ControlledObjectBase {
        &self.base
    }
    fn controlled_object_rc(&self) -> Rc<dyn ControlledObject> {
        self.rc()
    }
}

impl ICommReferrable for NpcPersonality {
    fn comm_referrable_state(&self) -> Rc<CommReferrableState> {
        self.comm_referrable_state.clone()
    }
}

impl ShipAiIContentCallback for NpcPersonality {
    fn combat_state_notification(&self, state: CombatState, sender: ObjectId, receiver: ObjectId) {
        let message = CombatStateMessage::new();
        message.r#type.set(state);
        message.sender.set(sender);
        message.receiver.set(receiver);
        message.system.set(self.required_system().get_id());

        self.in_combat.set(state == CombatState::Attacking);
        Controllers::send_message(ObjectIds::ALL, &(message as Rc<dyn ControllerMessage>));
    }
}

#[derive(Default)]
pub struct NpcPersonalityNpcPersonalityReputation {
    pub this: Weak<Self>,
    pub base: ReputationInstanceBase,
}

impl NpcPersonalityNpcPersonalityReputation {
    pub fn new(nickname: &str, group: ReputationGroupId) -> Rc<Self> {
        let reputation = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ReputationInstanceBase::new(),
        });
        let mut vibe = reputation.base.reputation.get();
        Reputations::get_reputation(&mut vibe, Some(nickname));
        reputation.base.reputation.set(vibe);
        Reputations::set_affiliation(reputation.base.reputation.get(), group);
        reputation
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ReputationInstance for NpcPersonalityNpcPersonalityReputation {
    fn reputation_instance_base(&self) -> &ReputationInstanceBase {
        &self.base
    }
    fn reputation_instance_rc(&self) -> Rc<dyn ReputationInstance> {
        self.rc()
    }
}

impl IReferenceCounted for NpcPersonalityNpcPersonalityReputation {
    fn reference_count(&self) -> i32 {
        crate::content::reputation_instance_eference_count(self)
    }
    fn set_reference_count(&self, value: i32) {
        crate::content::reputation_instance_set_reference_count(self, value)
    }
    fn delete(&self) {
        crate::content::reputation_instance_delete(self)
    }
}
