use crate::common::ClientId;
use crate::common::FormattedStringIds;
use crate::common::FormattedText;
use crate::common::IMessageHandler;
use crate::common::IStateMachine;
use crate::common::IStateMachineGroup;
use crate::common::IStateMachineMessageHandler;
use crate::common::MessageHandlerState;
use crate::common::SmMessageScope;
use crate::common::StateMachineEvent;
use crate::common::StateMachineGroupState;
use crate::common::StateMachineMessage;
use crate::common::StateMachineMessageBase;
use crate::common::StateMachineState;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::TimeoutStateMessage;
use crate::content::ContentModule;
use crate::content::ContentObject;
use crate::content::ContentObjectBase;
use crate::content::CountedReference;
use crate::content::MissionFailureReason;
use crate::content::StateMachineEvents;
use crate::content::VectorSet;
use crate::content::encounters::BattleEncounter;
use crate::content::encounters::EncounterDoneMessage;
use crate::content::encounters::EncounterEventMessage;
use crate::content::encounters::EncounterGroup;
use crate::content::encounters::EncounterGroupBase;
use crate::content::encounters::EncounterStartMessage;
use crate::content::encounters::EncounterStartedMessage;
use crate::content::encounters::EncounterTimerMessage;
use crate::content::mission_scripts::message_as;
use crate::content::mission_scripts::message_is;
use crate::content::missions::Mission;
use crate::content::missions::MissionBase;
use crate::content::missions::MissionPlayer;
use crate::content::missions::mission_end_mission;
use crate::content::random_missions::DestroyMissionInfo;
use crate::content::random_missions::RandomMission;
use crate::content::random_missions::RandomMissionBase;
use crate::content::random_missions::RandomMissionInfo;
use crate::content::random_missions::random_mission_destruct;
use crate::content::random_missions::random_mission_handle_event;
use crate::content::random_missions::random_mission_mission_failed;
use crate::content::random_missions::random_mission_player_failed;
use crate::content::random_missions::random_mission_succeed;
use crate::content::systems::SystemInfo;
use crate::server::ConnectionType;
use crate::server::ControllerMessage;
use crate::server::ControllersCreateParameters;
use crate::server::MissionMessageType;
use crate::server::Saves;
use crate::server::SessionSettings;
use crate::server::messages::GroupMemberRemovedMessage;
use crate::server::messages::HeartbeatMessage;
use crate::server::messages::ObjectDestroyedMessage;
use crate::server::messages::WriteSaveMessage;
use crate::server::players::Player;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct DestroyMission {
    pub this: Weak<Self>,
    pub base: RandomMissionBase,
    pub info: Rc<CountedReference<DestroyMissionInfo>>,
    pub system: RefCell<Option<Rc<SystemInfo>>>,
    pub pending_machines: Rc<VectorSet<u32>>,
    pub starting_machines: Rc<VectorSet<u32>>,
    pub running_machines: Rc<VectorSet<u32>>,
}

