use crate::common::FormattedText;
use crate::common::StringId;
use crate::content::ContentObject;
use crate::content::ContentObjectBase;
use crate::content::StoryState;
use crate::content::messages::ShipSystemEnterMessage;
use crate::content::mission_scripts::MissionBaseBase;
use crate::content::mission_scripts::mission_base_succeed;
use crate::content::missions::Mission;
use crate::content::missions::MissionBase;
use crate::content::missions::StoryMissionInfo;
use crate::content::missions::StoryMissions;
use crate::server::ControllerMessage;
use crate::server::ControllersCreateParameters;
use crate::server::MissionMessageType;
use crate::server::players::Player;
use liberty_files::ini::IniReader;
use std::rc::Rc;
use std::rc::Weak;

pub struct Mission13 {
    pub this: Weak<Self>,
    pub base: MissionBaseBase,
}

impl Mission13 {
    pub const NAME: &str = "Mission_13";
    pub fn new(id: u32, parameters: Option<&Rc<dyn ControllersCreateParameters>>) -> Rc<Self> {
        let mission = MissionBaseBase::create(id, parameters, |base, this| Self { this, base });
        let info = Rc::new_cyclic(|this| StoryMissionInfo {
            this: this.clone(),
            story_state: StoryState::Mission13Accepted,
            save_text_id: StringId(33300),
            script_file: "Missions\\M13\\m13.ini".to_string(),
        });
        StoryMissions::start_story_mission(
            &(mission.clone() as Rc<dyn crate::content::mission_scripts::MissionBase>),
            &info,
        );
        mission
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ContentObject for Mission13 {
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

impl Mission for Mission13 {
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
        crate::content::mission_scripts::mission_base_on_message(self, message)
    }
    fn update_objective_resend(&self, message: &Rc<dyn ControllerMessage>) {
        crate::content::mission_scripts::mission_base_update_objective_resend(self, message)
    }
    fn end_mission(&self) {
        crate::content::mission_scripts::mission_base_end_mission(self)
    }
    fn succeed(&self) {
        let client = self.mission_base().owner_client.get();
        mission_base_succeed(self);
        let text = FormattedText::new();
        text.begin_mad_lib(StoryMissions::IDS_STORY_COMPLETE);
        Player::display_mission_message(client, &text, MissionMessageType::ObjectiveHistory, true);
    }
    fn fail(&self) {
        crate::content::mission_scripts::mission_base_fail(self)
    }
    fn read_ini(&self, ini: &mut IniReader) {
        crate::content::mission_scripts::mission_base_ead_ini(self, ini)
    }
}

impl crate::content::mission_scripts::MissionBase for Mission13 {
    fn mission_base_base(&self) -> &MissionBaseBase {
        &self.base
    }
    fn mission_base_rc(&self) -> Rc<dyn crate::content::mission_scripts::MissionBase> {
        self.rc()
    }
}
