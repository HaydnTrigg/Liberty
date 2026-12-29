use crate::LinkedList;
use crate::common::AmbientScriptDescription;
use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::Costume;
use crate::common::FormattedStringIds;
use crate::common::FormattedText;
use crate::common::IdString;
use crate::common::LootPreference;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::RoomId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::content::ContentModule;
use crate::content::ControlledObject;
use crate::content::DirectiveList;
use crate::content::GameSupport;
use crate::content::GenericMissionCreateParameters;
use crate::content::IMissionOwner;
use crate::content::MissionAmbientScene;
use crate::content::MissionCreateParameters;
use crate::content::MissionCreateParametersBase;
use crate::content::MissionKind;
use crate::content::MissionOwnerEvent;
use crate::content::MissionReputationChangeRequest;
use crate::content::MissionRtc;
use crate::content::MissionTimer;
use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::NpcShip;
use crate::content::NpcShipArchetype;
use crate::content::ReputationScale;
use crate::content::SceneActor;
use crate::content::SceneInfo;
use crate::content::SpaceNpc;
use crate::content::SpacePop;
use crate::content::StoryState;
use crate::content::VectorSet;
use crate::content::VisitedMissionState;
use crate::content::bases::BaseInfo;
use crate::content::bases::Character;
use crate::content::comms::GcsSettings;
use crate::content::directives::NpcAvoidanceDirective;
use crate::content::messages::AngerMessage;
use crate::content::messages::EncounterLaunchedMessage;
use crate::content::messages::JumpgateActivatedMessage;
use crate::content::messages::MissionStartMessage;
use crate::content::messages::MissionStartedMessage;
use crate::content::messages::NpcCreatedMessage;
use crate::content::messages::NpcSystemExitMessage;
use crate::content::messages::RumorHeardMessage;
use crate::content::messages::ShipSystemEnterMessage;
use crate::content::messages::ShipTargetMessage;
use crate::content::messages::ShipTetherMessage;
use crate::content::mission_scripts::MissionNagList;
use crate::content::mission_scripts::MissionState;
use crate::content::mission_scripts::MissionTrigger;
use crate::content::mission_scripts::MissionTriggerState;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::mission_scripts::message_as;
use crate::content::mission_scripts::message_is;
use crate::content::missions::Mission;
use crate::content::missions::MissionNavPath;
use crate::content::missions::MissionObjectiveBase;
use crate::content::missions::ObjectiveList;
use crate::content::missions::mission_destruct;
use crate::content::missions::mission_ead_ini;
use crate::content::missions::mission_end_mission;
use crate::content::missions::mission_fail;
use crate::content::missions::mission_on_message;
use crate::content::missions::mission_succeed;
use crate::content::missions::mission_update_objective_resend;
use crate::content::missions::write_line;
use crate::content::personalities::Pilots;
use crate::content::players::ContentPlayer;
use crate::content::players::PlayerShip;
use crate::content::space::NpcGroups;
use crate::content::space::ShipAttitudes;
use crate::server::ClientAudio;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::ControllersCreateParameters;
use crate::server::DialogButton;
use crate::server::DialogButtons;
use crate::server::MissionMessageType;
use crate::server::ObjectiveState;
use crate::server::Reputations;
use crate::server::Saves;
use crate::server::SessionSettings;
use crate::server::ShipAi;
use crate::server::ShipAiDirectivePriority;
use crate::server::ShipAiOperation;
use crate::server::ShipAiPersonality;
use crate::server::ShipAiPersonalityToughnessType;
use crate::server::ShipAiSetPersonalityParameters;
use crate::server::bases::Gameflow;
use crate::server::messages::AbortMissionMessage;
use crate::server::messages::BaseEnterMessage;
use crate::server::messages::BaseExitMessage;
use crate::server::messages::CharacterLoadedMessage;
use crate::server::messages::CommCompleteMessage;
use crate::server::messages::DamageMessage;
use crate::server::messages::GameflowObjectSelectedMessage;
use crate::server::messages::HeartbeatMessage;
use crate::server::messages::JumpInCompleteMessage;
use crate::server::messages::LaunchCompleteMessage;
use crate::server::messages::LoadGameMessage;
use crate::server::messages::LocationEnterMessage;
use crate::server::messages::LocationExitMessage;
use crate::server::messages::LoginMessage;
use crate::server::messages::LogoutMessage;
use crate::server::messages::ManeuverMessage;
use crate::server::messages::MissionResponseMessage;
use crate::server::messages::ObjectDestroyedMessage;
use crate::server::messages::PlayerLaunchMessage;
use crate::server::messages::PlayerLaunchedMessage;
use crate::server::messages::PopUpDialogMessage;
use crate::server::messages::RtcDoneMessage;
use crate::server::messages::ScanCargoMessage;
use crate::server::messages::ShipDestroyedMessage;
use crate::server::messages::SystemEnterMessage;
use crate::server::messages::SystemExitMessage;
use crate::server::messages::SystemLoadedMessage;
use crate::server::messages::TractoredMessage;
use crate::server::messages::TradelaneEnterMessage;
use crate::server::messages::TradelaneLeaveMessage;
use crate::server::messages::WriteSaveMessage;
use crate::server::players::Player;
use crate::server::space::SpaceObjects;
use glam::{Mat3, Vec3};
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionBaseBase {
    pub base: crate::content::missions::MissionBase,
    pub triggers: RefCell<BTreeMap<u32, Rc<MissionTrigger>>>,
    pub active_triggers: LinkedList<(u32, Rc<MissionTrigger>)>,
    pub pending_triggers: RefCell<BTreeMap<u32, u32>>,
    pub start_triggers: RefCell<BTreeMap<u32, u32>>,
    pub timers: RefCell<Vec<Rc<MissionTimer>>>,
    pub nags: Rc<MissionNagList>,
    pub nav_path: Rc<MissionNavPath>,
    pub story: Option<Rc<dyn IMissionOwner>>,
    pub state: Cell<MissionState>,
    pub new_state: Cell<MissionState>,
    pub story_state: Cell<StoryState>,
    pub save_text_id: Cell<StringId>,
    pub reputation_request: Rc<MissionReputationChangeRequest>,
    pub save_trigger: Cell<IdString>,
    pub result_text: Cell<StringId>,
    pub state_loaded: Cell<bool>,
    pub rtcs: RefCell<Vec<Rc<MissionRtc>>>,
    pub friendly_fire_excused: RefCell<Vec<String>>,
    pub room_id: Cell<RoomId>,
    pub script_time: Cell<f32>,
    pub ambient_scenes: RefCell<Vec<Rc<MissionAmbientScene>>>,
    pub player_costumes: Rc<VectorSet<Costume>>,
}

