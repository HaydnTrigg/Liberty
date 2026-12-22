use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::PlayerShip;
use crate::server::SpaceScriptKind;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CallThornAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub object: RefCell<String>,
    pub script: RefCell<String>,
    pub position: Cell<Vector>,
    pub mode: Cell<SpaceScriptKind>,
}

impl CallThornAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            object: RefCell::new(String::new()),
            script: RefCell::new(String::new()),
            position: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            mode: Cell::new(SpaceScriptKind::None),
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
    pub fn script(&self) -> String {
        self.script.borrow().clone()
    }
    pub fn set_script(&self, value: String) {
        *self.script.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::FILE_NAME).unwrap_or_default();
    }
}

impl TriggerAction for CallThornAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_script(ini.get_string(0));
        if !ini.is_empty(2) {
            self.set_object(PlayerShip::SCRIPT_NICKNAME.to_string());
            let z = ini.get_int(3) as f32;
            let y = ini.get_int(2) as f32;
            let x = ini.get_int(1) as f32;
            self.position.set(Vector::new(x, y, z));
            self.mode.set(SpaceScriptKind::Offset);
        } else {
            if !ini.is_empty(1) {
                self.set_object(ini.get_string(1));
            } else {
                self.set_object(PlayerShip::SCRIPT_NICKNAME.to_string());
            }
            self.mode.set(SpaceScriptKind::AtObject);
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let id = mission.find_object_id(&self.object());
        if !id.is_valid() {
            return;
        }
        SpaceObjects::request_space_script(
            id,
            self.position.get(),
            self.mode.get(),
            mission.mission_base().owner_client.get(),
            &self.script(),
        );
        mission.hold_player();
    }
}
