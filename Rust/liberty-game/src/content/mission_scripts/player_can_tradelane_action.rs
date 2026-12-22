use crate::common::ObjectId;
use crate::content::TradeLaneException;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PlayerCanTradelaneAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub can_use_trade_lanes: Cell<bool>,
    pub exceptions: RefCell<Vec<TradeLaneException>>,
}

impl PlayerCanTradelaneAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            can_use_trade_lanes: Cell::new(true),
            exceptions: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for PlayerCanTradelaneAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.can_use_trade_lanes.set(ini.get_bool(0));
        let mut value_index = 1;
        while !ini.is_empty(value_index) {
            let first = ObjectId::from_nickname(Some(&ini.get_string(value_index)));
            let last = ObjectId::from_nickname(Some(&ini.get_string(value_index + 1)));
            self.exceptions
                .borrow_mut()
                .push(TradeLaneException::new(first, last));
            value_index += 2;
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_some() {
            let exceptions = self.exceptions.borrow().clone();
            mission
                .required_owner_player()
                .set_trade_lanes(self.can_use_trade_lanes.get(), Some(&exceptions));
        }
    }
}
