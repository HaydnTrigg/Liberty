use crate::common::IdString;
use crate::common::NicknameId;
use crate::content::ControlledObject;
use crate::content::MissionOwnedObject;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct JumperAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub label: Cell<IdString>,
    pub jumper: Cell<bool>,
}

impl JumperAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            label: Cell::new(IdString::new()),
            jumper: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for JumperAction {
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
        self.jumper.set(ini.get_bool(1));
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let ships: Vec<_> = mission
            .mission_base()
            .npc_ships
            .borrow()
            .values()
            .cloned()
            .collect();
        for npc in ships {
            if !npc.has_label(self.label.get().id) {
                continue;
            }
            let nickname = npc.controlled_object_base().nickname.clone();
            let Some(ship) = mission.find_mission_ship(&nickname) else {
                continue;
            };
            ship.mission_ship_base().jumper.set(self.jumper.get());
            if self.jumper.get() {
                if mission.find_owned_ship(&nickname).is_none() {
                    let owned = MissionOwnedObject::new_object(npc.clone());
                    mission.mission_base().jumpers.borrow_mut().push(owned);
                }
            } else {
                mission.remove_owned_ship(npc.get_id());
            }
        }
    }
}