impl MissionBaseBase {
    pub const MAX_LINE_VALUES: i32 = 50;
    pub const DEFAULT_RESULT_TEXT: StringId = StringId(1);
    pub const IDS_MISSION_SUCCEEDED: StringId = StringId(1231);
    pub const IDS_MISSION_FAILED: StringId = StringId(1042);
    const IDS_ATTACKED_FRIEND: StringId = StringId(21600);
    const IDS_GUIDE_LOST: StringId = StringId(21602);
    const IDS_ATTACKED_NEUTRAL: StringId = StringId(21603);
    const IDS_REPUTATION_OFFER_TITLE: StringId = StringId(21700);
    const IDS_REPUTATION_OFFER_TEXT: StringId = StringId(21701);
    pub fn new(
        id: u32,
        parameters: Option<&Rc<dyn ControllersCreateParameters>>,
        this: Weak<dyn MissionBase>,
    ) -> Self {
        let create = mission_create_parameters_of(
            parameters.expect("A mission script needs creation parameters."),
        );
        let base = crate::content::missions::MissionBase::new(id);
        let owner: Weak<dyn Mission> = this;
        let client = create.mission_create_parameters_base().client.get();
        base.owner_client.set(client);
        *base.owner_player.borrow_mut() = ContentPlayer::find(client);
        if let Some(player) = base.owner_player.borrow().as_ref() {
            player.script_missions.borrow_mut().push(id);
        }
        Self {
            base,
            triggers: RefCell::new(BTreeMap::new()),
            active_triggers: LinkedList::new(),
            pending_triggers: RefCell::new(BTreeMap::new()),
            start_triggers: RefCell::new(BTreeMap::new()),
            timers: RefCell::new(Vec::new()),
            nags: MissionNagList::new(),
            nav_path: MissionNavPath::new(owner),
            story: create
                .mission_create_parameters_base()
                .owner
                .borrow()
                .clone(),
            state: Cell::new(MissionState::Running),
            new_state: Cell::new(MissionState::Running),
            story_state: Cell::new(StoryState::default()),
            save_text_id: Cell::new(StringId::default()),
            reputation_request: MissionReputationChangeRequest::new(),
            save_trigger: Cell::new(IdString::new()),
            result_text: Cell::new(Self::DEFAULT_RESULT_TEXT),
            state_loaded: Cell::new(false),
            rtcs: RefCell::new(Vec::new()),
            friendly_fire_excused: RefCell::new(Vec::new()),
            room_id: Cell::new(RoomId::default()),
            script_time: Cell::new(0.0),
            ambient_scenes: RefCell::new(Vec::new()),
            player_costumes: VectorSet::new(),
        }
    }
    pub fn create<T: MissionBase>(
        id: u32,
        parameters: Option<&Rc<dyn ControllersCreateParameters>>,
        make: impl FnOnce(MissionBaseBase, Weak<T>) -> T,
    ) -> Rc<T> {
        let mission = Rc::new_cyclic(|this: &Weak<T>| {
            let weak: Weak<dyn MissionBase> = this.clone();
            make(MissionBaseBase::new(id, parameters, weak), this.clone())
        });
        let client = mission.mission_base().owner_client.get();
        crate::content::missions::mission_get_player(&*mission, client);
        mission
    }
    pub fn set_mad_lib(text: &Rc<FormattedText>, ini: &mut IniReader) {
        text.destroy();
        text.zero();
        text.begin_mad_lib(StringId(ini.get_int(0) as u32));
    }
}

fn mission_create_parameters_of(
    parameters: &Rc<dyn ControllersCreateParameters>,
) -> Rc<dyn MissionCreateParameters> {
    let any = parameters.clone() as Rc<dyn Any>;
    let any = match any.downcast::<MissionCreateParametersBase>() {
        Ok(create) => return create,
        Err(any) => any,
    };
    match any.downcast::<GenericMissionCreateParameters>() {
        Ok(create) => create,
        Err(_) => panic!("Specified cast is not valid."),
    }
}

fn take_text(file: &RefCell<String>) -> String {
    std::mem::take(&mut *file.borrow_mut())
}

