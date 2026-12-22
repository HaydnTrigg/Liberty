use crate::common::IdString;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SetVibeShipToLabelAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub object: RefCell<String>,
    pub label: Cell<IdString>,
    pub min: Cell<f32>,
    pub max: Cell<f32>,
}

impl SetVibeShipToLabelAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            object: RefCell::new(String::new()),
            label: Cell::new(IdString::new()),
            min: Cell::new(0.0),
            max: Cell::new(0.0),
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

impl TriggerAction for SetVibeShipToLabelAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_object(ini.get_string(0));
        let mut label = self.label.get();
        label.copy_from(Some(&ini.get_string(1)));
        self.label.set(label);

        let mission = self.base.mission();
        self.min
            .set(TriggerActionBase::read_reputation_value(ini, 2, &mission));
        self.max.set(self.min.get());
        if !ini.is_empty(3) {
            self.max
                .set(TriggerActionBase::read_reputation_value(ini, 3, &mission));
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let id = mission.find_object_id(&self.object());
        let mut node = mission
            .mission_base()
            .label_objects
            .first(self.label.get().id);
        while let Some(current) = node {
            if id.is_valid() && current.value().is_valid() {
                mission.set_vibe(id, current.value(), self.min.get(), self.max.get());
            }
            node = current.next();
        }
    }
}
