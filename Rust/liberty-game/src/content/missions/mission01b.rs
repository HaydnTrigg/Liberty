use crate::common::BaseId;
use crate::common::IdString;
use crate::common::StringId;
use crate::content::ContentData;
use crate::content::ContentObject;
use crate::content::ContentObjectBase;
use crate::content::MissionOwnerEvent;
use crate::content::MissionRtc;
use crate::content::StoryState;
use crate::content::messages::ShipSystemEnterMessage;
use crate::content::mission_scripts::MissionBase as _;
use crate::content::mission_scripts::MissionBaseBase;
use crate::content::mission_scripts::MissionState;
use crate::content::mission_scripts::message_as;
use crate::content::mission_scripts::mission_base_ead_ini;
use crate::content::mission_scripts::mission_base_on_message;
use crate::content::missions::Mission;
use crate::content::missions::MissionBase;
use crate::content::missions::write_line;
use crate::server::ControllerMessage;
use crate::server::ControllersCreateParameters;
use crate::server::Saves;
use crate::server::SessionSettings;
use crate::server::messages::BaseEnterMessage;
use crate::server::messages::CharacterLoadedMessage;
use crate::server::messages::WriteSaveMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct Mission01b {
    pub this: Weak<Self>,
    pub base: MissionBaseBase,
    pub started: Cell<bool>,
}

impl Mission01b {
    pub const NAME: &str = "Mission_01b";
    pub fn new(id: u32, parameters: Option<&Rc<dyn ControllersCreateParameters>>) -> Rc<Self> {
        let mission = MissionBaseBase::create(id, parameters, |base, this| Self {
            this,
            base,
            started: Cell::new(false),
        });
        let base = mission.mission_base_base();
        base.state.set(MissionState::Mission01b);
        base.new_state.set(MissionState::Mission01b);
        mission.started.set(false);
        base.story_state.set(StoryState::Mission01bAccepted);
        base.save_text_id.set(StringId(32100));
        let mut ini = IniReader::new();
        ContentData::open_ini(Some("Missions\\M01b\\m01b.ini"), &mut ini);
        mission_base_ead_ini(&*mission, &mut ini);
        ini.close();
        mission
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn load_ini_reader_2(&self, ini: &mut IniReader) {
        self.started.set(true);
        let npc = IdString::new();
        self.required_owner_player().start_mission(
            self.mission_base().id,
            BaseId::default(),
            npc,
            false,
            StringId::None,
        );
        self.required_story().mission_event(
            MissionOwnerEvent::State,
            self.base.story_state.get(),
            self.mission_base().id,
        );
        self.required_owner_player().attack_clamp.set(true);
        self.end_rtc("missions\\m01a\\rtc_success.ini");
        while ini.read_header() {
            if !ini.is_header("Mission01bSave") {
                continue;
            }
            while ini.read_value() {
                if ini.is_value("MissionStateNum") {
                    self.base.new_state.set(MissionState(ini.get_int(0)));
                }
            }
        }
    }
}

impl ContentObject for Mission01b {
    fn content_object_base(&self) -> &ContentObjectBase {
        &self.base.base.base
    }
    fn content_object_rc(&self) -> Rc<dyn ContentObject> {
        self.rc()
    }
    fn handle_message(&self, message: &Rc<dyn ControllerMessage>) {
        crate::content::missions::mission_handle_message(self, message)
    }
    fn destruct(&self) {
        crate::content::mission_scripts::mission_base_destruct(self)
    }
}

impl Mission for Mission01b {
    fn mission_base(&self) -> &MissionBase {
        &self.base.base
    }
    fn mission_rc(&self) -> Rc<dyn Mission> {
        self.rc()
    }
    fn on_ship_system_enter(&self, message: &Rc<ShipSystemEnterMessage>) {
        crate::content::mission_scripts::mission_base_on_ship_system_enter(self, message)
    }
    fn on_message(&self, message: &Rc<dyn ControllerMessage>) {
        if let Some(arguments) = message_as::<BaseEnterMessage>(message) {
            mission_base_on_message(self, message);
            if self.required_owner_player().client == arguments.base.base.client.get()
                && !self.started.get()
            {
                let npc = IdString::new();
                self.required_owner_player().start_mission(
                    self.mission_base().id,
                    BaseId::default(),
                    npc,
                    false,
                    StringId::None,
                );
                self.required_story().mission_event(
                    MissionOwnerEvent::State,
                    self.base.story_state.get(),
                    self.mission_base().id,
                );
                self.required_owner_player().attack_clamp.set(true);
                self.started.set(true);
                let rtc = MissionRtc::new();
                *rtc.file.borrow_mut() = "missions\\m01a\\M001a_s006x_Li01_02_nrml.ini".to_string();
                self.start_rtc(&rtc);
                self.base.rtcs.borrow_mut().push(rtc);
            }
        } else if let Some(save) = message_as::<WriteSaveMessage>(message) {
            if save.client == self.required_owner_player().client
                && SessionSettings::current().saves == Saves::Slots
            {
                mission_base_on_message(self, message);
                let mut file = save.file.borrow_mut();
                write_line(&mut file, "");
                write_line(&mut file, "[Mission01bSave]");
                write_line(
                    &mut file,
                    &format!("MissionStateNum = {}", { self.base.state.get().0 }),
                );
                write_line(&mut file, "");
            }
        } else if let Some(saved) = message_as::<CharacterLoadedMessage>(message) {
            if saved.client == self.required_owner_player().client {
                mission_base_on_message(self, message);
                let mut ini = saved.ini.borrow_mut();
                let state = ini.position();
                ini.reset();
                self.load_ini_reader_2(&mut ini);
                ini.set_position(state);
                self.started.set(true);
            }
        } else {
            mission_base_on_message(self, message);
        }
    }
    fn update_objective_resend(&self, message: &Rc<dyn ControllerMessage>) {
        crate::content::mission_scripts::mission_base_update_objective_resend(self, message)
    }
    fn end_mission(&self) {
        crate::content::mission_scripts::mission_base_end_mission(self)
    }
    fn succeed(&self) {
        crate::content::mission_scripts::mission_base_succeed(self)
    }
    fn fail(&self) {
        crate::content::mission_scripts::mission_base_fail(self)
    }
    fn read_ini(&self, ini: &mut IniReader) {
        crate::content::mission_scripts::mission_base_ead_ini(self, ini)
    }
}

impl crate::content::mission_scripts::MissionBase for Mission01b {
    fn mission_base_base(&self) -> &MissionBaseBase {
        &self.base
    }
    fn mission_base_rc(&self) -> Rc<dyn crate::content::mission_scripts::MissionBase> {
        self.rc()
    }
}
