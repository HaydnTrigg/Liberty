use crate::common::BaseId;
use crate::common::IGameId;
use crate::common::NicknameId;
use crate::common::RoomId;
use crate::common::SystemId;
use crate::content::NameLimits;
use crate::content::mission_scripts::DistanceTick;
use crate::content::mission_scripts::MissionBase;
use crate::content::players::ContentPlayer;
use crate::server::ControllerMessage;
use crate::server::GameApi;
use crate::server::bases::Gameflow;
use crate::server::messages::LocationEnterMessage;
use crate::server::messages::LocationExitMessage;
use crate::server::messages::LocationMessage;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static TRIGGER_CONDITION_ACTIVE_STATE_ID: Cell<u32> = Cell::new(NicknameId::create(Some("ACTIVE")));
    static TRIGGER_CONDITION_INACTIVE_STATE_ID: Cell<u32> = Cell::new(NicknameId::create(Some("INACTIVE")));
    static TRIGGER_CONDITION_COMPLETE_STATE_ID: Cell<u32> = Cell::new(NicknameId::create(Some("COMPLETE")));
    static TRIGGER_CONDITION_ON_STATE_ID: Cell<u32> = Cell::new(NicknameId::create(Some("ON")));
    static TRIGGER_CONDITION_OFF_STATE_ID: Cell<u32> = Cell::new(NicknameId::create(Some("OFF")));
}

pub fn message_as<T: ControllerMessage>(message: &Rc<dyn ControllerMessage>) -> Option<Rc<T>> {
    (message.clone() as Rc<dyn Any>).downcast::<T>().ok()
}

pub fn message_is<T: ControllerMessage>(message: &Rc<dyn ControllerMessage>) -> bool {
    (**message).type_id() == std::any::TypeId::of::<T>()
}

pub fn message_as_location(message: &Rc<dyn ControllerMessage>) -> Option<Rc<dyn LocationMessage>> {
    if let Some(enter) = message_as::<LocationEnterMessage>(message) {
        return Some(enter);
    }
    if let Some(exit) = message_as::<LocationExitMessage>(message) {
        return Some(exit);
    }
    None
}

#[derive(Clone, Copy)]
pub struct DistanceRule {
    pub inside: bool,
    pub distance: f32,
    pub tick: DistanceTick,
    pub duration: f32,
}

#[derive(Default)]
pub struct TriggerConditionBase {
    pub mission: Option<Weak<dyn MissionBase>>,
}

