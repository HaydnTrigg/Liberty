use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct HostileClampAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub clamp: Cell<bool>,
}

impl HostileClampAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            clamp: Cell::new(true),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for HostileClampAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.clamp.set(!ini.get_bool(0));
    }
    fn execute(&self) {
        if let Some(player) =
            ContentPlayer::find(self.base.mission().mission_base().owner_client.get())
        {
            player.hostile_clamp_on.set(self.clamp.get());
        }
    }
}
