use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::players::Player;
use liberty_files::ini::IniReader;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RevertCameraAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
}

impl RevertCameraAction {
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

impl TriggerAction for RevertCameraAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, _ini: &mut IniReader) {}
    fn execute(&self) {
        let mission = self.base.mission();
        if Player::revert_camera(mission.mission_base().owner_client.get()) {
            mission.release_player();
        }
    }
}
