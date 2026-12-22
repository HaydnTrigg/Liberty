use crate::common::BaseId;
use crate::common::RoomId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::content::players::ContentPlayer;
use crate::server::ControllerMessage;
use crate::server::messages::GameflowObjectSelectedMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CharacterSelectCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub location: Cell<RoomId>,
    pub fixture: RefCell<String>,
    pub base_2: Cell<BaseId>,
}

impl CharacterSelectCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        let condition = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            location: Cell::new(RoomId::default()),
            fixture: RefCell::new(String::new()),
            base_2: Cell::new(BaseId::default()),
        });
        condition.set_fixture(String::new());
        condition.base_2.set(BaseId::none());
        condition
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn fixture(&self) -> String {
        self.fixture.borrow().clone()
    }
    pub fn set_fixture(&self, value: String) {
        *self.fixture.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::SHORT_NAME).unwrap_or_default();
    }
}

impl TriggerCondition for CharacterSelectCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut fixture = self.fixture();
        let mut base = self.base_2.get();
        let mut location = self.location.get();
        TriggerConditionBase::read_character_place(ini, &mut fixture, &mut base, &mut location);
        self.base_2.set(base);
        self.location.set(location);
        self.set_fixture(fixture);
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let mission = self.base.mission();
        if let Some(selected) = message.and_then(message_as::<GameflowObjectSelectedMessage>)
            && ContentPlayer::find(mission.mission_base().owner_client.get()).is_some()
        {
            let info = mission.required_owner_player().get_base();
            if let Some(info) = info
                && info.base_2 == self.base_2.get()
                && self.location.get() == mission.mission_base_base().room_id.get()
            {
                let room = info.find_room(mission.mission_base_base().room_id.get());
                let mut character = None;
                return room.is_some_and(|room| {
                    room.find_character(
                        &self.fixture(),
                        mission.mission_base().owner_client.get(),
                        &mut character,
                    )
                }) && character.expect("The character is not set.").handle.get()
                    == selected.object.get();
            }
        }
        false
    }
}
