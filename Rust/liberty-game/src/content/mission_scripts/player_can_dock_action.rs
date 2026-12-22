use crate::common::ObjectId;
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
pub struct PlayerCanDockAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub can_dock: Cell<bool>,
    pub exceptions: RefCell<Vec<ObjectId>>,
}

impl PlayerCanDockAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            can_dock: Cell::new(false),
            exceptions: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for PlayerCanDockAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.can_dock.set(ini.get_bool(0));
        let mut value_index = 1;
        while !ini.is_empty(value_index) {
            self.exceptions
                .borrow_mut()
                .push(ObjectId::from_nickname(Some(&ini.get_string(value_index))));
            value_index += 1;
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_some() {
            let exceptions = self.exceptions.borrow().clone();
            mission
                .required_owner_player()
                .set_dock(self.can_dock.get(), Some(&exceptions));
        }
    }
}
