use crate::common::IdString;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::server::space::SpaceObjects;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct AdjustHealthAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub label: Cell<IdString>,
    pub amount: Cell<f32>,
}

impl AdjustHealthAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            label: Cell::new(IdString::new()),
            amount: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for AdjustHealthAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut label = self.label.get();
        label.id = NicknameId::create(Some(&ini.get_string(0)));
        self.label.set(label);
        self.amount.set(ini.get_float(1));
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let mut healths: BTreeMap<ObjectId, f32> = BTreeMap::new();
        let mut node = mission
            .mission_base()
            .label_objects
            .first(self.label.get().id);
        while let Some(current) = node {
            let mut health = 0.0f32;
            SpaceObjects::get_relative_health(current.value(), &mut health);
            health += self.amount.get();
            health = health.clamp(0.0, 1.0);
            healths.entry(current.value()).or_insert(health);
            node = current.next();
        }
        for (object_id, health) in healths {
            SpaceObjects::set_relative_health(object_id, health);
        }
    }
}
