use crate::common::ClientId;
use crate::common::NicknameId;
use crate::common::ReputationGroupId;
use crate::content::ContentModule;
use crate::content::ContentObject;
use crate::content::ContentObjectBase;
use crate::content::GenericMission;
use crate::content::GenericMissionCreateParameters;
use crate::content::IMissionOwner;
use crate::content::MissionCreateParameters;
use crate::content::MissionCreateParametersBase;
use crate::content::MissionOwnerEvent;
use crate::content::NameLimits;
use crate::content::StoryState;
use crate::content::messages::MissionStartMessage;
use crate::content::messages::MissionStartedMessage;
use crate::content::players::ContentPlayer;
use crate::content::players::format_fixed_6;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::ControllersCreateParameters;
use crate::server::ControllersPriority;
use crate::server::Reputations;
use crate::server::messages::CharacterLoadedMessage;
use crate::server::messages::ClientMessage;
use crate::server::messages::PlayerChangedMessage;
use crate::server::messages::ShipChangedMessage;
use crate::server::messages::WriteSaveMessage;
use crate::server::players::Player;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct Story {
    pub this: Weak<Self>,
    pub base: ContentObjectBase,
    pub id: u32,
    pub client: ClientId,
    pub state: Cell<StoryState>,
    pub next_worth: Cell<f32>,
    pub ship_bought: Cell<bool>,
    pub mission: RefCell<String>,
}

