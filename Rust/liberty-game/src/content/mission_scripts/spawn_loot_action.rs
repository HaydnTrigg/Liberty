use crate::content::MissionLoot;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_engine::mathematics::Transform;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SpawnLootAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub name: RefCell<String>,
    pub transform: Cell<Transform>,
    pub has_position: Cell<bool>,
    pub has_orientation: Cell<bool>,
}

impl SpawnLootAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            name: RefCell::new(String::new()),
            transform: Cell::new(Transform::identity()),
            has_position: Cell::new(false),
            has_orientation: Cell::new(false),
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

impl TriggerAction for SpawnLootAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_name(ini.get_string(0));
        let mut transform = self.transform.get();
        let mut has_orientation = self.has_orientation.get();
        self.has_position.set(TriggerActionBase::read_placement(
            ini,
            1,
            &mut transform,
            &mut has_orientation,
        ));
        self.transform.set(transform);
        self.has_orientation.set(has_orientation);
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let name = self.name();
        let loots: Vec<Rc<dyn MissionLoot>> = mission.mission_base().loots.borrow().clone();
        for loot in loots {
            if name != loot.name() {
                continue;
            }
            if self.has_position.get() {
                let copy = MissionLoot::clone(&*loot);
                copy.mission_loot_base()
                    .loot
                    .position
                    .set(self.transform.get().translation);
                if self.has_orientation.get() {
                    copy.mission_loot_base()
                        .loot
                        .orientation
                        .set(self.transform.get().orientation);
                }
                mission.spawn_loot(&copy);
            } else {
                mission.spawn_loot(&loot);
            }
            break;
        }
    }
}