impl DestroyMission {
    pub const NAME: &str = "DestroyMission";
    pub const START_DELAY: f32 = 1.1;
    pub const NEXT_ENCOUNTER_DELAY: f32 = 0.01;
    pub fn new(id: u32, parameters: Option<&Rc<dyn ControllersCreateParameters>>) -> Rc<Self> {
        let mission = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RandomMissionBase::new(id, parameters),
            info: CountedReference::new(),
            system: RefCell::new(None),
            pending_machines: VectorSet::new(),
            starting_machines: VectorSet::new(),
            running_machines: VectorSet::new(),
        });
        let random: Rc<dyn RandomMission> = mission.clone();
        RandomMissionBase::construct(&random);
        let info = parameters.map(|parameters| {
            (parameters.clone() as Rc<dyn Any>)
                .downcast::<DestroyMissionInfo>()
                .unwrap_or_else(|_| panic!("Specified cast is not valid."))
        });
        mission.info.copy_from_other(info);
        *mission.system.borrow_mut() = SystemInfo::get(mission.info.required().base.system.get());
        let first = mission.info.required().encounters.borrow()[0].clone();
        mission.base.base.mission_type.set(
            first
                .required()
                .encounter_description_base()
                .mission_type
                .get(),
        );
        mission.start();
        mission
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn system(&self) -> Rc<SystemInfo> {
        self.system
            .borrow()
            .clone()
            .expect("The mission's system is not known.")
    }
    pub fn set_system(&self, value: Rc<SystemInfo>) {
        *self.system.borrow_mut() = Some(value);
    }
    fn set_state_state(&self, state: DestroyMissionState) {
        self.set_state_i32(state.0);
    }
    fn handle_event_state_machine_event_state(
        &self,
        event: &Rc<dyn StateMachineEvent>,
        state: DestroyMissionState,
    ) -> bool {
        match state {
            DestroyMissionState::StateAny => {}
            DestroyMissionState::StateStart => {
                if StateMachineEvents::is_enter_event(event) {
                    let mission = &self.base.base;
                    mission.mission_title.clear();
                    mission.mission_offer.clear();
                    let first = self.info.required().encounters.borrow()[0].clone();
                    let kind = first
                        .required()
                        .encounter_description_base()
                        .mission_type
                        .get();
                    mission.mission_title.begin_mad_lib(StringId(
                        FormattedStringIds::IDS_MISSION_TITLE
                            .0
                            .wrapping_add(kind.0 as u32),
                    ));
                    mission
                        .mission_offer
                        .copy_from(&self.info.required().base.text);
                    let timeout: Rc<dyn StateMachineMessage> = TimeoutStateMessage::new();
                    self.send_delayed_message_to_self(
                        &timeout,
                        Self::START_DELAY,
                        SmMessageScope::CurrentState,
                        0,
                    );
                    return true;
                }
                if StateMachineEvents::get_state_message::<TimeoutStateMessage>(
                    event,
                    self.get_state(),
                )
                .is_some()
                {
                    self.set_state_state(DestroyMissionState::StateMakeEncounters);
                    return true;
                }
                return false;
            }
            DestroyMissionState::StateMakeEncounters => {
                if StateMachineEvents::is_enter_event(event) {
                    self.start_encounters();
                    self.start_next_encounter();
                    return true;
                }
                return false;
            }
            DestroyMissionState::StateRunning => {
                if let Some(failed) = StateMachineEvents::get_state_message::<EncounterTimerMessage>(
                    event,
                    self.get_state(),
                ) {
                    let machine = failed.sender();
                    remove_value(&self.running_machines, machine);
                    self.remove_state_machine_by_id(machine);
                    self.base.failure_reason.set(failed.value);
                    self.set_state_state(DestroyMissionState::StateFailed);
                    return true;
                }
                if let Some(done) = StateMachineEvents::get_state_message::<EncounterDoneMessage>(
                    event,
                    self.get_state(),
                ) {
                    self.end_encounter(done.sender());
                    if self.running_machines.base.borrow().is_empty()
                        && self.starting_machines.base.borrow().is_empty()
                    {
                        if self.pending_machines.base.borrow().is_empty() {
                            self.set_state_state(DestroyMissionState::StateSucceeded);
                        } else {
                            self.start_next_encounter();
                        }
                    }
                    return true;
                }
                return false;
            }
            DestroyMissionState::StateSucceeded => {
                if StateMachineEvents::is_enter_event(event) {
                    self.succeed();
                    return true;
                }
                return false;
            }
            DestroyMissionState::StateFailed => {
                if StateMachineEvents::is_enter_event(event) {
                    self.mission_failed(self.base.failure_reason.get());
                    return true;
                }
                return false;
            }
            _ => return false,
        }
        if let Some(started) = StateMachineEvents::get_state_message::<EncounterStartedMessage>(
            event,
            self.get_state(),
        ) {
            if self.running_machines.base.borrow().is_empty() {
                self.set_state_state(DestroyMissionState::StateRunning);
            }
            remove_value(&self.starting_machines, started.sender());
            self.running_machines.add_unique(&started.sender());
            return true;
        }
        let Some(controller) = StateMachineEvents::get_any_controller_message(event) else {
            return false;
        };
        if message_is::<HeartbeatMessage>(&controller) {
            self.refresh_objectives();
        } else if message_is::<ObjectDestroyedMessage>(&controller) {
            if !self.running_machines.base.borrow().is_empty() {
                return true;
            }
        } else if let Some(removed) = message_as::<GroupMemberRemovedMessage>(&controller) {
            let message: Rc<dyn StateMachineMessage> =
                Rc::new_cyclic(|this| EncounterEventMessage {
                    this: this.clone(),
                    base: StateMachineMessageBase::new(),
                    client: removed.base.client.get(),
                });
            let machines = self.running_machines.base.borrow().clone();
            for machine in machines {
                self.send_immediate_message_state_machine_message_u32(&message, machine);
            }
        } else if let Some(save) = message_as::<WriteSaveMessage>(&controller) {
            let first_running = self.running_machines.base.borrow().first().copied();
            if SessionSettings::current().saves == Saves::Slots
                && save.client == self.required_owner_player().client
                && first_running.is_none_or(|machine| Self::find_encounter(machine).is_running())
            {
                let mut file = String::new();
                file.push_str("[RandomMission]\r\n");
                file.push_str(&format!("type = {}\r\n", Self::NAME));
                self.info.required().save(&mut file);
                save.file.borrow_mut().push_str(&file);
            }
        }
        random_mission_handle_event(self, event, <dyn IStateMachine>::ANY_STATE);
        true
    }
    pub fn start_encounters(&self) {
        let encounters = self.info.required().encounters.borrow().clone();
        for encounter in encounters {
            let mission: Rc<dyn RandomMission> = self.rc();
            encounter.required().set_mission(mission);
            let group = EncounterGroupBase::create_encounter(&encounter.required());
            let machine: Rc<dyn IStateMachineMessageHandler> = group.clone();
            self.add_state_machine_i_state_machine_message_handler(&machine);
            self.pending_machines.add_unique(&group.get_id());
        }
    }
    pub fn start_next_encounter(&self) {
        let Some(machine) = self.pending_machines.base.borrow().first().copied() else {
            return;
        };
        self.starting_machines.add_unique(&machine);
        remove_value(&self.pending_machines, machine);
        let message: Rc<dyn StateMachineMessage> = EncounterStartMessage::new();
        self.send_delayed_message_state_machine_message_f32_u32(
            &message,
            Self::NEXT_ENCOUNTER_DELAY,
            machine,
        );
    }
    pub fn end_encounter(&self, id: u32) {
        remove_value(&self.running_machines, id);
        self.remove_state_machine_by_id(id);
    }
    pub fn get_failure_text(&self, reason: MissionFailureReason) -> StringId {
        match reason {
            MissionFailureReason::None => StringId(13085),
            MissionFailureReason::Aborted => StringId(13086),
            MissionFailureReason::PlayerDied => StringId(13087),
            MissionFailureReason::GroupLivesExhausted => StringId(13088),
            MissionFailureReason::CargoDestroyed => StringId(13089),
            MissionFailureReason::EscapePodDestroyed => StringId(13090),
            MissionFailureReason::DestroyTargetAbandoned => StringId(13096),
            MissionFailureReason::TractorTargetAbandoned => StringId(13097),
            MissionFailureReason::EscapePodAbandoned => StringId(13098),
            MissionFailureReason::EscapePodDestroyedInTransit => StringId(13091),
            MissionFailureReason::EscapePodAtWrongBase => StringId(13092),
            MissionFailureReason::RanFromBattle | MissionFailureReason::DockedDuringBattle => {
                StringId(13093)
            }
            MissionFailureReason::GroupRanFromBattle => StringId(13094),
            MissionFailureReason::LeftGame => StringId(13095),
        }
    }
    pub fn find_encounter(id: u32) -> Rc<dyn EncounterGroup> {
        let handler = ContentModule::current()
            .required_message_router()
            .find_handler(id)
            .unwrap_or_else(|| panic!("There is no encounter {}.", id));
        let any: Rc<dyn Any> = handler;
        any.downcast::<BattleEncounter>()
            .unwrap_or_else(|_| panic!("Specified cast is not valid."))
    }
}

