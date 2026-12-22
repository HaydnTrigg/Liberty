use crate::common::NicknameId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::space::EquipmentRequest;
use crate::server::space::SpaceObjects;
use crate::server::space::SpaceObjectsEquipmentInfo;
use crate::server::space::SpaceObjectsEquipmentInfoBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CloakAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub label: RefCell<String>,
    pub cloak: Cell<bool>,
}

impl CloakAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            label: RefCell::new(String::new()),
            cloak: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn label(&self) -> String {
        self.label.borrow().clone()
    }
    pub fn set_label(&self, value: String) {
        *self.label.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for CloakAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_label(ini.get_string(0));
        self.cloak.set(ini.get_bool(1));
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let id = NicknameId::create(Some(&self.label()));
        let mut node = mission.mission_base().label_objects.first(id);
        while let Some(current) = node {
            let name = NameLimits::cut(
                Some(&mission.get_object_name(current.value())),
                NameLimits::NICKNAME,
            )
            .unwrap_or_default();
            let decloaked = mission
                .mission_base()
                .decloaked_objects
                .borrow()
                .iter()
                .position(|object| *object == name);
            if self.cloak.get() {
                if let Some(index) = decloaked {
                    mission
                        .mission_base()
                        .decloaked_objects
                        .borrow_mut()
                        .remove(index);
                }
            } else if decloaked.is_none() {
                mission
                    .mission_base()
                    .decloaked_objects
                    .borrow_mut()
                    .push(name);
            }
            let info = SpaceObjectsEquipmentInfoBase::new_rc();
            info.r#type.set(EquipmentRequest::EquipmentCloak);
            info.activate.set(self.cloak.get());
            let info: Rc<dyn SpaceObjectsEquipmentInfo> = info;
            SpaceObjects::activate_equipment(current.value(), &info);
            node = current.next();
        }
    }
}