impl Story {
    pub const NAME: &str = "Story";
    pub const KEY_STORY_INFO: &str = "StoryInfo";
    const KEY_SHIP_BOUGHT: &str = "ship_bought";
    const KEY_MISSION: &str = "Mission";
    const KEY_MISSION_NUMBER: &str = "MissionNum";
    const KEY_DELTA_WORTH: &str = "delta_worth";
    const NO_MISSION: &str = "No_Mission";
    const NO_WORTH: f32 = -1.0;
    const BOUNTY_HUNTER_PENALTY: f32 = -0.2;
    pub fn new(id: u32, parameters: &Rc<dyn ControllersCreateParameters>) -> Rc<Self> {
        let client = mission_create_parameters(parameters)
            .mission_create_parameters_base()
            .client
            .get();
        let story = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ContentObjectBase::new(),
            id,
            client,
            state: Cell::new(StoryState::default()),
            next_worth: Cell::new(0.0),
            ship_bought: Cell::new(false),
            mission: RefCell::new(String::new()),
        });
        story.set_state(StoryState::Base0Rank, false);
        story.next_worth.set(Story::NO_WORTH);
        story.ship_bought.set(false);
        story.set_mission(Story::NO_MISSION.to_string());
        Player::set_money_needed_to_next_rank(story.client, 0);
        Controllers::set_heartbeat_interval(story.id, 5.0);
        story
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn mission(&self) -> String {
        self.mission.borrow().clone()
    }
    pub fn set_mission(&self, value: String) {
        *self.mission.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::SHORT_NAME).unwrap_or_default();
    }
    pub fn check_next_mission(&self) {
        let player = ContentPlayer::find(self.client);
        let Some(player) = player else {
            return;
        };
        if player.get_worth() < self.next_worth.get() || !NicknameId::is_null(player.mission.get())
        {
            return;
        }

        match self.state.get() {
            StoryState::Freetime0102 => {
                self.start_mission(StoryState::Mission02Loaded, "Mission_02".to_string())
            }
            StoryState::Freetime0203 => {
                self.start_mission(StoryState::Mission03Loaded, "Mission_03".to_string())
            }
            StoryState::Freetime0304 => {
                self.start_mission(StoryState::Mission04Loaded, "Mission_04".to_string())
            }
            StoryState::Freetime0405 => {
                self.start_mission(StoryState::Mission05Loaded, "Mission_05".to_string())
            }
            StoryState::Freetime0506 => {
                self.start_mission(StoryState::Mission06Loaded, "Mission_06".to_string())
            }
            StoryState::Freetime0607 => {
                self.start_mission(StoryState::Mission07Loaded, "Mission_07".to_string())
            }
            StoryState::Freetime0708 => {
                self.start_mission(StoryState::Mission08Loaded, "Mission_08".to_string())
            }
            StoryState::Freetime0809 => {
                self.start_mission(StoryState::Mission09Loaded, "Mission_09".to_string())
            }
            StoryState::Freetime0910 => {
                self.start_mission(StoryState::Mission10Loaded, "Mission_10".to_string())
            }
            StoryState::Freetime1011 => {
                self.start_mission(StoryState::Mission11Loaded, "Mission_11".to_string())
            }
            StoryState::Freetime1112 => {
                self.start_mission(StoryState::Mission12Loaded, "Mission_12".to_string())
            }
            StoryState::Freetime1213 => {
                self.start_mission(StoryState::Mission13Loaded, "Mission_13".to_string())
            }
            _ => {}
        }
    }
    pub fn save(&self, file: &mut String) {
        file.push_str(&format!("[{}]\r\n", Story::KEY_STORY_INFO));
        file.push_str(&format!(
            "{} = {}\r\n",
            Story::KEY_SHIP_BOUGHT,
            if self.ship_bought.get() {
                "true"
            } else {
                "false"
            }
        ));

        if self.state.get() != StoryState::Base0Rank
            || !eq_ignore_case(&self.mission(), Story::NO_MISSION)
        {
            file.push_str(&format!("{} = {}\r\n", Story::KEY_MISSION, self.mission()));
            file.push_str(&format!(
                "{} = {}\r\n",
                Story::KEY_MISSION_NUMBER,
                self.state.get().0
            ));
            file.push_str(&format!(
                "{} = {}\r\n",
                Story::KEY_DELTA_WORTH,
                format_fixed_6(self.next_worth.get())
            ));
        }
    }
    pub fn load(&self, ini: &mut IniReader) {
        let position = ini.position();
        ini.reset();

        self.set_state(StoryState::Base0Rank, false);

        while ini.read_header() {
            if !ini.is_header(Story::KEY_STORY_INFO) {
                continue;
            }

            while ini.read_value() {
                if ini.is_value(Story::KEY_MISSION) {
                    self.set_mission(ini.get_string(0));
                    if !eq_ignore_case(&self.mission(), Story::NO_MISSION) {
                        let parameters = GenericMissionCreateParameters::new();
                        if eq_ignore_case(&self.mission(), GenericMission::NAME) {
                            parameters.set_file(ini.get_string(1));
                        }
                        *parameters.base.owner.borrow_mut() = Some(self.rc());
                        parameters.base.client.set(self.client);
                        ContentModule::current().mission.set(Story::create_mission(
                            &self.mission(),
                            &(parameters as Rc<dyn MissionCreateParameters>),
                            ControllersPriority::PriorityNormal,
                        ));
                    }
                } else if ini.is_value(Story::KEY_MISSION_NUMBER) {
                    self.set_state(StoryState(ini.get_int(0)), false);

                    let mission = ContentModule::current().mission.get();
                    if !NicknameId::is_null(mission) {
                        let reader = std::mem::take(ini);
                        let message = CharacterLoadedMessage::new(self.client, reader);
                        Controllers::send_message(
                            mission,
                            &(message.clone() as Rc<dyn ControllerMessage>),
                        );
                        *ini = std::mem::take(&mut *message.ini.borrow_mut());
                        Controllers::send_message(
                            mission,
                            &(MissionStartMessage::new() as Rc<dyn ControllerMessage>),
                        );
                    }
                } else if ini.is_value(Story::KEY_DELTA_WORTH) {
                    self.next_worth.set(ini.get_float(0));
                    Player::set_money_needed_to_next_rank(
                        self.client,
                        FloatConversion::float_to_int(self.next_worth.get()),
                    );
                } else if ini.is_value(Story::KEY_SHIP_BOUGHT) {
                    self.ship_bought.set(ini.get_bool(0));
                }
            }
        }

        ini.set_position(position);
    }
    pub fn start_mission(&self, state: StoryState, name: String) {
        self.set_mission(name);
        self.next_worth.set(Story::NO_WORTH);
        Player::set_money_needed_to_next_rank(self.client, 0);
        self.set_state(state, true);

        let parameters = MissionCreateParametersBase::new_rc();
        *parameters.owner.borrow_mut() = Some(self.rc());
        parameters.client.set(self.client);
        let module = ContentModule::current();
        module.mission.set(Story::create_mission(
            &self.mission(),
            &(parameters as Rc<dyn MissionCreateParameters>),
            ControllersPriority::PriorityAboveNormal,
        ));
        Controllers::send_message(
            module.mission.get(),
            &(MissionStartMessage::new() as Rc<dyn ControllerMessage>),
        );
    }
    pub fn end_mission(&self, mission: u32, state: StoryState) {
        self.set_mission(Story::NO_MISSION.to_string());
        Controllers::destroy(mission);
        self.set_state(state, true);

        let Some(player) = ContentPlayer::find(self.client) else {
            return;
        };

        if state != StoryState::End {
            self.next_worth
                .set(player.get_worth() + Story::get_worth_delta(state));
            Player::set_money_needed_to_next_rank(
                self.client,
                FloatConversion::float_to_int(self.next_worth.get()),
            );
        } else {
            player.update_rank();
        }
    }
    pub fn set_state(&self, state: StoryState, advance: bool) {
        self.state.set(state);

        if let Some(player) = ContentPlayer::find(self.client) {
            player.set_mission_state(state, advance);
        }
    }
    pub fn set_ship_bought(&self) {
        self.ship_bought.set(true);

        let mut reputation = -1;
        Player::get_reputation(self.client, &mut reputation);
        let mut group = ReputationGroupId::none();
        Reputations::get_reputation_group(&mut group, Some("gd_bh_grp"));
        Reputations::set_reputation(reputation, group, Story::BOUNTY_HUNTER_PENALTY);
    }
    fn get_worth_delta(state: StoryState) -> f32 {
        match state {
            StoryState::Freetime0102 => 3500.0,
            StoryState::Freetime0203 => 5200.0,
            StoryState::Freetime0304 => 7000.0,
            StoryState::Freetime0405 => 10000.0,
            StoryState::Freetime0506 => 16000.0,
            StoryState::Freetime0708 => 36000.0,
            StoryState::Freetime0809 => 30000.0,
            _ => 0.0,
        }
    }
    fn create_mission(
        name: &str,
        parameters: &Rc<dyn MissionCreateParameters>,
        priority: ControllersPriority,
    ) -> u32 {
        Controllers::create(
            "Content.dll",
            Some(name),
            Some(&(parameters.clone() as Rc<dyn ControllersCreateParameters>)),
            priority,
        )
    }
}

