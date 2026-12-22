use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::GameApi;
use crate::server::players::Player;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PlayNeuroNetAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub message: Cell<u32>,
}

impl PlayNeuroNetAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            message: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for PlayNeuroNetAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.message
            .set(GameApi::get_nickname_id(Some(&ini.get_string(0))));
    }
    fn execute(&self) {
        Player::send_neural_net_message(
            self.base.mission().mission_base().owner_client.get(),
            self.message.get(),
        );
    }
}