pub trait MissionBase: Mission {
    fn mission_base_base(&self) -> &MissionBaseBase;
    fn mission_base_rc(&self) -> Rc<dyn MissionBase>;
    fn activate_start_triggers(&self) {
        let triggers: Vec<u32> = self
            .mission_base_base()
            .start_triggers
            .borrow()
            .keys()
            .copied()
            .collect();
        for trigger in triggers {
            self.activate_trigger(trigger);
        }
    }
    fn activate_pending_trigger(&self, id: u32) {
        self.mission_base_base()
            .pending_triggers
            .borrow_mut()
            .remove(&id);
        self.activate_trigger(id);
    }
    fn reset_triggers(&self) {
        let base = self.mission_base_base();
        base.active_triggers.clear();
        let triggers: Vec<Rc<MissionTrigger>> = base.triggers.borrow().values().cloned().collect();
        for trigger in triggers {
            trigger.delete_parts();
        }
        base.triggers.borrow_mut().clear();
    }
    fn required_story(&self) -> Rc<dyn IMissionOwner> {
        self.mission_base_base()
            .story
            .clone()
            .expect("The mission has no story.")
    }
    fn start_rtc(&self, rtc: &Rc<MissionRtc>) {
        let mission = self.mission_base();
        let scene = SceneInfo::new();
        if ContentPlayer::find(mission.owner_client.get()).is_none() {
            return;
        }
        let Some(base) = self.required_owner_player().get_base() else {
            return;
        };
        let file = rtc.file.borrow().clone();
        if scene.load(&file) && base.base_2 == scene.base_2.get() {
            if scene.text.get() != StringId::None
                && NicknameId::is_null(self.required_owner_player().mission.get())
            {
                scene.text.set(scene.mission_text.get());
            }
            scene.rtc.set(GameSupport::next_serial_number());
            rtc.scene
                .set(base.start_scene(&scene, mission.owner_client.get(), mission.id));
            *rtc.info.borrow_mut() = Some(scene);
        }
    }
    fn end_rtcs(&self) {
        let mut base = None;
        if ContentPlayer::find(self.mission_base().owner_client.get()).is_some() {
            base = self.required_owner_player().get_base();
        }
        let rtcs = self.mission_base_base().rtcs.borrow().clone();
        for rtc in rtcs {
            if rtc.info.borrow().is_some() {
                if let Some(base) = &base
                    && rtc.scene.get() != -1
                {
                    base.end_scene(rtc.scene.get(), None);
                    rtc.scene.set(-1);
                }
                *rtc.info.borrow_mut() = None;
            }
        }
        self.mission_base_base().rtcs.borrow_mut().clear();
    }
    fn base_enter(&self, arguments: &Rc<BaseEnterMessage>) {
        let mission = self.mission_base();
        let base = self.mission_base_base();
        let rtcs = base.rtcs.borrow().clone();
        for rtc in rtcs {
            if rtc.scene.get() == -1 {
                self.start_rtc(&rtc);
            }
        }
        let scripts = base.ambient_scenes.borrow().clone();
        for script in scripts {
            if script.base_2.get() == arguments.base.base_2 {
                let description = AmbientScriptDescription::new();
                description.room.set(script.room.get());
                *description.name.borrow_mut() = Some(script.script());
                description.client.set(mission.owner_client.get());
                script
                    .ambient_script
                    .set(Gameflow::ambient_script_create(&description));
            }
        }
        if !base.state_loaded.get() && base.nav_path.active.get() {
            base.nav_path.plan_path();
            base.nav_path.send_path_objectives(false, false);
        } else if base.state_loaded.get() {
            self.update_objectives();
            base.state_loaded.set(false);
        }
        self.fire_event(&(arguments.clone() as Rc<dyn ControllerMessage>));
    }
    fn base_exit(&self, arguments: &Rc<BaseExitMessage>) {
        let base = self.mission_base_base();
        if let Some(info) = BaseInfo::find(arguments.base.base_2) {
            let mut rtc_index = 0;
            loop {
                let rtc = base.rtcs.borrow().get(rtc_index).cloned();
                let Some(rtc) = rtc else {
                    break;
                };
                if rtc.info.borrow().is_some() {
                    info.end_scene(rtc.scene.get(), None);
                    rtc.scene.set(-1);
                    *rtc.info.borrow_mut() = None;
                }
                if rtc.played.get() {
                    base.rtcs.borrow_mut().remove(rtc_index);
                } else {
                    rtc_index += 1;
                }
            }
        }
        let scripts = base.ambient_scenes.borrow().clone();
        for script in scripts {
            script.end_ambient_script();
        }
        self.fire_event(&(arguments.clone() as Rc<dyn ControllerMessage>));
    }
    fn select_object(&self, arguments: &Rc<GameflowObjectSelectedMessage>) {
        let mission = self.mission_base();
        let rtcs = self.mission_base_base().rtcs.borrow().clone();
        for rtc in rtcs {
            let info = rtc.info.borrow().clone();
            if !rtc.played.get()
                && !rtc.repeatable.get()
                && ContentPlayer::find(mission.owner_client.get()).is_some()
                && info
                    .as_ref()
                    .is_some_and(|info| !info.actors.borrow().is_empty())
            {
                let info = info.expect("checked");
                if let Some(base) = self.required_owner_player().get_base() {
                    let room = base.find_room(self.mission_base_base().room_id.get());
                    let mut character: Option<Rc<Character>> = None;
                    if let Some(room) = room {
                        let fixture = info.actors.borrow()[0].fixture.borrow().clone();
                        if room.find_character(&fixture, mission.owner_client.get(), &mut character)
                        {
                            let character = character.expect("The character was found.");
                            if character.handle.get() == arguments.object.get() {
                                character.set_behavior(Character::NO_BEHAVIOR);
                                rtc.played.set(true);
                            }
                        }
                    }
                }
            }
        }
        self.fire_event(&(arguments.clone() as Rc<dyn ControllerMessage>));
    }
    fn end_rtc(&self, file: &str) {
        let mission = self.mission_base();
        let rtcs = self.mission_base_base().rtcs.borrow().clone();
        for rtc in rtcs {
            if *rtc.file.borrow() == file
                && ContentPlayer::find(mission.owner_client.get()).is_some()
            {
                if let Some(base) = self.required_owner_player().get_base() {
                    let room = base.find_room(self.mission_base_base().room_id.get());
                    let mut character: Option<Rc<Character>> = None;
                    let info = rtc.info.borrow().clone();
                    if let (Some(room), Some(info)) = (room, info)
                        && !info.actors.borrow().is_empty()
                        && ContentPlayer::find(mission.owner_client.get()).is_some()
                    {
                        let fixture = info.actors.borrow()[0].fixture.borrow().clone();
                        if room.find_character(&fixture, mission.owner_client.get(), &mut character)
                        {
                            character
                                .expect("The character was found.")
                                .set_behavior(Character::NO_BEHAVIOR);
                        }
                    }
                }
                rtc.played.set(true);
            }
        }
    }
    fn location_exit(&self, arguments: &Rc<LocationExitMessage>) {
        let mission = self.mission_base();
        let base = self.mission_base_base();
        if ContentPlayer::find(mission.owner_client.get()).is_none() {
            return;
        }
        if let Some(info) = self.required_owner_player().get_base() {
            let mut keep: Vec<Rc<SceneActor>> = Vec::new();
            let rtcs = base.rtcs.borrow().clone();
            for rtc in &rtcs {
                let scene = rtc.info.borrow().clone();
                if let Some(scene) = scene
                    && !rtc.played.get()
                    && scene.location.get() == arguments.base.location
                {
                    keep.extend(scene.actors.borrow().iter().cloned());
                }
            }
            let mut rtc_index = 0;
            loop {
                let rtc = base.rtcs.borrow().get(rtc_index).cloned();
                let Some(rtc) = rtc else {
                    break;
                };
                if rtc.played.get() && rtc.info.borrow().is_some() {
                    info.end_scene(rtc.scene.get(), Some(&keep));
                    rtc.scene.set(-1);
                    *rtc.info.borrow_mut() = None;
                    base.rtcs.borrow_mut().remove(rtc_index);
                } else {
                    rtc_index += 1;
                }
            }
        }
        self.fire_event(&(arguments.clone() as Rc<dyn ControllerMessage>));
    }
    fn on_player_launched(&self, launched: &Rc<PlayerLaunchedMessage>) {
        let mission = self.mission_base();
        let base = self.mission_base_base();
        if launched.client.get() != mission.owner_client.get() {
            return;
        }
        let costumes = base.player_costumes.base.borrow().clone();
        for costume in costumes {
            Player::load_hint(mission.owner_client.get(), &costume);
        }
        self.fire_event(&(launched.clone() as Rc<dyn ControllerMessage>));
        if !base.nav_path.active.get() {
            self.update_objectives();
        } else {
            base.nav_path.plan_path();
            self.hide_objectives();
            base.nav_path.send_path_objectives(false, false);
        }
        base.state_loaded.set(false);
    }
    fn on_mission_started(&self, started: &Rc<MissionStartedMessage>) {
        let mission = self.mission_base();
        let base = self.mission_base_base();
        let started_mission = started.mission.get();
        if ContentPlayer::find(mission.owner_client.get()).is_some()
            && self.required_owner_player().ship.borrow().is_some()
            && started_mission != mission.id
        {
            let replay = MissionRtc::new();
            let mut rtc_index = 0;
            loop {
                let rtc = base.rtcs.borrow().get(rtc_index).cloned();
                let Some(rtc) = rtc else {
                    break;
                };
                let info = rtc.info.borrow().clone();
                if let Some(info) = info
                    && info.text.get() != StringId::None
                    && !rtc.played.get()
                    && let Some(owner_base) = self.required_owner_player().get_base()
                {
                    *replay.file.borrow_mut() = rtc.file.borrow().clone();
                    replay.repeatable.set(rtc.repeatable.get());
                    owner_base.end_scene(rtc.scene.get(), None);
                    rtc.scene.set(-1);
                    *rtc.info.borrow_mut() = None;
                    base.rtcs.borrow_mut().remove(rtc_index);
                    break;
                }
                rtc_index += 1;
            }
            if !replay.file.borrow().is_empty() {
                self.start_rtc(&replay);
                base.rtcs.borrow_mut().push(replay);
            }
        }
        if started_mission == 0
            && let Some(player) = self.find_player(mission.owner_client.get())
        {
            let objective = player.objectives.base.base.borrow().first().cloned();
            if let Some(objective) = objective {
                let state = objective.mission_objective_base().objective.state.get();
                objective
                    .mission_objective_base()
                    .objective
                    .state
                    .set(ObjectiveState {
                        queued: true,
                        logged: true,
                        ..state
                    });
                player.set_resending(true);
                player.send_objectives();
                player.set_resending(false);
                objective
                    .mission_objective_base()
                    .objective
                    .state
                    .set(state);
            }
        }
    }
    fn save_text_writer(&self, file: &mut String) {
        let mission = self.mission_base();
        let base = self.mission_base_base();
        let module = ContentModule::current();
        let player = self.required_owner_player();
        write_line(
            file,
            &format!(
                "mission_accepted = {}",
                if player.mission.get() == mission.id {
                    1
                } else {
                    0
                }
            ),
        );
        write_line(
            file,
            if player.attack_clamp.get() {
                "att_clamp = true"
            } else {
                "att_clamp = false"
            },
        );
        write_line(
            file,
            if player.tradelane_attacks.get() {
                "tradelane_attacks = true"
            } else {
                "tradelane_attacks = false"
            },
        );
        write_line(
            file,
            if module.scan_clamp.get() {
                "scan_clamp = true"
            } else {
                "scan_clamp = false"
            },
        );
        write_line(
            file,
            if GcsSettings::is_disabled() {
                "gcs_clamp = true"
            } else {
                "gcs_clamp = false"
            },
        );
        write_line(
            file,
            if player.hostile_clamp_on.get() {
                "hostile_clamp = true"
            } else {
                "hostile_clamp = false "
            },
        );
        write_line(
            file,
            if player.random_population.get() {
                "random_pop = true"
            } else {
                "random_pop = false"
            },
        );
        write_line(
            file,
            &format!(
                "msn_offer = {}",
                mission.mission_offer.string_id.get().0 as i32
            ),
        );
        write_line(
            file,
            &format!(
                "msn_title = {}",
                mission.mission_title.string_id.get().0 as i32
            ),
        );
        if base.nav_path.active.get() {
            base.nav_path.save(file);
        }
        if !mission.at_save_point.get() {
            let rtcs = base.rtcs.borrow().clone();
            for rtc in rtcs {
                if !rtc.played.get() {
                    write_line(
                        file,
                        &format!(
                            "rtc = {}, {}",
                            rtc.file.borrow(),
                            if rtc.repeatable.get() {
                                "true"
                            } else {
                                "false"
                            }
                        ),
                    );
                }
            }
            let scripts = base.ambient_scenes.borrow().clone();
            for script in scripts {
                write_line(
                    file,
                    &format!(
                        "ambi_scene = {}, {}, {}",
                        script.script(),
                        script.room.get(),
                        script.base_2.get()
                    ),
                );
            }
            let names = base.friendly_fire_excused.borrow().clone();
            for name in names {
                write_line(file, &format!("friendly_fire_excused = {}", name));
            }
            for (key, trigger) in base.active_triggers.values() {
                write_line(file, "");
                write_line(file, "[TriggerSave]");
                write_line(file, &format!("trigger = {}", key));
                trigger.save(file);
            }
        } else {
            write_line(file, "");
            write_line(file, "[TriggerSave]");
            write_line(file, &format!("trigger = {}", base.save_trigger.get().id));
        }
    }
    fn load_ini_reader(&self, ini: &mut IniReader) {
        let mission = self.mission_base();
        let base = self.mission_base_base();
        let mut triggers_read = false;
        let mut rtcs_read = false;
        let mut objectives_read = false;
        let mut state_read = false;
        while ini.read_header() {
            if ini.is_header("MissionState") {
                base.state_loaded.set(true);
                state_read = true;
                while ini.read_value() {
                    if ini.is_value("rtc") {
                        if !rtcs_read {
                            self.end_rtcs();
                        }
                        let rtc = MissionRtc::new();
                        *rtc.file.borrow_mut() =
                            NameLimits::cut(Some(&ini.get_string(0)), NameLimits::FILE_NAME)
                                .unwrap_or_default();
                        rtc.repeatable.set(ini.get_bool(1));
                        base.rtcs.borrow_mut().push(rtc);
                        rtcs_read = true;
                    } else if ini.is_value("ambi_scene") {
                        let script = MissionAmbientScene::new();
                        script.set_script(
                            NameLimits::cut(Some(&ini.get_string(0)), NameLimits::FILE_NAME)
                                .unwrap_or_default(),
                        );
                        script.room.set(RoomId::new(ini.get_int(1) as u32));
                        script.base_2.set(BaseId::new(ini.get_int(2) as u32));
                        base.ambient_scenes.borrow_mut().push(script);
                    } else if ini.is_value("friendly_fire_excused") {
                        base.friendly_fire_excused.borrow_mut().push(
                            NameLimits::cut(Some(&ini.get_string(0)), NameLimits::NICKNAME)
                                .unwrap_or_default(),
                        );
                    } else if ini.is_value("mission_accepted") {
                        if ini.get_bool(0)
                            && ContentPlayer::find(mission.owner_client.get()).is_some()
                        {
                            let npc = IdString::new();
                            self.required_owner_player().start_mission(
                                mission.id,
                                BaseId::default(),
                                npc,
                                false,
                                StringId::None,
                            );
                            if let Some(story) = &base.story {
                                story.mission_event(
                                    MissionOwnerEvent::State,
                                    base.story_state.get(),
                                    mission.id,
                                );
                            }
                        }
                    } else if ini.is_value("att_clamp") {
                        self.required_owner_player()
                            .attack_clamp
                            .set(ini.get_bool(0));
                    } else if ini.is_value("tradelane_attacks") {
                        self.required_owner_player()
                            .tradelane_attacks
                            .set(ini.get_bool(0));
                    } else if ini.is_value("scan_clamp") {
                        ContentModule::current().scan_clamp.set(ini.get_bool(0));
                    } else if ini.is_value("gcs_clamp") {
                        GcsSettings::set_disabled(ini.get_bool(0));
                    } else if ini.is_value("random_pop") {
                        self.required_owner_player()
                            .random_population
                            .set(ini.get_bool(0));
                    } else if ini.is_value("hostile_clamp") {
                        self.required_owner_player()
                            .hostile_clamp_on
                            .set(ini.get_bool(0));
                    } else if ini.is_value("msn_offer") {
                        if ini.get_int(0) != 0 {
                            MissionBaseBase::set_mad_lib(&mission.mission_offer, ini);
                        }
                    } else if ini.is_value("msn_title") {
                        if ini.get_int(0) != 0 {
                            MissionBaseBase::set_mad_lib(&mission.mission_title, ini);
                        }
                    } else if ini.is_value("nnpath") {
                        self.hide_objectives();
                        base.nav_path.load_path(ini);
                    }
                }
            } else if ini.is_header("TriggerSave") {
                while ini.read_value() {
                    if !ini.is_value("trigger") {
                        continue;
                    }
                    if !triggers_read {
                        base.active_triggers.clear();
                        base.start_triggers.borrow_mut().clear();
                        base.pending_triggers.borrow_mut().clear();
                    }
                    let trigger_id = ini.get_int(0) as u32;
                    base.start_triggers
                        .borrow_mut()
                        .entry(trigger_id)
                        .or_insert(trigger_id);
                    let trigger = base.triggers.borrow().get(&trigger_id).cloned();
                    if let Some(trigger) = trigger {
                        trigger.required_condition().load(ini);
                    }
                    triggers_read = true;
                }
            } else if ini.is_header("NNObjective") && state_read {
                if !objectives_read {
                    self.clear_objectives();
                    objectives_read = true;
                }
                let objectives: Rc<dyn ObjectiveList> =
                    self.required_first_player().objectives.clone();
                MissionObjectiveBase::read_mission_objectives(
                    ini,
                    Some(&self.mission_rc()),
                    &objectives,
                );
            } else if ini.is_header("BStoryMissionDone") {
                return;
            }
        }
    }
    fn get_reputation_value(&self, name: &str) -> f32 {
        if eq_ignore_case(name, "REP_HOSTILE_MAXIMUM") {
            return ReputationScale::HOSTILE_MAXIMUM;
        }
        if eq_ignore_case(name, "REP_HOSTILE_THRESHOLD") {
            return ReputationScale::HOSTILE;
        }
        if eq_ignore_case(name, "REP_NEUTRAL_HOSTILE") {
            return ReputationScale::NEUTRAL_MINIMUM;
        }
        if eq_ignore_case(name, "REP_NEUTRAL") {
            return ReputationScale::NEUTRAL;
        }
        if eq_ignore_case(name, "REP_NEUTRAL_FRIENDLY") {
            return ReputationScale::NEUTRAL_MAXIMUM;
        }
        if eq_ignore_case(name, "REP_FRIEND_THRESHOLD") {
            return ReputationScale::FRIENDLY;
        }
        if eq_ignore_case(name, "REP_FRIEND_MAXIMUM") {
            return ReputationScale::FRIENDLY_MAXIMUM;
        }
        -2.0
    }
    fn set_vibe(&self, first: ObjectId, second: ObjectId, min: f32, max: f32) {
        let attitude = ShipAttitudes::set_random_attitude(first, second, min, max);
        if let Some(ship) = self.find_ship(first)
            && (ship.npc_directives_base().formation_position.get() == 0
                || ship.npc_directives_base().leader.get() == -1)
        {
            let followers = NpcGroups::collect_followers(ship.get_leader_id());
            for follower in followers {
                ShipAttitudes::set_random_attitude(follower.get_id(), second, attitude, attitude);
            }
        }
        let mission: Rc<dyn Mission> = self.mission_rc();
        TriggerActionBase::add_solar_reputation(&mission, first);
        TriggerActionBase::add_solar_reputation(&mission, second);
    }
    fn parse_state(&self, state: &str) -> MissionState {
        if eq_ignore_case(state, "FAIL") {
            return MissionState::Failed;
        }
        if eq_ignore_case(state, "SUCCEED") {
            return MissionState::Succeeded;
        }
        if eq_ignore_case(state, "NO_STATE") {
            return MissionState::Running;
        }
        MissionState::Unknown
    }
    fn activate_trigger(&self, id: u32) {
        let base = self.mission_base_base();
        let value = base.triggers.borrow().get(&id).cloned();
        let Some(value) = value else {
            return;
        };
        if base
            .active_triggers
            .values()
            .iter()
            .any(|(key, _)| *key == id)
        {
            return;
        }
        value.activate();
        if value.state.get() == MissionTriggerState::Active && value.required_condition().test(None)
        {
            value.state.set(MissionTriggerState::Complete);
            let actions = value.actions.borrow().clone();
            for action in actions {
                action.execute();
            }
            if value.repeatable.get() {
                value.activate();
            }
        }
        if value.state.get() != MissionTriggerState::Complete {
            base.active_triggers.add_last((id, value));
        }
    }
    fn deactivate_trigger(&self, id: u32) {
        let base = self.mission_base_base();
        let mut node = base.active_triggers.first();
        while let Some(current) = node {
            let (key, trigger) = current.value();
            if key == id && trigger.state.get() != MissionTriggerState::Complete {
                trigger.state.set(MissionTriggerState::Inactive);
                base.active_triggers.remove_node(&current);
                break;
            }
            node = current.next();
        }
        base.pending_triggers.borrow_mut().remove(&id);
    }
    fn set_result(&self, state: MissionState, text: StringId) {
        mission_base_set_result(self, state, text)
    }
    fn on_friendly_fire(&self, anger: &Rc<AngerMessage>) {
        let mission = self.mission_base();
        if ContentPlayer::find(mission.owner_client.get()).is_none() {
            return;
        }
        let ship = self.required_owner_player().ship.borrow().clone();
        let Some(ship) = ship else {
            return;
        };
        if anger.player_ship.get() == ship.get_id() && anger.hostile.get() {
            let names = self
                .mission_base_base()
                .friendly_fire_excused
                .borrow()
                .clone();
            for name in names {
                if self.find_object_id(&name) == anger.object.get() {
                    return;
                }
            }
            let mut target_reputation = 0;
            let mut attacker_reputation = 0;
            let mut attitude = 0.0;
            SpaceObjects::get_reputation(anger.object.get(), &mut target_reputation);
            SpaceObjects::get_reputation(anger.player_ship.get(), &mut attacker_reputation);
            Reputations::get_attitude(target_reputation, attacker_reputation, &mut attitude);
            if attitude > ReputationScale::NEUTRAL_MAXIMUM {
                self.set_result(MissionState::Failed, MissionBaseBase::IDS_ATTACKED_FRIEND);
            } else if attitude >= ReputationScale::NEUTRAL_MINIMUM {
                self.set_result(MissionState::Failed, MissionBaseBase::IDS_ATTACKED_NEUTRAL);
            }
        }
    }
    fn update_result(&self) {
        mission_base_update_result(self)
    }
    fn fire_event(&self, message: &Rc<dyn ControllerMessage>) {
        let base = self.mission_base_base();
        let message_type = (**message).type_id();
        let mut node = base.active_triggers.first();
        while let Some(current) = node {
            let trigger = current.value().1;
            let mut completed = false;
            let listens = trigger.events.borrow().contains(&message_type);
            if listens && trigger.state.get() == MissionTriggerState::Active {
                trigger.fire(message);
                completed = trigger.state.get() == MissionTriggerState::Complete;
            }
            let next = current.next();
            if completed {
                base.active_triggers.remove_node(&current);
            }
            node = next;
        }
        loop {
            let first = base.pending_triggers.borrow().keys().next().copied();
            let Some(first) = first else {
                break;
            };
            self.activate_pending_trigger(first);
        }
        base.pending_triggers.borrow_mut().clear();
    }
    fn update_timers(&self, time: f32) {
        let base = self.mission_base_base();
        let mut timer_index = 0;
        loop {
            let timer = base.timers.borrow().get(timer_index).cloned();
            let Some(timer) = timer else {
                break;
            };
            timer.time_left.set(timer.time_left.get() - time);
            if timer.time_left.get() <= 0.0 {
                let action = timer.action.borrow().clone();
                if let Some(action) = action {
                    action.execute();
                }
                base.timers.borrow_mut().remove(timer_index);
            } else {
                timer_index += 1;
            }
        }
    }
    fn on_abort_mission(&self, abort: &Rc<AbortMissionMessage>) {
        let mission = self.mission_base();
        if ContentPlayer::find(mission.owner_client.get()).is_some()
            && abort.base.client.get() == mission.owner_client.get()
            && self.required_owner_player().mission.get() == mission.id
        {
            let text = FormattedText::new();
            text.begin_mad_lib(self.mission_base_base().result_text.get());
            Player::display_mission_message(
                mission.owner_client.get(),
                &text,
                MissionMessageType::Failed,
                true,
            );
            mission.ended.set(true);
        }
    }
    fn on_mission_response(&self, response: &Rc<MissionResponseMessage>) {
        let mission = self.mission_base();
        let base = self.mission_base_base();
        if response.accepted.get() && ContentPlayer::find(mission.owner_client.get()).is_some() {
            {
                let text = FormattedText::new();
                Player::display_mission_message(
                    mission.owner_client.get(),
                    &text,
                    MissionMessageType::Start,
                    true,
                );
            }
            self.fire_event(&(response.clone() as Rc<dyn ControllerMessage>));
            if let Some(story) = &base.story {
                story.mission_event(MissionOwnerEvent::State, base.story_state.get(), mission.id);
            }
            let current = self.required_owner_player().mission.get();
            if !NicknameId::is_null(current) && current != mission.id {
                Controllers::destroy(current);
                self.required_owner_player()
                    .end_mission(VisitedMissionState::Aborted, true);
            }
            let request = &base.reputation_request;
            request.offered.set(false);
            request.pending.set(false);
            request.system.set(SystemId::default());
            request.groups.base.borrow_mut().clear();
            self.required_owner_player().attack_clamp.set(true);
            self.required_owner_player().tradelane_attacks.set(false);
            ContentModule::current().scan_clamp.set(true);
            let npc = IdString::new();
            self.required_owner_player().start_mission(
                mission.id,
                BaseId::default(),
                npc,
                true,
                base.save_text_id.get(),
            );
        } else {
            self.fire_event(&(response.clone() as Rc<dyn ControllerMessage>));
        }
    }
    fn show_reputation_offer(&self, enter: &Rc<SystemEnterMessage>) {
        let mission = self.mission_base();
        let request = &self.mission_base_base().reputation_request;
        if request.pending.get()
            && enter.system.get() == request.system.get()
            && enter.client.get() == mission.owner_client.get()
        {
            let title = FormattedText::new();
            title.begin_mad_lib(MissionBaseBase::IDS_REPUTATION_OFFER_TITLE);
            let text = FormattedText::new();
            text.begin_mad_lib(MissionBaseBase::IDS_REPUTATION_OFFER_TEXT);
            Player::pop_up_dialog(
                mission.owner_client.get(),
                &title,
                &text,
                DialogButtons {
                    yes: true,
                    later: true,
                    ..DialogButtons::default()
                },
            );
            request.offered.set(true);
        }
    }
    fn on_system_enter(&self, enter: &Rc<SystemEnterMessage>) {
        let mission = self.mission_base();
        if enter.client.get() == mission.owner_client.get()
            && ContentPlayer::find(mission.owner_client.get()).is_some()
        {
            self.fire_event(&(enter.clone() as Rc<dyn ControllerMessage>));
            let ship = self.required_owner_player().ship.borrow().clone();
            if let Some(ship) = ship {
                let event = ShipSystemEnterMessage::new();
                event.ship.set(ship.get_id());
                if enter.from_system.get().is_valid() {
                    event.gate.set(enter.gate.get());
                } else {
                    event.gate.set(ObjectId::none());
                }
                event.system.set(enter.system.get());
                self.fire_event(&(event as Rc<dyn ControllerMessage>));
            }
        }
    }
    fn object_destroyed(&self, destroyed: &Rc<ObjectDestroyedMessage>) {
        let mission = self.mission_base();
        let base = self.mission_base_base();
        self.fire_event(&(destroyed.clone() as Rc<dyn ControllerMessage>));
        let names = base.friendly_fire_excused.borrow().clone();
        for (name_index, name) in names.iter().enumerate() {
            if self.find_object_id(name) == destroyed.object.get() {
                base.friendly_fire_excused.borrow_mut().remove(name_index);
                break;
            }
        }
        if !self.is_docked_client(mission.owner_client.get())
            && ContentPlayer::find(mission.owner_client.get()).is_some()
            && self.required_owner_player().ship.borrow().is_none()
        {
            mission.ended.set(true);
        }
    }
    fn move_player(&self, position: Vec3, range: f32) {
        let mission = self.mission_base();
        if ContentPlayer::find(mission.owner_client.get()).is_none()
            || self.required_owner_player().ship.borrow().is_none()
        {
            return;
        }
        let distance = self.owner_ship().get_position() - position;
        if distance.length_squared() > range {
            let mut location = Vec3::default();
            let mut orientation = Mat3::default();
            SpaceObjects::get_location_orientation(
                self.owner_ship().get_id(),
                &mut location,
                &mut orientation,
            );
            let system = self.owner_system().get_id();
            let ship = self.owner_ship().get_id();
            NpcGroups::relocate_ship(ship, system, position, orientation);
        }
    }
    fn set_pilot_parameters(&self, ship: Rc<NpcShip>, flees: bool) {
        let personality = ShipAiPersonality::new();
        if !ShipAi::get_personality(ship.get_id(), &personality) {
            return;
        }
        if flees {
            let pilot = ShipAiPersonality::new();
            let loaded = if ship.pilot.is_empty() {
                let archetype = NpcShipArchetype::find_by_ship(
                    ship.npc_directives_base().ship_archetype,
                    &ContentModule::current().npc_ship_archetypes.borrow(),
                );
                archetype.is_some_and(|archetype| {
                    Pilots::load_personality(archetype.pilot.get().id, &pilot)
                })
            } else {
                Pilots::load_personality(ship.pilot.id, &pilot)
            };
            if loaded {
                let job = &personality.job;
                job.flee_scene_threat_style
                    .set(pilot.job.flee_scene_threat_style.get());
                job.flee_when_hull_damaged_percent
                    .set(pilot.job.flee_when_hull_damaged_percent.get());
                job.flee_when_leader_flees_style
                    .set(pilot.job.flee_when_leader_flees_style.get());
                job.flee_no_weapons_style
                    .set(pilot.job.flee_no_weapons_style.get());
                job.scene_toughness_threshold
                    .set(pilot.job.scene_toughness_threshold.get());
                job.range_threshold.set(pilot.job.range_threshold.get());
                job.loot_preference.set(pilot.job.loot_preference.get());
            }
        } else {
            let job = &personality.job;
            job.flee_scene_threat_style
                .set(ShipAiPersonalityToughnessType::Hardest);
            job.flee_when_hull_damaged_percent.set(0.0);
            job.flee_when_leader_flees_style.set(false);
            job.flee_no_weapons_style.set(false);
            job.scene_toughness_threshold
                .set(ShipAiPersonalityToughnessType::Hardest);
            job.range_threshold.set(0);
            job.loot_preference.set(LootPreference::none());
        }
        let parameters = ShipAiSetPersonalityParameters::new();
        parameters.personality_valid.set(true);
        parameters.personality.copy_from(&personality);
        parameters
            .state_graph
            .set(ShipAi::get_state_graph_id(ship.get_id()));
        *parameters.content_callback.borrow_mut() = Some(ship.clone());
        *parameters.directive_callback.borrow_mut() = Some(ship.clone());
        ShipAi::submit_state(ship.get_id(), &(parameters as Rc<dyn ShipAiOperation>));
    }
    fn hold_player(&self) {
        let mission = self.mission_base();
        if ContentPlayer::find(mission.owner_client.get()).is_some() {
            let ship = self.required_owner_player().get_ship_id();
            if ship.is_valid() {
                SpaceObjects::set_invincible(ship, true, false, 0.0);
            }
            self.mission_base_base().nags.quiet.set(true);
            let ships: Vec<Rc<NpcShip>> = mission.npc_ships.borrow().values().cloned().collect();
            for npc in ships {
                npc.set_quiet(true);
            }
            GcsSettings::set_disabled(true);
        }
    }
    fn release_player(&self) {
        let mission = self.mission_base();
        if ContentPlayer::find(mission.owner_client.get()).is_none() {
            return;
        }
        SpaceObjects::set_invincible(self.required_owner_player().get_ship_id(), false, true, 0.0);
        self.mission_base_base().nags.quiet.set(false);
        let ships: Vec<Rc<NpcShip>> = mission.npc_ships.borrow().values().cloned().collect();
        for npc in ships {
            npc.set_quiet(false);
        }
        let ship = self.required_owner_player().ship.borrow().clone();
        if let Some(ship) = ship {
            let directives = DirectiveList::new();
            let directive = NpcAvoidanceDirective::new();
            directive.set(true);
            directives.base.borrow_mut().push(directive);
            ship.set_directives(&directives, ShipAiDirectivePriority::HoldFire);
        }
        GcsSettings::set_disabled(false);
    }
}

