use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RandomPopulationTradelaneAttacksAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub enabled: Cell<bool>,
}

impl RandomPopulationTradelaneAttacksAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            enabled: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for RandomPopulationTradelaneAttacksAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.enabled.set(ini.get_bool(0));
    }
    fn execute(&self) {
        if let Some(player) =
            ContentPlayer::find(self.base.mission().mission_base().owner_client.get())
        {
            player.tradelane_attacks.set(self.enabled.get());
        }
    }
}