fn mission_create_parameters(
    parameters: &Rc<dyn ControllersCreateParameters>,
) -> Rc<dyn MissionCreateParameters> {
    let any = parameters.clone() as Rc<dyn Any>;
    let any = match any.downcast::<MissionCreateParametersBase>() {
        Ok(parameters) => return parameters,
        Err(any) => any,
    };
    match any.downcast::<GenericMissionCreateParameters>() {
        Ok(parameters) => parameters,
        Err(_) => panic!("Specified cast is not valid."),
    }
}

impl ContentObject for Story {
    fn content_object_base(&self) -> &ContentObjectBase {
        &self.base
    }
    fn content_object_rc(&self) -> Rc<dyn ContentObject> {
        self.rc()
    }
    fn handle_message(&self, message: &Rc<dyn ControllerMessage>) {
        let any = message.clone() as Rc<dyn Any>;
        if let Some(changed) = any.downcast_ref::<PlayerChangedMessage>() {
            if self.next_worth.get() != Story::NO_WORTH
                && self.state.get() != StoryState::End
                && self.client == changed.client_message_base().client.get()
            {
                self.check_next_mission();
            }
        } else if let Some(save_data) = any.downcast_ref::<WriteSaveMessage>() {
            if save_data.client == self.client {
                self.save(&mut save_data.file.borrow_mut());
            }
        } else if let Some(load_data) = any.downcast_ref::<CharacterLoadedMessage>() {
            if load_data.client == self.client {
                self.load(&mut load_data.ini.borrow_mut());
            }
        } else if let Some(ship) = any.downcast_ref::<ShipChangedMessage>() {
            if ContentPlayer::find(self.client).is_some()
                && self.state.get() >= StoryState::Freetime0405
                && self.state.get() < StoryState::Mission07Accepted
                && self.client == ship.client_message_base().client.get()
                && !self.ship_bought.get()
            {
                self.set_ship_bought();
            }
        } else if let Some(arguments) = any.downcast_ref::<MissionStartedMessage>()
            && self.next_worth.get() != Story::NO_WORTH
            && self.state.get() != StoryState::End
            && arguments.client_message_base().client.get() == self.client
            && NicknameId::is_null(arguments.mission.get())
        {
            self.check_next_mission();
        }
    }
}

