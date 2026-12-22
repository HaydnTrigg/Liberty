use crate::common::ObjectType;
use crate::common::SystemId;
use crate::content::ControlledObject;
use crate::content::messages::NpcCreatedMessage;
use crate::content::messages::ShipSystemEnterMessage;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::MissionBaseBase;
use crate::content::mission_scripts::NpcSystemEntry;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::content::mission_scripts::message_is;
use crate::content::players::ContentPlayer;
use crate::content::players::PlayerShip;
use crate::server::ControllerMessage;
use crate::server::GameApi;
use crate::server::messages::HeartbeatMessage;
use crate::server::space::SpaceObjects;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NpcSystemEnterCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub npcs: RefCell<Vec<Rc<NpcSystemEntry>>>,
    pub expected: RefCell<Vec<Rc<NpcSystemEntry>>>,
    pub tracked: RefCell<Vec<Rc<NpcSystemEntry>>>,
    pub system: Cell<SystemId>,
    pub any_system: Cell<bool>,
    pub delay_running: Cell<bool>,
    pub delay_start: Cell<f32>,
    pub elapsed: Cell<f32>,
    pub delay: Cell<f32>,
}

impl NpcSystemEnterCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            npcs: RefCell::new(Vec::new()),
            expected: RefCell::new(Vec::new()),
            tracked: RefCell::new(Vec::new()),
            system: Cell::new(SystemId::default()),
            any_system: Cell::new(false),
            delay_running: Cell::new(false),
            delay_start: Cell::new(0.0),
            elapsed: Cell::new(0.0),
            delay: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerCondition for NpcSystemEnterCondition {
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
            if !eq_ignore_case(
                &ini.get_string(value_index as u32),
                PlayerShip::SCRIPT_NICKNAME,
            ) {
                self.npcs
                    .borrow_mut()
                    .push(NpcSystemEntry::new(ini.get_string(value_index as u32)));
            }
            value_index += 1;
        }
        self.npcs
            .borrow_mut()
            .push(NpcSystemEntry::new(PlayerShip::SCRIPT_NICKNAME.to_string()));
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let mission = self.base.mission();
        let mut result = false;
        if let Some(jump) = message.and_then(message_as::<ShipSystemEnterMessage>) {
            result = true;
            let mut index = 0;
            while index < self.tracked.borrow().len() {
                let entry = self.tracked.borrow()[index].clone();
                let ship = mission.find_ship_id(&entry.name());
                if ship.is_valid() {
                    if ship == jump.ship.get() {
                        if jump.system.get().is_valid()
                            && (jump.system.get() == self.system.get() || self.any_system.get())
                        {
                            entry.system.set(jump.system.get());
                        } else {
                            result = false;
                        }
                    } else if entry.system.get() != jump.system.get() {
                        result = false;
                    }
                } else if self.expected.borrow().is_empty() {
                    self.tracked.borrow_mut().remove(index);
                    continue;
                } else {
                    result = false;
                }
                index += 1;
            }
            if result && ContentPlayer::find(mission.mission_base().owner_client.get()).is_some() {
                let player_ship = mission.required_owner_player().ship.borrow().clone();
                if let Some(player_ship) = player_ship
                    && player_ship.get_id() == jump.ship.get()
                    && jump.gate.get().is_valid()
                {
                    let mut r#type = ObjectType::None;
                    SpaceObjects::get_type(jump.gate.get(), &mut r#type);
                    if r#type == ObjectType::JumpGate || r#type == ObjectType::JumpHole {
                        self.delay_running.set(true);
                        self.delay_start
                            .set(mission.mission_base_base().script_time.get());
                        self.elapsed.set(0.0);
                        self.delay.set(10.0);
                        result = false;
                    }
                }
            }
        } else if let Some(npc) = message.and_then(message_as::<NpcCreatedMessage>) {
            if !self.expected.borrow().is_empty()
                && (mission.required_owner_player().get_system_id() == self.system.get()
                    || self.any_system.get())
            {
                let created = npc.ship.clone();
                let found = self.expected.borrow().iter().position(|entry| {
                    created.controlled_object_base().nickname == *entry.name.borrow()
                });
                if let Some(found) = found {
                    self.expected.borrow_mut().remove(found);
                }
                let clear = {
                    let expected = self.expected.borrow();
                    expected.is_empty()
                        || (expected.len() == 1
                            && *expected[0].name.borrow() == PlayerShip::SCRIPT_NICKNAME)
                };
                if clear {
                    self.expected.borrow_mut().clear();
                    self.delay_running.set(true);
                    self.delay_start
                        .set(mission.mission_base_base().script_time.get());
                    self.elapsed.set(0.0);
                    self.delay.set(2.0);
                }
            }
        } else if message.is_some_and(message_is::<HeartbeatMessage>) && self.delay_running.get() {
            self.elapsed
                .set(mission.mission_base_base().script_time.get() - self.delay_start.get());
            if self.elapsed.get() >= self.delay.get() {
                result = true;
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
        file.push_str("Cnd_NPCSystemEnter = ");
        for npc in self.tracked.borrow().iter() {
            file.push_str(&format!("{},{}, ", npc.name(), npc.system.get()));
        }
    }
    fn load(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("Cnd_NPCSystemEnter") {
                self.tracked.borrow_mut().clear();
                let mut value_index = 0;
                while !ini.is_empty(value_index as u32)
                    && value_index < MissionBaseBase::MAX_LINE_VALUES
                {
                    let entry = NpcSystemEntry::new(ini.get_string(value_index as u32));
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