impl TriggerConditionBase {
    pub fn active_state_id() -> u32 {
        TRIGGER_CONDITION_ACTIVE_STATE_ID.with(Cell::get)
    }
    pub fn set_active_state_id(value: u32) {
        TRIGGER_CONDITION_ACTIVE_STATE_ID.with(|cell| cell.set(value));
    }
    pub fn inactive_state_id() -> u32 {
        TRIGGER_CONDITION_INACTIVE_STATE_ID.with(Cell::get)
    }
    pub fn set_inactive_state_id(value: u32) {
        TRIGGER_CONDITION_INACTIVE_STATE_ID.with(|cell| cell.set(value));
    }
    pub fn complete_state_id() -> u32 {
        TRIGGER_CONDITION_COMPLETE_STATE_ID.with(Cell::get)
    }
    pub fn set_complete_state_id(value: u32) {
        TRIGGER_CONDITION_COMPLETE_STATE_ID.with(|cell| cell.set(value));
    }
    pub fn on_state_id() -> u32 {
        TRIGGER_CONDITION_ON_STATE_ID.with(Cell::get)
    }
    pub fn set_on_state_id(value: u32) {
        TRIGGER_CONDITION_ON_STATE_ID.with(|cell| cell.set(value));
    }
    pub fn off_state_id() -> u32 {
        TRIGGER_CONDITION_OFF_STATE_ID.with(Cell::get)
    }
    pub fn set_off_state_id(value: u32) {
        TRIGGER_CONDITION_OFF_STATE_ID.with(|cell| cell.set(value));
    }
    pub fn new(mission: Rc<dyn MissionBase>) -> Self {
        Self {
            mission: Some(Rc::downgrade(&mission)),
        }
    }
    pub fn mission(&self) -> Rc<dyn MissionBase> {
        self.mission
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The condition's mission is gone.")
    }
    pub fn read_tick(ini: &mut IniReader, index: u32, tick: &mut DistanceTick) {
        if !ini.is_empty(index) {
            let value = ini.get_string(index);
            if eq_ignore_case(&value, "TICK_AWAY") {
                *tick = DistanceTick::TickAway;
            } else if eq_ignore_case(&value, "TICK_TOWARDS") {
                *tick = DistanceTick::TickTowards;
            } else if eq_ignore_case(&value, "TICK_ALWAYS") {
                *tick = DistanceTick::TickAlways;
            }
        }
    }
    pub fn read_side(ini: &mut IniReader, inside: &mut bool) {
        let side = ini.get_string(0);
        if eq_ignore_case(&side, "inside") {
            *inside = true;
        } else if eq_ignore_case(&side, "outside") {
            *inside = false;
        }
    }
    pub fn count_distance(
        current_distance: f32,
        rule: DistanceRule,
        time: f32,
        last: &mut f32,
        time_left: &mut f32,
    ) -> bool {
        if if rule.inside {
            current_distance < rule.distance
        } else {
            current_distance > rule.distance
        } {
            let change = current_distance - *last;
            *last = current_distance;
            if rule.tick == DistanceTick::TickAlways
                || (change <= 0.0 && rule.tick == DistanceTick::TickTowards)
                || (change >= 0.0 && rule.tick == DistanceTick::TickAway)
            {
                *time_left -= time;
            }
            return *time_left <= 0.0;
        }
        *time_left = rule.duration;
        false
    }
    pub fn is_in_space(mission: &Rc<dyn MissionBase>) -> bool {
        ContentPlayer::find(mission.mission_base().owner_client.get()).is_some()
            && mission.required_owner_player().ship.borrow().is_some()
            && mission.required_owner_player().get_system().is_some()
    }
    pub fn squared_distance(first: Vector, second: Vector) -> f32 {
        let delta_x = first.x - second.x;
        let delta_y = first.y - second.y;
        let delta_z = first.z - second.z;
        delta_x * delta_x + delta_y * delta_y + delta_z * delta_z
    }
    pub fn read_base(ini: &mut IniReader, base: &mut BaseId) {
        let name =
            NameLimits::cut(Some(&ini.get_string(0)), NameLimits::SHORT_NAME).unwrap_or_default();
        if name != "ANY" {
            GameApi::get_base_id(base, Some(&name));
        }
    }
    pub fn read_character_place(
        ini: &mut IniReader,
        fixture: &mut String,
        base: &mut BaseId,
        location: &mut RoomId,
    ) {
        *fixture =
            NameLimits::cut(Some(&ini.get_string(0)), NameLimits::SHORT_NAME).unwrap_or_default();
        GameApi::get_base_id(base, Some(&ini.get_string(2)));
        *location = Gameflow::find_location(*base, Some(&ini.get_string(1)));
    }
    pub fn read_room(ini: &mut IniReader, base: &mut BaseId, location: &mut RoomId) {
        GameApi::get_base_id(base, Some(&ini.get_string(1)));
        *location = Gameflow::find_location(*base, Some(&ini.get_string(0)));
    }
    pub fn is_in_room(
        mission: &Rc<dyn MissionBase>,
        message: Option<&Rc<dyn ControllerMessage>>,
        base: BaseId,
        location: RoomId,
    ) -> bool {
        if let Some(room) = message.and_then(message_as_location)
            && ContentPlayer::find(mission.mission_base().owner_client.get()).is_some()
        {
            let info = mission.required_owner_player().get_base();
            return info.is_some_and(|info| {
                info.base_2 == base && location == room.location_message_base().location
            });
        }
        false
    }
    pub fn read_system(name: &str, system: &mut SystemId) {
        if !eq_ignore_case(name, "ANY") {
            GameApi::get_system_id(system, Some(name));
        }
    }
    pub fn matches<T: IGameId<T> + 'static>(id: &T, expected: &T) -> bool {
        NicknameId::is_null(expected.value()) || id.value() == expected.value()
    }
}

pub trait TriggerCondition: Any {
    fn trigger_condition_base(&self) -> &TriggerConditionBase;
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition>;
    fn destruct(&self) {
        trigger_condition_destruct(self)
    }
    fn delete(&self) {
        self.destruct();
    }
    fn read(&self, ini: &mut IniReader);
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool;
    fn activate(&self) {
        trigger_condition_activate(self)
    }
    fn deactivate(&self) {
        trigger_condition_deactivate(self)
    }
    fn save(&self, file: &mut String) {
        trigger_condition_save(self, file)
    }
    fn load(&self, ini: &mut IniReader) {
        trigger_condition_load(self, ini)
    }
}

pub fn trigger_condition_destruct<This: TriggerCondition + ?Sized>(_this: &This) {}

pub fn trigger_condition_activate<This: TriggerCondition + ?Sized>(_this: &This) {}

pub fn trigger_condition_deactivate<This: TriggerCondition + ?Sized>(_this: &This) {}

pub fn trigger_condition_save<This: TriggerCondition + ?Sized>(_this: &This, _file: &mut String) {}

pub fn trigger_condition_load<This: TriggerCondition + ?Sized>(_this: &This, _ini: &mut IniReader) {
}
