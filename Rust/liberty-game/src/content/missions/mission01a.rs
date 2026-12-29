use crate::common::StringId;
use crate::content::ContentData;
use crate::content::ContentModule;
use crate::content::ContentObject;
use crate::content::ContentObjectBase;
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
use crate::server::Controllers;
use crate::server::ControllersCreateParameters;
use crate::server::GameApi;
use crate::server::Saves;
use crate::server::SessionSettings;
use crate::server::messages::BaseEnterMessage;
use crate::server::messages::CharacterLoadedMessage;
use crate::server::messages::WriteSaveMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct Mission01a {
    pub this: Weak<Self>,
    pub base: MissionBaseBase,
    pub docked: Cell<bool>,
}

impl Mission01a {
    pub const NAME: &str = "Mission_01a";
    pub fn new(id: u32, parameters: Option<&Rc<dyn ControllersCreateParameters>>) -> Rc<Self> {
        let mission = MissionBaseBase::create(id, parameters, |base, this| Self {
            this,
            base,
            docked: Cell::new(false),
        });
        let base = mission.mission_base_base();
        base.story_state.set(StoryState::Mission01aAccepted);
        base.save_text_id.set(StringId(32000));
        mission.mission_base().heartbeat_seconds.set(1.0 / 30.0);
        Controllers::set_heartbeat_interval(
            mission.mission_base().id,
            mission.mission_base().heartbeat_seconds.get(),
        );
        base.new_state.set(MissionState::Mission01a);
        mission.docked.set(false);
        let mut ini = IniReader::new();
        ContentData::open_ini(Some("Missions\\M01a\\m01a.ini"), &mut ini);
        mission_base_ead_ini(&*mission, &mut ini);
        ini.close();
        let module = ContentModule::current();
        let mut first_visit_base = module.first_visit_base.get();
        GameApi::get_base_id(&mut first_visit_base, Some("Li01_01_Base"));
        module.first_visit_base.set(first_visit_base);
        mission
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ContentObject for Mission01a {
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

impl Mission for Mission01a {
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
            if arguments.base.base.client.get() == self.required_owner_player().client
                && arguments.base.base_2 == ContentModule::current().first_visit_base.get()
                && !self.docked.get()
            {
                self.docked.set(true);
                self.update_result();
            }
        } else if let Some(save) = message_as::<WriteSaveMessage>(message) {
            if save.client == self.required_owner_player().client
                && SessionSettings::current().saves == Saves::Slots
            {
                mission_base_on_message(self, message);
                if self.docked.get() {
                    let mut file = save.file.borrow_mut();
                    write_line(&mut file, "");
                    write_line(&mut file, "[Mission01aSave]");
                    write_line(
                        &mut file,
                        &format!("MissionStateNum = {}", { self.base.state.get().0 }),
                    );
                    write_line(&mut file, "");
                }
            }
        } else if let Some(load) = message_as::<CharacterLoadedMessage>(message) {
            if load.client == self.required_owner_player().client {
                mission_base_on_message(self, message);
                let mut ini = load.ini.borrow_mut();
                let state = ini.position();
                ini.reset();
                while ini.read_header() {
                    if !ini.is_header("Mission01aSave") {
                        continue;
                    }
                    while ini.read_value() {
                        if ini.is_value("MissionStateNum") {
                            let value = MissionState(ini.get_int(0));
                            self.base.state.set(value);
                            self.base.new_state.set(value);
                            if value != MissionState::Mission01a {
                                self.update_objectives();
                            }
                        }
                    }
                }
                ini.set_position(state);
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

impl crate::content::mission_scripts::MissionBase for Mission01a {
    fn mission_base_base(&self) -> &MissionBaseBase {
        &self.base
    }
    fn mission_base_rc(&self) -> Rc<dyn crate::content::mission_scripts::MissionBase> {
        self.rc()
    }
}