pub fn mission_base_ead_ini<This: MissionBase + ?Sized>(this: &This, ini: &mut IniReader) {
    mission_ead_ini(this, ini);
    ini.reset();
    let base = this.mission_base_base();
    while ini.read_header() {
        if ini.is_header("Trigger") {
            let mut nickname = IdString::new();
            while ini.read_value() {
                if ini.is_value("nickname") {
                    nickname.id = NicknameId::create(Some(&ini.value()));
                    if !base.triggers.borrow().contains_key(&nickname.id) {
                        let trigger = MissionTrigger::new(this.mission_base_rc(), nickname);
                        trigger.read(ini);
                        base.triggers
                            .borrow_mut()
                            .insert(nickname.id, trigger.clone());
                        if trigger.state.get() == MissionTriggerState::Active {
                            base.start_triggers
                                .borrow_mut()
                                .entry(nickname.id)
                                .or_insert(nickname.id);
                        }
                    }
                }
            }
        } else if ini.is_header("NPC") {
            let npc = SpaceNpc::new();
            let mut nickname = IdString::new();
            SpaceNpc::read(&mut nickname, &npc, ini);
            this.mission_base()
                .npcs
                .borrow_mut()
                .entry(nickname.id)
                .or_insert(npc);
        } else if ini.is_header("Dialog") && ini.read_value() {
            loop {
                if ini.is_value("line")
                    && eq_ignore_case(&ini.get_string(1), PlayerShip::SCRIPT_NICKNAME)
                {
                    let speaker = NameLimits::cut(Some(&ini.get_string(0)), NameLimits::NICKNAME)
                        .unwrap_or_default();
                    if let Some(costume) = this.find_costume(&speaker) {
                        base.player_costumes.add_unique(&costume);
                    }
                }
                if !ini.read_value() {
                    break;
                }
            }
        }
    }
}