impl IMissionOwner for Story {
    fn mission_event(&self, event: MissionOwnerEvent, state: StoryState, mission: u32) {
        match event {
            MissionOwnerEvent::State => {
                self.set_state(state, true);
                if state == StoryState::Mission07Accepted {
                    self.set_ship_bought();
                }
            }
            MissionOwnerEvent::End => match state {
                StoryState::Mission01aAccepted => {
                    Controllers::destroy(mission);
                    self.set_state(StoryState::Mission01bLoaded, true);
                    self.set_state(StoryState::Mission01bAccepted, true);
                    self.set_mission("Mission_01b".to_string());

                    let parameters = MissionCreateParametersBase::new_rc();
                    *parameters.owner.borrow_mut() = Some(self.rc());
                    parameters.client.set(self.client);
                    let module = ContentModule::current();
                    module.mission.set(Story::create_mission(
                        &self.mission(),
                        &(parameters as Rc<dyn MissionCreateParameters>),
                        ControllersPriority::PriorityAboveNormal,
                    ));
                    Controllers::send_message(
                        module.mission.get(),
                        &(MissionStartMessage::new() as Rc<dyn ControllerMessage>),
                    );
                }
                StoryState::Mission01bAccepted => {
                    self.end_mission(mission, StoryState::Freetime0102)
                }
                StoryState::Mission02Accepted => {
                    self.end_mission(mission, StoryState::Freetime0203)
                }
                StoryState::Mission03Accepted => {
                    self.end_mission(mission, StoryState::Freetime0304)
                }
                StoryState::Mission04Accepted => {
                    self.end_mission(mission, StoryState::Freetime0405)
                }
                StoryState::Mission05Accepted => {
                    self.end_mission(mission, StoryState::Freetime0506)
                }
                StoryState::Mission06Accepted => {
                    self.end_mission(mission, StoryState::Freetime0607);
                    self.start_mission(StoryState::Mission07Loaded, "Mission_07".to_string());
                }
                StoryState::Mission07Accepted => {
                    self.end_mission(mission, StoryState::Freetime0708)
                }
                StoryState::Mission08Accepted => {
                    self.end_mission(mission, StoryState::Freetime0809)
                }
                StoryState::Mission09Accepted => {
                    self.end_mission(mission, StoryState::Freetime0910);
                    self.start_mission(StoryState::Mission10Loaded, "Mission_10".to_string());
                }
                StoryState::Mission10Accepted => {
                    self.end_mission(mission, StoryState::Freetime1011);
                    self.start_mission(StoryState::Mission11Loaded, "Mission_11".to_string());
                }
                StoryState::Mission11Accepted => {
                    self.end_mission(mission, StoryState::Freetime1112);
                    self.start_mission(StoryState::Mission12Loaded, "Mission_12".to_string());
                }
                StoryState::Mission12Accepted => {
                    self.end_mission(mission, StoryState::Freetime1213);
                    self.start_mission(StoryState::Mission13Loaded, "Mission_13".to_string());
                }
                StoryState::Mission13Accepted => self.end_mission(mission, StoryState::End),
                _ => {}
            },
        }
    }
}
