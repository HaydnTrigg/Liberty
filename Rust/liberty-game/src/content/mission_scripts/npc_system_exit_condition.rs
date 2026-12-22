use crate::common::SystemId;
use crate::content::messages::NpcSystemExitMessage;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::MissionBaseBase;
use crate::content::mission_scripts::NpcSystemEntry;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::server::ControllerMessage;
use crate::server::GameApi;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NpcSystemExitCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub npcs: RefCell<Vec<Rc<NpcSystemEntry>>>,
    pub expected: RefCell<Vec<Rc<NpcSystemEntry>>>,
    pub tracked: RefCell<Vec<Rc<NpcSystemEntry>>>,
    pub system: Cell<SystemId>,
    pub any_system: Cell<bool>,
}

impl NpcSystemExitCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            npcs: RefCell::new(Vec::new()),
            expected: RefCell::new(Vec::new()),
            tracked: RefCell::new(Vec::new()),
            system: Cell::new(SystemId::default()),
            any_system: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerCondition for NpcSystemExitCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        if eq_ignore_case(&ini.get_string(0), "ANY") {
            self.any_system.set(true);
        } else {
            let mut system = self.system.get();
            GameApi::get_system_id(&mut system, Some(&ini.get_string(0)));
            self.system.set(system);
        }
        let mut value_index = 1;
        while !ini.is_empty(value_index as u32) && value_index < MissionBaseBase::MAX_LINE_VALUES {
            self.npcs
                .borrow_mut()
                .push(NpcSystemEntry::new(ini.get_string(value_index as u32)));
            value_index += 1;
        }
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let Some(exit) = message.and_then(message_as::<NpcSystemExitMessage>) else {
            return false;
        };
        let mission = self.base.mission();
        let mut result = true;
        let mut index = 0;
        while index < self.tracked.borrow().len() {
            let entry = self.tracked.borrow()[index].clone();
            let name = entry.name();
            let ship = mission.find_ship_id(&name);
            if ship.is_valid() {
                let met = self
                    .expected
                    .borrow()
                    .iter()
                    .position(|other| name == *other.name.borrow());
                if let Some(met) = met {
                    self.expected.borrow_mut().remove(met);
                }
                if ship == exit.base.ship.get() {
                    if exit.base.system.get().is_valid()
                        && (exit.base.system.get() == self.system.get() || self.any_system.get())
                    {
                        entry.system.set(exit.base.system.get());
                    }
                } else if entry.system.get() != exit.base.system.get() {
                    result = false;
                }
                index += 1;
            } else if self.expected.borrow().is_empty() {
                self.tracked.borrow_mut().remove(index);
            } else {
                result = false;
                index += 1;
            }
        }
        result
    }
    fn activate(&self) {
        let tracked: Vec<Rc<NpcSystemEntry>> = self
            .npcs
            .borrow()
            .iter()
            .map(|npc| NpcSystemEntry::duplicate(npc))
            .collect();
        *self.tracked.borrow_mut() = tracked;
    }
    fn save(&self, file: &mut String) {
        file.push_str("Cnd_NPCSystemExit = ");
        for npc in self.tracked.borrow().iter() {
            file.push_str(&format!("{},{}, ", npc.name(), npc.system.get()));
        }
    }
    fn load(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("Cnd_NPCSystemExit") {
                self.tracked.borrow_mut().clear();
                let mut value_index = 0;
                while value_index < MissionBaseBase::MAX_LINE_VALUES {
                    let name = ini.get_string(value_index as u32);
                    if name.is_empty() {
                        break;
                    }
                    let entry = NpcSystemEntry::new(name);
                    entry
                        .system
                        .set(SystemId::new(ini.get_int((value_index + 1) as u32) as u32));
                    self.tracked.borrow_mut().push(entry);
                    value_index += 2;
                }
                let expected: Vec<Rc<NpcSystemEntry>> = self
                    .tracked
                    .borrow()
                    .iter()
                    .map(|npc| NpcSystemEntry::duplicate(npc))
                    .collect();
                *self.expected.borrow_mut() = expected;
            }
        }
    }
}