pub fn mission_base_destruct<This: MissionBase + ?Sized>(this: &This) {
    let base = this.mission_base_base();
    let mission = this.mission_base();
    if let Some(player) = mission.owner_player.borrow().as_ref() {
        player
            .script_missions
            .borrow_mut()
            .retain(|&id| id != mission.id);
    }
    this.reset_triggers();
    this.end_rtcs();
    base.nags.delete_objects();
    base.friendly_fire_excused.borrow_mut().clear();
    let scripts = base.ambient_scenes.borrow().clone();
    for script in scripts {
        script.end_ambient_script();
    }
    base.ambient_scenes.borrow_mut().clear();
    base.nav_path.delete();
    mission_destruct(this);
}

pub fn mission_base_end_mission<This: MissionBase + ?Sized>(this: &This) {
    let mission = this.mission_base();
    let base = this.mission_base_base();
    base.nags.delete_objects();
    base.timers.borrow_mut().clear();
    if this.required_owner_player().get_ship_id().is_valid() {
        ShipAi::lock_maneuvers(this.required_owner_player().get_ship_id(), false);
    }
    for (_, trigger) in base.active_triggers.values() {
        trigger.required_condition().deactivate();
    }
    this.end_rtcs();
    base.friendly_fire_excused.borrow_mut().clear();
    mission.random_encounters.borrow_mut().clear();
    let module = ContentModule::current();
    module.dialogs.borrow_mut().clear();
    module.scan_clamp.set(false);
    SpacePop::clear_encounter_zones();
    if ContentPlayer::find(mission.owner_client.get()).is_some() {
        let player = this.required_owner_player();
        player.attack_clamp.set(false);
        player.tradelane_attacks.set(true);
        player.random_population.set(true);
        player.hostile_clamp_on.set(true);
        this.required_owner_player().set_dock(true, None);
        this.required_owner_player().set_trade_lanes(true, None);
        ClientAudio::cancel_music(mission.owner_client.get());
    }
    mission.invulnerables.borrow_mut().clear();
    mission.decloaked_objects.borrow_mut().clear();
    mission.marked_objects.borrow_mut().clear();
    mission_end_mission(this);
}

