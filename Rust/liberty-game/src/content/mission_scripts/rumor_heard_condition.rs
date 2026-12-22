use crate::common::BaseId;
use crate::common::RoomId;
use crate::content::NameLimits;
use crate::content::messages::RumorHeardMessage;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerCondition;
use crate::content::mission_scripts::TriggerConditionBase;
use crate::content::mission_scripts::message_as;
use crate::server::ControllerMessage;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RumorHeardCondition {
    pub this: Weak<Self>,
    pub base: TriggerConditionBase,
    pub location: Cell<RoomId>,
    pub fixture: RefCell<String>,
}

impl RumorHeardCondition {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerConditionBase::new(mission.clone()),
            location: Cell::new(RoomId::default()),
            fixture: RefCell::new(String::new()),
        })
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

impl TriggerCondition for RumorHeardCondition {
    fn trigger_condition_base(&self) -> &TriggerConditionBase {
        &self.base
    }
    fn trigger_condition_rc(&self) -> Rc<dyn TriggerCondition> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut fixture = self.fixture();
        let mut room_base = BaseId::none();
        let mut location = self.location.get();
        TriggerConditionBase::read_character_place(
            ini,
            &mut fixture,
            &mut room_base,
            &mut location,
        );
        self.location.set(location);
        self.set_fixture(fixture);
    }
    fn test(&self, message: Option<&Rc<dyn ControllerMessage>>) -> bool {
        let Some(rumor) = message.and_then(message_as::<RumorHeardMessage>) else {
            return false;
        };
        let mission = self.base.mission();
        mission.mission_base().owner_client.get() == rumor.client.get()
            && self.location.get() == mission.mission_base_base().room_id.get()
            && eq_ignore_case(&self.fixture.borrow(), &rumor.fixture.borrow())
    }
}
