use crate::common::NicknameId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::missions::Mission;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MarkObjectAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub name: RefCell<String>,
    pub marked: Cell<bool>,
}

impl MarkObjectAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            name: RefCell::new(String::new()),
            marked: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn name(&self) -> String {
        self.name.borrow().clone()
    }
    pub fn set_name(&self, value: String) {
        *self.name.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for MarkObjectAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_name(ini.get_string(0));
        self.marked.set(ini.get_bool(1));
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let name = self.name();
        let label = NicknameId::create(Some(&name));
        let mut node = mission.mission_base().label_objects.first(label);
        if node.is_some() {
            while let Some(current) = node {
                let value = current.value();
                if value.is_valid() {
                    let as_mission: Rc<dyn Mission> = mission.clone();
                    mission.mark_object(
                        value,
                        self.marked.get(),
                        &TriggerActionBase::get_mission_object_name(&as_mission, value),
                    );
                }
                node = current.next();
            }
        } else {
            let object_id = mission.find_object_id(&name);
            if object_id.is_valid() {
                mission.mark_object(object_id, self.marked.get(), &name);
            }
        }
    }
}