pub fn mission_base_on_message<This: MissionBase + ?Sized>(
    this: &This,
    message: &Rc<dyn ControllerMessage>,
) {
    let mission = this.mission_base();
    let base = this.mission_base_base();
    if ContentPlayer::find(mission.owner_client.get()).is_none() {
        return;
    }
    if let Some(heartbeat) = message_as::<HeartbeatMessage>(message) {
        base.script_time
            .set(base.script_time.get() + heartbeat.seconds);
        this.update_timers(heartbeat.seconds);
        this.fire_event(message);
        this.fire_event(&(ShipTetherMessage::new() as Rc<dyn ControllerMessage>));
        mission_on_message(this, message);
    } else if message_is::<LogoutMessage>(message) {
        this.reset_triggers();
        *mission.owner_player.borrow_mut() = ContentPlayer::find(mission.owner_client.get());
        mission_on_message(this, message);
    } else if let Some(arguments) = message_as::<BaseEnterMessage>(message) {
        if arguments.base.base.client.get() == mission.owner_client.get() {
            this.base_enter(&arguments);
        }
        mission_on_message(this, message);
    } else if let Some(arguments) = message_as::<BaseExitMessage>(message) {
        if arguments.base.base.client.get() == mission.owner_client.get() {
            this.base_exit(&arguments);
        }
        mission_on_message(this, message);
    } else if message_is::<LoginMessage>(message)
        || message_is::<SystemLoadedMessage>(message)
        || message_is::<LoadGameMessage>(message)
    {
    } else if message_is::<ScanCargoMessage>(message)
        || message_is::<CommCompleteMessage>(message)
        || message_is::<DamageMessage>(message)
        || message_is::<TradelaneEnterMessage>(message)
        || message_is::<TradelaneLeaveMessage>(message)
        || message_is::<RtcDoneMessage>(message)
        || message_is::<JumpInCompleteMessage>(message)
        || message_is::<LaunchCompleteMessage>(message)
        || message_is::<ManeuverMessage>(message)
        || message_is::<JumpgateActivatedMessage>(message)
        || message_is::<NpcSystemExitMessage>(message)
        || message_is::<EncounterLaunchedMessage>(message)
        || message_is::<RumorHeardMessage>(message)
        || message_is::<ShipTetherMessage>(message)
    {
        this.fire_event(message);
        mission_on_message(this, message);
    } else if let Some(response) = message_as::<MissionResponseMessage>(message) {
        if response.client.get() == mission.owner_client.get() && response.id.get() == mission.id {
            this.on_mission_response(&response);
        }
        mission_on_message(this, message);
    } else if let Some(values) = message_as::<PopUpDialogMessage>(message) {
        if values.client.get() == mission.owner_client.get() {
            let request = &base.reputation_request;
            if request.offered.get() {
                if values.button.get() == DialogButton::Yes {
                    let mut reputation = -1;
                    Player::get_reputation(mission.owner_client.get(), &mut reputation);
                    let groups = request.groups.base.borrow().clone();
                    for group in groups {
                        Reputations::set_reputation(reputation, group, ReputationScale::FRIENDLY);
                    }
                    request.pending.set(false);
                }
                request.offered.set(false);
            }
            this.fire_event(message);
        }
        mission_on_message(this, message);
    } else if let Some(destroyed) = message_as::<ObjectDestroyedMessage>(message) {
        this.object_destroyed(&destroyed);
        mission_on_message(this, message);
    } else if message_is::<TractoredMessage>(message) {
        this.fire_event(message);
        mission_on_message(this, message);
    } else if let Some(exit) = message_as::<SystemExitMessage>(message) {
        if exit.client.get() == mission.owner_client.get() {
            this.fire_event(message);
        }
        mission_on_message(this, message);
    } else if let Some(launch) = message_as::<PlayerLaunchMessage>(message) {
        if launch.client.get() == mission.owner_client.get() {
            this.fire_event(message);
        }
        mission_on_message(this, message);
    } else if let Some(arguments) = message_as::<LocationEnterMessage>(message) {
        if mission.owner_client.get() == arguments.base.base.client.get()
            && ContentPlayer::find(mission.owner_client.get()).is_some()
        {
            if this.required_owner_player().get_base().is_some() {
                base.room_id.set(arguments.base.location);
            }
            this.fire_event(message);
        }
        mission_on_message(this, message);
    } else if let Some(arguments) = message_as::<LocationExitMessage>(message) {
        if mission.owner_client.get() == arguments.base.base.client.get() {
            this.location_exit(&arguments);
        }
        mission_on_message(this, message);
    } else if let Some(arguments) = message_as::<GameflowObjectSelectedMessage>(message) {
        if mission.owner_client.get() == arguments.base.client.get() {
            this.select_object(&arguments);
        }
        mission_on_message(this, message);
    } else if let Some(enter) = message_as::<SystemEnterMessage>(message) {
        mission_on_message(this, message);
        this.on_system_enter(&enter);
        this.show_reputation_offer(&enter);
    } else if let Some(save_data) = message_as::<WriteSaveMessage>(message) {
        if save_data.client == mission.owner_client.get()
            && SessionSettings::current().saves == Saves::Slots
        {
            let mut file = take_text(&save_data.file);
            write_line(&mut file, "");
            write_line(&mut file, "[MissionState]");
            this.save_text_writer(&mut file);
            *save_data.file.borrow_mut() = file;
            mission_on_message(this, message);
            let mut file = take_text(&save_data.file);
            write_line(&mut file, "");
            write_line(&mut file, "[BStoryMissionDone]");
            *save_data.file.borrow_mut() = file;
            mission.at_save_point.set(false);
        }
    } else if let Some(load_data) = message_as::<CharacterLoadedMessage>(message) {
        *mission.owner_player.borrow_mut() = ContentPlayer::find(mission.owner_client.get());
        if mission.owner_player.borrow().is_none() {
            mission.ended.set(true);
            this.set_client(ClientId::default());
        } else if load_data.client == mission.owner_client.get() {
            let mut ini = load_data.ini.borrow_mut();
            let state = ini.position();
            ini.reset();
            this.load_ini_reader(&mut ini);
            ini.set_position(state);
        }
        if ContentPlayer::find(mission.owner_client.get()).is_some() {
            mission_on_message(this, message);
        }
    } else if let Some(launched) = message_as::<PlayerLaunchedMessage>(message) {
        mission_on_message(this, message);
        if launched.client.get() == mission.owner_client.get() {
            this.on_player_launched(&launched);
        }
    } else if let Some(destroyed) = message_as::<ShipDestroyedMessage>(message) {
        mission_on_message(this, message);
        if destroyed.client.get() == mission.owner_client.get() {
            this.fire_event(message);
        }
    } else if let Some(abort) = message_as::<AbortMissionMessage>(message) {
        mission_on_message(this, message);
        this.on_abort_mission(&abort);
    } else if message_is::<MissionStartMessage>(message) {
        this.activate_start_triggers();
    } else if let Some(started) = message_as::<MissionStartedMessage>(message) {
        this.on_mission_started(&started);
        mission_on_message(this, message);
    } else if let Some(created) = message_as::<NpcCreatedMessage>(message) {
        let ship = created.ship.clone();
        if ship.npc_directives_base().controller == mission.id {
            this.add_ship(&ship);
            this.set_pilot_parameters(ship, false);
            this.fire_event(message);
        }
        mission_on_message(this, message);
    } else if let Some(target) = message_as::<ShipTargetMessage>(message) {
        if target.target.get() == FormattedStringIds::IDS_SPACE {
            base.result_text.set(MissionBaseBase::IDS_GUIDE_LOST);
        } else {
            base.result_text.set(target.target.get());
        }
        mission_on_message(this, message);
    } else if let Some(anger) = message_as::<AngerMessage>(message) {
        if ContentPlayer::find(mission.owner_client.get()).is_some()
            && this.required_owner_player().mission.get() == mission.id
        {
            this.on_friendly_fire(&anger);
        }
    } else {
        mission_on_message(this, message);
    }
    if !mission.ended.get() {
        if !base.state_loaded.get()
            && base.nav_path.active.get()
            && (this.required_owner_player().mission.get() == mission.id
                || NicknameId::is_null(this.required_owner_player().mission.get()))
        {
            base.nav_path.handle_message(message);
        }
        base.nags.handle_message(message);
    }
    this.update_result();
}