impl ContentObject for DestroyMission {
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
        let machines = self.running_machines.base.borrow().clone();
        for machine in machines {
            self.remove_state_machine_by_id(machine);
        }
        self.remove_dying_machines();
        self.info.release();
        random_mission_destruct(self);
    }
}

impl Mission for DestroyMission {
    fn mission_base(&self) -> &MissionBase {
        &self.base.base
    }
    fn mission_rc(&self) -> Rc<dyn Mission> {
        self.rc()
    }
    fn get_mission_system(&self) -> SystemId {
        let first = self.running_machines.base.borrow().first().copied();
        match first {
            None => self.system().get_id(),
            Some(machine) => Self::find_encounter(machine).get_system(),
        }
    }
    fn get_jump_pref(&self) -> ConnectionType {
        self.info.required().base.jump_preference.get()
    }
    fn fail_on_ship_lost(&self) -> bool {
        false
    }
    fn on_message(&self, message: &Rc<dyn ControllerMessage>) {
        crate::content::random_missions::random_mission_on_message(self, message)
    }
    fn set_client(&self, client: ClientId) {
        crate::content::random_missions::random_mission_set_client(self, client)
    }
    fn end_mission(&self) {
        let machines = self.running_machines.base.borrow().clone();
        for machine in machines {
            Self::find_encounter(machine).clean_up();
        }
        mission_end_mission(self);
    }
    fn succeed(&self) {
        self.base
            .base
            .reward
            .set(self.info.required().base.reward.get());
        random_mission_succeed(self);
    }
    fn get_player(&self, id: ClientId) -> Option<Rc<MissionPlayer>> {
        crate::content::random_missions::random_mission_get_player(self, id)
    }
}

