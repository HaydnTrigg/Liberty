use crate::common::BaseId;
use crate::content::NameLimits;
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
pub struct ForceLandAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub base_2: Cell<BaseId>,
}

impl ForceLandAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            base_2: Cell::new(BaseId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for ForceLandAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let name =
            NameLimits::cut(Some(&ini.get_string(0)), NameLimits::SHORT_NAME).unwrap_or_default();
        let mut base = self.base_2.get();
        GameApi::get_base_id(&mut base, Some(&name));
        self.base_2.set(base);
    }
    fn execute(&self) {
        Player::force_land(
            self.base.mission().mission_base().owner_client.get(),
            self.base_2.get(),
        );
    }
}