pub fn mission_base_set_result<This: MissionBase + ?Sized>(
    this: &This,
    state: MissionState,
    text: StringId,
) {
    let base = this.mission_base_base();
    base.new_state.set(state);
    base.result_text.set(text);
}

pub fn mission_base_succeed<This: MissionBase + ?Sized>(this: &This) {
    let mission = this.mission_base();
    let base = this.mission_base_base();
    if base.result_text.get() != StringId::None
        && ContentPlayer::find(mission.owner_client.get()).is_some()
    {
        if base.result_text.get() == MissionBaseBase::DEFAULT_RESULT_TEXT {
            base.result_text.set(MissionBaseBase::IDS_MISSION_SUCCEEDED);
        }
        let text = FormattedText::new();
        text.begin_mad_lib(base.result_text.get());
        Player::display_mission_message(
            mission.owner_client.get(),
            &text,
            MissionMessageType::Succeeded,
            true,
        );
        this.required_owner_player()
            .add_rm_completed(MissionKind::Story);
        this.reset_solars();
    }
    mission_succeed(this);
}

pub fn mission_base_fail<This: MissionBase + ?Sized>(this: &This) {
    let mission = this.mission_base();
    let base = this.mission_base_base();
    if base.result_text.get() == MissionBaseBase::DEFAULT_RESULT_TEXT {
        base.result_text.set(MissionBaseBase::IDS_MISSION_FAILED);
    }
    let text = FormattedText::new();
    text.begin_mad_lib(base.result_text.get());
    Player::display_mission_message(
        mission.owner_client.get(),
        &text,
        MissionMessageType::Failed,
        true,
    );
    let ships: Vec<Rc<NpcShip>> = mission.npc_ships.borrow().values().cloned().collect();
    for ship in ships {
        ship.set_quiet(true);
    }
    this.reset_solars();
    mission_fail(this);
}

pub fn mission_base_update_result<This: MissionBase + ?Sized>(this: &This) {
    let mission = this.mission_base();
    let base = this.mission_base_base();
    if base.new_state.get() == base.state.get() {
        return;
    }
    base.state.set(base.new_state.get());
    if base.state.get() == MissionState::Failed {
        this.fail();
    } else if base.state.get() == MissionState::Succeeded {
        this.succeed();
        if let Some(story) = &base.story {
            story.mission_event(MissionOwnerEvent::End, base.story_state.get(), mission.id);
        }
    }
}

pub fn mission_base_update_objective_resend<This: MissionBase + ?Sized>(
    this: &This,
    message: &Rc<dyn ControllerMessage>,
) {
    if this.mission_base_base().nav_path.active.get() {
        return;
    }
    mission_update_objective_resend(this, message);
}

pub fn mission_base_on_ship_system_enter<This: MissionBase + ?Sized>(
    this: &This,
    message: &Rc<ShipSystemEnterMessage>,
) {
    this.fire_event(&(message.clone() as Rc<dyn ControllerMessage>));
}
