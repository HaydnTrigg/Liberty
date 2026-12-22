use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::DestroyType;
use crate::server::space::SpaceObjects;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DestroyAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub object: RefCell<String>,
    pub r#type: Cell<DestroyType>,
}

impl DestroyAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            object: RefCell::new(String::new()),
            r#type: Cell::new(DestroyType::Fuse),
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
}

impl TriggerAction for DestroyAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_object(ini.get_string(0));
        if !ini.is_empty(1) {
            if eq_ignore_case(&ini.get_string(1), "EXPLODE") {
                self.r#type.set(DestroyType::Fuse);
            } else if eq_ignore_case(&ini.get_string(1), "SILENT") {
                self.r#type.set(DestroyType::Vanish);
            }
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let id = mission.find_object_id(&self.object());
        if id.is_valid() {
            SpaceObjects::destroy(id, self.r#type.get());
        }
    }
}
