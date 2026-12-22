use crate::common::ClientId;
use crate::common::ObjectId;
use crate::content::NameLimits;
use crate::content::docking::GateLocks;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::PlayerShip;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LockDockAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub object: RefCell<String>,
    pub gate: RefCell<String>,
    pub lock: Cell<Option<bool>>,
}

impl LockDockAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            object: RefCell::new(String::new()),
            gate: RefCell::new(String::new()),
            lock: Cell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn object(&self) -> String {
        self.object.borrow().clone()
    }
    pub fn set_object(&self, value: String) {
        *self.object.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn gate(&self) -> String {
        self.gate.borrow().clone()
    }
    pub fn set_gate(&self, value: String) {
        *self.gate.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for LockDockAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_object(ini.get_string(0));
        self.set_gate(ini.get_string(1));
        if eq_ignore_case(&ini.get_string(2), "lock") {
            self.lock.set(Some(true));
        } else if eq_ignore_case(&ini.get_string(2), "unlock") {
            self.lock.set(Some(false));
        }
    }
    fn execute(&self) {
        let id = ObjectId::from_nickname(Some(&self.gate()));
        let client = self.base.mission().mission_base().owner_client.get();
        let object = self.object();
        if object == PlayerShip::SCRIPT_NICKNAME {
            if self.lock.get() == Some(true) {
                GateLocks::lock_gate(client, id);
            } else if self.lock.get() == Some(false) {
                GateLocks::unlock_gate(client, id);
                GateLocks::unlock_gate(ClientId::all(), id);
            }
        } else if object == "Everyone" {
            if self.lock.get() == Some(true) {
                GateLocks::lock_gate(client, id);
                GateLocks::lock_gate_for_npcs(id);
            } else if self.lock.get() == Some(false) {
                GateLocks::unlock_gate_for_npcs(id);
                GateLocks::unlock_gate(client, id);
                GateLocks::unlock_gate(ClientId::all(), id);
            }
        }
    }
}
