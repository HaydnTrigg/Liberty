use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::space::SpaceObjects;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LightFuseAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub fuse: RefCell<String>,
    pub object: RefCell<String>,
    pub delay: Cell<f32>,
}

impl LightFuseAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            fuse: RefCell::new(String::new()),
            object: RefCell::new(String::new()),
            delay: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn fuse(&self) -> String {
        self.fuse.borrow().clone()
    }
    pub fn set_fuse(&self, value: String) {
        *self.fuse.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::LONG_NAME).unwrap_or_default();
    }
    pub fn object(&self) -> String {
        self.object.borrow().clone()
    }
    pub fn set_object(&self, value: String) {
        *self.object.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for LightFuseAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_object(ini.get_string(0));
        self.set_fuse(ini.get_string(1));
        if !ini.is_empty(2) {
            self.delay.set(ini.get_float(2));
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let id = mission.find_object_id(&self.object());
        if !id.is_valid() {
            return;
        }
        SpaceObjects::light_fuse(id, Some(&self.fuse()), self.delay.get());
    }
}
