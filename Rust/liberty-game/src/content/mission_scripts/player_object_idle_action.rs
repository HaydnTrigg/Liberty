use crate::common::ObjectId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use crate::server::ShipAi;
use crate::server::ShipAiIdleDirective;
use crate::server::ShipAiOperation;
use liberty_files::ini::IniReader;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PlayerObjectIdleAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
}

impl PlayerObjectIdleAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for PlayerObjectIdleAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, _ini: &mut IniReader) {}
    fn execute(&self) {
        let mission = self.base.mission();
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_some()
            && mission.required_owner_player().get_ship_id() != ObjectId::none()
        {
            let idle: Rc<dyn ShipAiOperation> = ShipAiIdleDirective::new();
            ShipAi::submit_directive(mission.required_owner_player().get_ship_id(), &idle);
        }
    }
}