impl RandomMission for DestroyMission {
    fn random_mission_base(&self) -> &RandomMissionBase {
        &self.base
    }
    fn random_mission_rc(&self) -> Rc<dyn RandomMission> {
        self.rc()
    }
    fn mission_failed(&self, result: MissionFailureReason) {
        let text = FormattedText::new();
        text.begin_mad_lib(self.get_failure_text(result));
        let first = self.base.player_list.borrow().first().cloned();
        if let Some(first) = first {
            Player::display_mission_message(first.client, &text, MissionMessageType::Failure, true);
        }
        random_mission_mission_failed(self, result);
    }
    fn player_failed(&self, client: ClientId, reason: MissionFailureReason) {
        let text = FormattedText::new();
        text.begin_mad_lib(self.get_failure_text(reason));
        Player::display_mission_message(client, &text, MissionMessageType::Failure, false);
        random_mission_player_failed(self, client, reason);
    }
}

impl IStateMachineGroup for DestroyMission {
    fn state_machine_group_state(&self) -> Rc<StateMachineGroupState> {
        crate::content::random_missions::random_mission_state_machine_group_state(self)
    }
    fn remove_state_machine(&self, machine: Option<&Rc<dyn IStateMachineMessageHandler>>) {
        crate::content::random_missions::random_mission_emove_state_machine(self, machine)
    }
    fn remove_dying_machines(&self) {
        crate::content::random_missions::random_mission_emove_dying_machines(self)
    }
}

impl IStateMachineMessageHandler for DestroyMission {}

impl IStateMachine for DestroyMission {
    fn state_machine_state(&self) -> Rc<StateMachineState> {
        crate::content::random_missions::random_mission_state_machine_state(self)
    }
    fn delete(&self) {
        crate::content::content_object_delete(self)
    }
    fn process(&self, event: &Rc<dyn StateMachineEvent>) {
        crate::content::random_missions::random_mission_process(self, event)
    }
    fn handle_event(&self, event: &Rc<dyn StateMachineEvent>, state: i32) -> bool {
        self.handle_event_state_machine_event_state(event, DestroyMissionState(state))
    }
    fn handle_state_change(&self) {
        crate::content::random_missions::random_mission_handle_state_change(self)
    }
    fn get_state(&self) -> i32 {
        crate::content::random_missions::random_mission_get_state(self)
    }
    fn start(&self) {
        crate::content::random_missions::random_mission_start(self)
    }
}

impl IMessageHandler for DestroyMission {
    fn message_handler_state(&self) -> Rc<MessageHandlerState> {
        crate::content::random_missions::random_mission_message_handler_state(self)
    }
    fn receive_message(&self, message: Option<&Rc<dyn StateMachineMessage>>) {
        crate::content::random_missions::random_mission_eceive_message(self, message)
    }
    fn get_id(&self) -> u32 {
        crate::content::random_missions::random_mission_get_id(self)
    }
}

liberty_platform::open_enum! {
    pub struct DestroyMissionState(i32) {
        StateAny = -1,
        StateStart = 0,
        StateMakeEncounters = 1,
        StateRunning = 2,
        StateSucceeded = 3,
        StateFailed = 4,
    }
}

fn remove_value(set: &Rc<VectorSet<u32>>, value: u32) {
    let mut base = set.base.borrow_mut();
    if let Some(position) = base.iter().position(|item| *item == value) {
        base.remove(position);
    }
}
