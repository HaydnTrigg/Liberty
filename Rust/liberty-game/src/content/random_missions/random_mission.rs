use crate::GameRandom;
use crate::common::ClientId;
use crate::common::ControllerEvent;
use crate::common::FormattedStringIds;
use crate::common::FormattedText;
use crate::common::FormattedTextNavigationMarker;
use crate::common::IMessageHandler;
use crate::common::IStateMachine;
use crate::common::IStateMachineGroup;
use crate::common::IStateMachineMessageHandler;
use crate::common::MessageHandlerState;
use crate::common::ReputationGroupId;
use crate::common::SmMessageScope;
use crate::common::StateMachineEvent;
use crate::common::StateMachineGroupState;
use crate::common::StateMachineMessage;
use crate::common::StateMachineState;
use crate::common::StringId;
use crate::common::SystemId;
use crate::content::ContentModule;
use crate::content::CountedReference;
use crate::content::EmpathyEvent;
use crate::content::MissionFailureReason;
use crate::content::NavMarkerObjective;
use crate::content::NpcDirectives;
use crate::content::NumberObjective;
use crate::content::ObjectObjective6;
use crate::content::StateMachineEvents;
use crate::content::VectorSet;
use crate::content::VisitedMissionState;
use crate::content::messages::NewLeaderMessage;
use crate::content::mission_scripts::message_as;
use crate::content::mission_scripts::message_is;
use crate::content::missions::Mission;
use crate::content::missions::MissionBase;
use crate::content::missions::MissionObjective;
use crate::content::missions::MissionObjectiveType;
use crate::content::missions::MissionPlayer;
use crate::content::missions::ObjectObjectiveBase;
use crate::content::missions::ObjectiveList;
use crate::content::missions::RouteObjectiveSettings;
use crate::content::missions::mission_destruct;
use crate::content::missions::mission_get_player;
use crate::content::missions::mission_on_message;
use crate::content::missions::mission_set_client;
use crate::content::missions::mission_succeed;
use crate::content::players::ContentPlayer;
use crate::content::random_missions::DestroyMissionInfo;
use crate::content::random_missions::Empathy;
use crate::content::random_missions::RandomMissionInfo;
use crate::content::space::RoutePlanning;
use crate::content::systems::SystemPaths;
use crate::server::ClientAudio;
use crate::server::ClientAudioMusicSet;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::ControllersCreateParameters;
use crate::server::GameApi;
use crate::server::MissionMessageType;
use crate::server::ObjectiveKind;
use crate::server::ObjectiveState;
use crate::server::SessionSettings;
use crate::server::SystemLifetime;
use crate::server::messages::AbortMissionMessage;
use crate::server::messages::CharacterLoadedMessage;
use crate::server::messages::GroupMemberAddedMessage;
use crate::server::messages::GroupMemberRemovedMessage;
use crate::server::messages::HeartbeatMessage;
use crate::server::messages::LogoutMessage;
use crate::server::messages::ObjectDestroyedMessage;
use crate::server::messages::PlayerLaunchedMessage;
use crate::server::messages::SystemEnterMessage;
use crate::server::players::Player;
use glam::Vec3;
use indexmap::IndexSet;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;

thread_local! {
    static RANDOM_MISSION_STATE_PLAYERS_LEFT: Cell<ObjectiveState> = Cell::new(ObjectiveState { kind: ObjectiveKind::Listed, queued: true, queue_again: true, ..Default::default() });
    static RANDOM_MISSION_STATE_GO_TO_POSITION: Cell<ObjectiveState> = Cell::new(ObjectiveState { queued: true, ..Default::default() });
    static RANDOM_MISSION_STATE_ROUTE_FIRST: Cell<ObjectiveState> = Cell::new(ObjectiveState { kind: ObjectiveKind::Step, queued: true, queue_again: true, ..Default::default() });
    static RANDOM_MISSION_STATE_ROUTE_LANE: Cell<ObjectiveState> = Cell::new(ObjectiveState { kind: ObjectiveKind::Hidden, ..Default::default() });
    static RANDOM_MISSION_STATE_ROUTE_POINT: Cell<ObjectiveState> = Cell::new(ObjectiveState { kind: ObjectiveKind::Step, queued: true, ..Default::default() });
}

pub struct RandomMissionBase {
    pub base: MissionBase,
    pub reputation_changes: RefCell<IndexSet<(String, ReputationGroupId)>>,
    pub info: Rc<CountedReference<dyn RandomMissionInfo>>,
    pub player_list: RefCell<Vec<Rc<ContentPlayer>>>,
    pub player_map: RefCell<BTreeMap<ClientId, Rc<ContentPlayer>>>,
    pub players_left: Cell<i32>,
    pub player_names: Rc<VectorSet<String>>,
    pub elapsed: Cell<f32>,
    pub failure_reason: Cell<MissionFailureReason>,
    pub state_machine_group_state: Rc<StateMachineGroupState>,
    pub state_machine_state: Rc<StateMachineState>,
    pub message_handler_state: Rc<MessageHandlerState>,
}

impl RandomMissionBase {
    pub const MUSIC_CROSSFADE: f32 = 0.25;
    pub const MAX_COUNTED_PLAYERS: u32 = 8;
    pub const IDS_PLAYERS_LEFT: StringId = StringId(13082);
    pub const IDS_GO_TO_POSITION: StringId = StringId(13081);
    pub const IDS_ROUTE_FIRST: StringId = StringId(13070);
    pub const IDS_ROUTE_FIRST_COUNT: i32 = 5;
    pub const IDS_ROUTE_POINT: StringId = StringId(13080);
    pub fn state_players_left() -> ObjectiveState {
        RANDOM_MISSION_STATE_PLAYERS_LEFT.with(Cell::get)
    }
    pub fn set_state_players_left(value: ObjectiveState) {
        RANDOM_MISSION_STATE_PLAYERS_LEFT.with(|cell| cell.set(value));
    }
    pub fn state_go_to_position() -> ObjectiveState {
        RANDOM_MISSION_STATE_GO_TO_POSITION.with(Cell::get)
    }
    pub fn set_state_go_to_position(value: ObjectiveState) {
        RANDOM_MISSION_STATE_GO_TO_POSITION.with(|cell| cell.set(value));
    }
    pub fn state_route_first() -> ObjectiveState {
        RANDOM_MISSION_STATE_ROUTE_FIRST.with(Cell::get)
    }
    pub fn set_state_route_first(value: ObjectiveState) {
        RANDOM_MISSION_STATE_ROUTE_FIRST.with(|cell| cell.set(value));
    }
    pub fn state_route_lane() -> ObjectiveState {
        RANDOM_MISSION_STATE_ROUTE_LANE.with(Cell::get)
    }
    pub fn set_state_route_lane(value: ObjectiveState) {
        RANDOM_MISSION_STATE_ROUTE_LANE.with(|cell| cell.set(value));
    }
    pub fn state_route_point() -> ObjectiveState {
        RANDOM_MISSION_STATE_ROUTE_POINT.with(Cell::get)
    }
    pub fn set_state_route_point(value: ObjectiveState) {
        RANDOM_MISSION_STATE_ROUTE_POINT.with(|cell| cell.set(value));
    }
    pub const WAYPOINT_REACHED_SQUARED: f32 = 1000000.0;
    pub fn new(id: u32, parameters: Option<&Rc<dyn ControllersCreateParameters>>) -> Self {
        Self {
            base: MissionBase::new(id),
            reputation_changes: RefCell::new(IndexSet::new()),
            info: CountedReference::new_target(parameters.map(random_mission_info_of)),
            player_list: RefCell::new(Vec::new()),
            player_map: RefCell::new(BTreeMap::new()),
            players_left: Cell::new(0),
            player_names: VectorSet::new(),
            elapsed: Cell::new(0.0),
            failure_reason: Cell::new(MissionFailureReason::None),
            state_machine_group_state: StateMachineGroupState::new(),
            state_machine_state: StateMachineState::new(),
            message_handler_state: MessageHandlerState::new(
                &ContentModule::current().required_message_router(),
            ),
        }
    }
    pub fn construct(this: &Rc<dyn RandomMission>) {
        let group: Rc<dyn IStateMachineGroup> = this.clone();
        <dyn IStateMachineGroup>::construct_i_state_machine_group(&group);
        let base = this.random_mission_base();
        let description = base.info.required();
        base.base
            .mission_offer
            .copy_from(&description.random_mission_info_base().text);
        base.base.heartbeat_seconds.set(1.0);
        Controllers::set_heartbeat_interval(base.base.id, base.base.heartbeat_seconds.get());
        this.set_client(description.random_mission_info_base().player.get());
        let players = base.player_list.borrow().clone();
        for player in players {
            this.require_player(player.client)
                .send_temporary_objective();
        }
        Player::display_mission_message(
            description.random_mission_info_base().player.get(),
            &FormattedText::new(),
            MissionMessageType::Start,
            true,
        );
        Player::display_mission_message(
            description.random_mission_info_base().player.get(),
            &base.base.mission_offer,
            MissionMessageType::History,
            true,
        );
    }
    pub fn is_known_position(position: Vec3) -> bool {
        !position.abs_diff_eq(Vec3::new(0.0, 0.0, 0.0), 1.0)
    }
    pub fn get_player_name(client: ClientId) -> String {
        let mut name = String::new();
        Player::get_name(client, &mut name);
        name
    }
    pub fn end_music(music: Option<&str>) -> ClientAudioMusicSet {
        ClientAudioMusicSet {
            override_music: GameApi::get_nickname_id(music),
            cross_fade_duration: Self::MUSIC_CROSSFADE,
            play_once: true,
            ..Default::default()
        }
    }
}

pub trait RandomMission: Mission + IStateMachineGroup {
    fn random_mission_base(&self) -> &RandomMissionBase;
    fn random_mission_rc(&self) -> Rc<dyn RandomMission>;
    fn set_state_i32(&self, state: i32) {
        let machine: Rc<dyn IStateMachine> = self.random_mission_rc();
        <dyn IStateMachine>::set_state(&machine, state);
    }
    fn send_immediate_message_state_machine_message_u32(
        &self,
        message: &Rc<dyn StateMachineMessage>,
        receiver: u32,
    ) {
        random_mission_send_immediate_message_state_machine_message_u32(self, message, receiver)
    }
    fn send_delayed_message_state_machine_message_f32_u32(
        &self,
        message: &Rc<dyn StateMachineMessage>,
        delay: f32,
        receiver: u32,
    ) {
        random_mission_send_delayed_message_state_machine_message_f32_u32(
            self, message, delay, receiver,
        )
    }
    fn send_delayed_message_to_self(
        &self,
        message: &Rc<dyn StateMachineMessage>,
        delay: f32,
        scope: SmMessageScope,
        state: i32,
    ) {
        let handler: Rc<dyn IStateMachineMessageHandler> = self.random_mission_rc();
        <dyn IStateMachineMessageHandler>::send_delayed_message_to_me_i_state_machine_message_handler_state_machine_message_f32_sm_message_scope_i32(&handler, message, delay, scope, state);
    }
    fn add_state_machine_i_state_machine_message_handler(
        &self,
        machine: &Rc<dyn IStateMachineMessageHandler>,
    ) {
        random_mission_add_state_machine_i_state_machine_message_handler(self, machine)
    }
    fn remove_state_machine_by_id(&self, id: u32) {
        random_mission_emove_state_machine_by_id(self, id)
    }
    fn require_player(&self, id: ClientId) -> Rc<MissionPlayer> {
        self.get_player(id)
            .unwrap_or_else(|| panic!("The mission has no player of client {}.", id))
    }
    fn get_players(&self) -> Vec<Rc<ContentPlayer>> {
        random_mission_get_players(self)
    }
    fn get_player_map(&self) -> BTreeMap<ClientId, Rc<ContentPlayer>> {
        random_mission_get_player_map(self)
    }
    fn refresh_objectives(&self) {
        random_mission_efresh_objectives(self)
    }
    fn refresh_player_objectives(&self, client: ClientId) {
        random_mission_efresh_player_objectives(self, client)
    }
    fn update_players_left_objective(&self, player: &Rc<MissionPlayer>, changed: &mut bool) {
        random_mission_update_players_left_objective(self, player, changed)
    }
    fn update_position_objective(&self, player: &Rc<MissionPlayer>, changed: &mut bool) {
        random_mission_update_position_objective(self, player, changed)
    }
    fn update_route_objectives(&self, player: &Rc<MissionPlayer>, changed: &mut bool) {
        random_mission_update_route_objectives(self, player, changed)
    }
    fn decrement_players_left(&self) -> i32 {
        random_mission_decrement_players_left(self)
    }
    fn add_player(&self, client: ClientId) {
        let player = ContentPlayer::require(client);
        let base = self.random_mission_base();
        if base.base.owner_client.get() == client {
            *base.base.owner_player.borrow_mut() = Some(player.clone());
        }
        player.set_mission(base.base.id, player.client, false, StringId::None);
        base.player_map.borrow_mut().insert(client, player.clone());
        let keys: Vec<ClientId> = base.player_map.borrow().keys().copied().collect();
        base.player_list.borrow_mut().clear();
        for key in keys {
            let entry = ContentPlayer::require(key);
            base.player_list.borrow_mut().push(entry);
        }
        let record = self.find_player(client);
        if let Some(record) = record {
            *record.record.borrow_mut() = Some(player);
            self.remove_player(Some(&record));
        }
    }
    fn update_location(&self, client: ClientId, system: SystemId) {
        let base = self.random_mission_base();
        let player = base.player_map.borrow().get(&client).cloned();
        let Some(player) = player else {
            return;
        };
        let info = base.info.required();
        if system == info.random_mission_info_base().system.get() {
            if player.has_ship() {
                player.clamp_attitudes.set(true);
                player.no_trade_lane_attacks.set(true);
            }
            return;
        }
        let mut base_system = SystemId::none();
        GameApi::get_system(
            &mut base_system,
            info.random_mission_info_base().offer_base.get(),
        );
        if player.has_ship() {
            if system == base_system {
                player.clamp_attitudes.set(true);
            } else {
                player.clear_restrictions();
            }
        }
    }
    fn player_leaves(&self, client: ClientId, reason: MissionFailureReason) {
        let contains = self
            .random_mission_base()
            .player_map
            .borrow()
            .contains_key(&client);
        if contains {
            self.player_failed(client, reason);
        }
    }
    fn group_left(&self, client: ClientId) {
        let player = self
            .random_mission_base()
            .player_map
            .borrow()
            .get(&client)
            .cloned();
        let Some(player) = player else {
            return;
        };
        if player.get_group_member_clients().len() > 1 {
            Player::remove_from_group(client);
        } else {
            self.mission_failed(MissionFailureReason::Aborted);
        }
    }
    fn mission_failed(&self, result: MissionFailureReason) {
        random_mission_mission_failed(self, result)
    }
    fn player_failed(&self, client: ClientId, reason: MissionFailureReason) {
        random_mission_player_failed(self, client, reason)
    }
    fn join(&self, client: ClientId) {
        let base = self.random_mission_base();
        {
            let list = base.player_list.borrow();
            if base.player_map.borrow().contains_key(&client)
                || list.is_empty()
                || !list[0].is_group_member(client)
            {
                return;
            }
        }
        let player = ContentPlayer::require(client);
        base.player_map.borrow_mut().insert(client, player.clone());
        base.player_list.borrow_mut().push(player.clone());
        let name = player.get_name();
        if !base.player_names.contains(&name) {
            if (base.player_names.base.borrow().len() as u32)
                < RandomMissionBase::MAX_COUNTED_PLAYERS
            {
                base.players_left
                    .set(base.players_left.get().wrapping_add(1));
            }
            base.player_names.add_unique(&name);
        }
        player.set_mission(base.base.id, ClientId::none(), false, StringId::None);
        self.require_player(player.client)
            .send_temporary_objective();
        Player::display_mission_message(
            player.client,
            &FormattedText::new(),
            MissionMessageType::Start,
            false,
        );
        Player::display_mission_message(
            player.client,
            &base.base.mission_offer,
            MissionMessageType::History,
            false,
        );
    }
    fn change_player_reputation_once(
        &self,
        client: ClientId,
        faction: ReputationGroupId,
        amount: f32,
        always: bool,
        empathy: bool,
    ) {
        random_mission_change_player_reputation_once(self, client, faction, amount, always, empathy)
    }
    fn change_player_reputation(&self, client: ClientId, faction: ReputationGroupId, amount: f32) {
        random_mission_change_player_reputation(self, client, faction, amount)
    }
    fn change_all_players_reputation_once(
        &self,
        faction: ReputationGroupId,
        amount: f32,
        empathy: bool,
    ) {
        random_mission_change_all_players_reputation_once(self, faction, amount, empathy)
    }
    fn change_all_players_reputation(&self, faction: ReputationGroupId, amount: f32) {
        random_mission_change_all_players_reputation(self, faction, amount)
    }
    fn has_reputation_change(&self, client: ClientId, faction: ReputationGroupId) -> bool {
        let key = (RandomMissionBase::get_player_name(client), faction);
        self.random_mission_base()
            .reputation_changes
            .borrow()
            .contains(&key)
    }
}

pub fn random_mission_state_machine_group_state<This: RandomMission + ?Sized>(
    this: &This,
) -> Rc<StateMachineGroupState> {
    this.random_mission_base().state_machine_group_state.clone()
}

pub fn random_mission_state_machine_state<This: RandomMission + ?Sized>(
    this: &This,
) -> Rc<StateMachineState> {
    this.random_mission_base().state_machine_state.clone()
}

pub fn random_mission_message_handler_state<This: RandomMission + ?Sized>(
    this: &This,
) -> Rc<MessageHandlerState> {
    this.random_mission_base().message_handler_state.clone()
}

pub fn random_mission_process<This: RandomMission + ?Sized>(
    this: &This,
    event: &Rc<dyn StateMachineEvent>,
) {
    let group: Rc<dyn IStateMachineGroup> = this.random_mission_rc();
    <dyn IStateMachineGroup>::process_i_state_machine_group_state_machine_event(&group, event);
}

pub fn random_mission_handle_state_change<This: RandomMission + ?Sized>(this: &This) {
    let machine: Rc<dyn IStateMachine> = this.random_mission_rc();
    <dyn IStateMachine>::handle_state_change_self(&machine);
}

pub fn random_mission_get_state<This: RandomMission + ?Sized>(this: &This) -> i32 {
    let machine: Rc<dyn IStateMachine> = this.random_mission_rc();
    <dyn IStateMachine>::get_state_self(&machine)
}

pub fn random_mission_start<This: RandomMission + ?Sized>(this: &This) {
    let machine: Rc<dyn IStateMachine> = this.random_mission_rc();
    <dyn IStateMachine>::start_self(&machine);
}

pub fn random_mission_send_immediate_message_state_machine_message_u32<
    This: RandomMission + ?Sized,
>(
    this: &This,
    message: &Rc<dyn StateMachineMessage>,
    receiver: u32,
) {
    let handler: Rc<dyn IMessageHandler> = this.random_mission_rc();
    <dyn IMessageHandler>::send_immediate_message(&handler, message, receiver);
}

pub fn random_mission_send_delayed_message_state_machine_message_f32_u32<
    This: RandomMission + ?Sized,
>(
    this: &This,
    message: &Rc<dyn StateMachineMessage>,
    delay: f32,
    receiver: u32,
) {
    let handler: Rc<dyn IMessageHandler> = this.random_mission_rc();
    <dyn IMessageHandler>::send_delayed_message(&handler, message, delay, receiver);
}

pub fn random_mission_get_id<This: RandomMission + ?Sized>(this: &This) -> u32 {
    let handler: Rc<dyn IMessageHandler> = this.random_mission_rc();
    <dyn IMessageHandler>::get_id_self(&handler)
}

pub fn random_mission_eceive_message<This: RandomMission + ?Sized>(
    this: &This,
    message: Option<&Rc<dyn StateMachineMessage>>,
) {
    let handler: Rc<dyn IStateMachineMessageHandler> = this.random_mission_rc();
    <dyn IStateMachineMessageHandler>::receive_message_i_state_machine_message_handler_state_machine_message(&handler, message);
}

pub fn random_mission_add_state_machine_i_state_machine_message_handler<
    This: RandomMission + ?Sized,
>(
    this: &This,
    machine: &Rc<dyn IStateMachineMessageHandler>,
) {
    let group: Rc<dyn IStateMachineGroup> = this.random_mission_rc();
    <dyn IStateMachineGroup>::add_state_machine(&group, machine);
}

pub fn random_mission_emove_state_machine<This: RandomMission + ?Sized>(
    this: &This,
    machine: Option<&Rc<dyn IStateMachineMessageHandler>>,
) {
    let group: Rc<dyn IStateMachineGroup> = this.random_mission_rc();
    <dyn IStateMachineGroup>::remove_state_machine_self(&group, machine);
}

pub fn random_mission_emove_state_machine_by_id<This: RandomMission + ?Sized>(
    this: &This,
    id: u32,
) {
    let group: Rc<dyn IStateMachineGroup> = this.random_mission_rc();
    <dyn IStateMachineGroup>::remove_state_machine_self_id(&group, id);
}

pub fn random_mission_emove_dying_machines<This: RandomMission + ?Sized>(this: &This) {
    let group: Rc<dyn IStateMachineGroup> = this.random_mission_rc();
    <dyn IStateMachineGroup>::remove_dying_machines_self(&group);
}

pub fn random_mission_destruct<This: RandomMission + ?Sized>(this: &This) {
    this.random_mission_base().info.release();
    let group: Rc<dyn IStateMachineGroup> = this.random_mission_rc();
    <dyn IStateMachineGroup>::destruct_i_state_machine_group(&group);
    mission_destruct(this);
}

pub fn random_mission_get_player<This: RandomMission + ?Sized>(
    this: &This,
    id: ClientId,
) -> Option<Rc<MissionPlayer>> {
    let player = mission_get_player(this, id);
    if let Some(player) = &player
        && player.is_resending()
    {
        player.set_resending(false);
    }
    player
}

pub fn random_mission_on_message<This: RandomMission + ?Sized>(
    this: &This,
    message: &Rc<dyn ControllerMessage>,
) {
    let event: Rc<dyn StateMachineEvent> = ControllerEvent::new(message.clone());
    this.process(&event);
}

pub fn random_mission_get_players<This: RandomMission + ?Sized>(
    this: &This,
) -> Vec<Rc<ContentPlayer>> {
    this.random_mission_base().player_list.borrow().clone()
}

pub fn random_mission_get_player_map<This: RandomMission + ?Sized>(
    this: &This,
) -> BTreeMap<ClientId, Rc<ContentPlayer>> {
    this.random_mission_base().player_map.borrow().clone()
}

pub fn random_mission_efresh_objectives<This: RandomMission + ?Sized>(this: &This) {
    let players = this.random_mission_base().player_list.borrow().clone();
    for player in players {
        this.refresh_player_objectives(player.client);
    }
}

pub fn random_mission_efresh_player_objectives<This: RandomMission + ?Sized>(
    this: &This,
    client: ClientId,
) {
    let Some(player) = this.get_player(client) else {
        return;
    };
    let mut route_changed = false;
    let mut position_changed = false;
    let mut players_left_changed = false;
    this.update_route_objectives(&player, &mut route_changed);
    this.update_position_objective(&player, &mut position_changed);
    if SessionSettings::current().max_players > 1 {
        this.update_players_left_objective(&player, &mut players_left_changed);
    }
    if position_changed || route_changed || players_left_changed {
        player.send_objectives();
    }
}

pub fn random_mission_update_players_left_objective<This: RandomMission + ?Sized>(
    this: &This,
    player: &Rc<MissionPlayer>,
    changed: &mut bool,
) {
    let base = this.random_mission_base();
    if base.player_names.base.borrow().len() == 1 {
        return;
    }
    let mut found = false;
    let objectives = player
        .objectives
        .objective_list_base()
        .base
        .borrow()
        .clone();
    for objective in objectives {
        if objective.get_objective_type() == MissionObjectiveType::Number {
            let number = (objective as Rc<dyn Any>)
                .downcast::<NumberObjective>()
                .unwrap_or_else(|_| panic!("Specified cast is not valid."));
            let players_left = base.players_left.get();
            if players_left > 0 && number.number.get() != players_left.wrapping_sub(1) as u32 {
                number.number.set(players_left.wrapping_sub(1) as u32);
                let mut state = number.base.objective.state.get();
                state.queued = true;
                state.queue_again = true;
                number.base.objective.state.set(state);
                number.update_text();
                *changed = true;
            }
            found = true;
            break;
        }
    }
    if !found {
        let objective = NumberObjective::new(Some(&this.mission_rc()));
        let list_objective: Rc<dyn MissionObjective> = objective.clone();
        player
            .objectives
            .objective_list_base()
            .base
            .borrow_mut()
            .push(list_objective);
        objective
            .base
            .objective
            .state
            .set(RandomMissionBase::state_players_left());
        objective.base.hidden.set(false);
        objective
            .base
            .text_id
            .set(RandomMissionBase::IDS_PLAYERS_LEFT);
        objective
            .number
            .set(base.players_left.get().wrapping_sub(1) as u32);
        objective.update_text();
        *changed = true;
    }
}

pub fn random_mission_update_position_objective<This: RandomMission + ?Sized>(
    this: &This,
    player: &Rc<MissionPlayer>,
    changed: &mut bool,
) {
    *changed = false;
    let front = player.objectives.front();
    if player.required_record().ship.borrow().is_none() {
        if front.as_ref().is_none_or(|front| {
            front.mission_objective_base().text_id.get() != RandomMissionBase::IDS_GO_TO_POSITION
        }) {
            let Some(record) = ContentPlayer::find(player.id) else {
                return;
            };
            let position = record.get_position();
            if !RandomMissionBase::is_known_position(position) {
                return;
            }
            let marker = NavMarkerObjective::new(Some(&this.mission_rc()));
            marker.base.hidden.set(false);
            marker
                .base
                .text_id
                .set(RandomMissionBase::IDS_GO_TO_POSITION);
            marker
                .base
                .objective
                .state
                .set(RandomMissionBase::state_go_to_position());
            marker.marker.system.set(record.get_system_id());
            marker.marker.ids_name.set(StringId::None);
            marker.marker.position.set(position);
            let list_objective: Rc<dyn MissionObjective> = marker;
            player
                .objectives
                .objective_list_base()
                .base
                .borrow_mut()
                .insert(0, list_objective);
            *changed = true;
        }
    } else if front.as_ref().is_some_and(|front| {
        front.mission_objective_base().text_id.get() == RandomMissionBase::IDS_GO_TO_POSITION
    }) {
        player.objectives.delete_front();
        *changed = true;
    }
}

pub fn random_mission_update_route_objectives<This: RandomMission + ?Sized>(
    this: &This,
    player: &Rc<MissionPlayer>,
    changed: &mut bool,
) {
    let target = this.get_mission_system();
    if target == SystemId::none() {
        *changed = false;
        return;
    }
    let Some(record) = ContentPlayer::find(player.id) else {
        return;
    };
    let position = record.get_position();
    if !RandomMissionBase::is_known_position(position) {
        return;
    }
    let system = record.get_system();
    let Some(system) = system.filter(|system| system.get_id() != target) else {
        *changed = false;
        return;
    };
    let objectives = player.objectives.clone();
    if record.has_ship() && record.required_ship().in_trade_lane() {
        if !player.in_trade_lane.get() {
            player.in_trade_lane.set(true);
            let first = objectives
                .objective_list_base()
                .base
                .borrow()
                .first()
                .cloned();
            if let Some(first) = first
                && first.get_objective_type() == MissionObjectiveType::Object
                && (record.get_position() - object_objective_marker(&first).position.get())
                    .length_squared()
                    < RandomMissionBase::WAYPOINT_REACHED_SQUARED
            {
                objectives.delete_front();
                *changed = true;
            }
        }
    } else {
        player.in_trade_lane.set(false);
        let jump = SystemPaths::get_next_jump(system.get_id(), target, this.get_jump_pref());
        let mut destination = Vec3::default();
        SystemPaths::get_jump_position(system.get_id(), jump, &mut destination);
        let mut route = Vec::new();
        RoutePlanning::plan_waypoints(&system, position, destination, &mut route, 0.0);
        let list: Rc<dyn ObjectiveList> = objectives;
        let first_ids = StringId(
            RandomMissionBase::IDS_ROUTE_FIRST
                .0
                .wrapping_add(GameRandom::index(RandomMissionBase::IDS_ROUTE_FIRST_COUNT) as u32),
        );
        *changed = this.set_route_objectives(
            &system,
            &route,
            &list,
            RouteObjectiveSettings {
                first_ids,
                lane_ids: FormattedStringIds::IDS_SPACE,
                point_ids: RandomMissionBase::IDS_ROUTE_POINT,
                first_state: RandomMissionBase::state_route_first(),
                lane_state: RandomMissionBase::state_route_lane(),
                point_state: RandomMissionBase::state_route_point(),
            },
            jump,
            false,
        );
    }
}

pub fn random_mission_decrement_players_left<This: RandomMission + ?Sized>(this: &This) -> i32 {
    let base = this.random_mission_base();
    base.players_left
        .set(base.players_left.get().wrapping_sub(1));
    base.players_left.get()
}

pub fn random_mission_handle_event<This: RandomMission + ?Sized>(
    this: &This,
    event: &Rc<dyn StateMachineEvent>,
    state: i32,
) -> bool {
    let base = this.random_mission_base();
    if base.player_list.borrow().is_empty() || state != <dyn IStateMachine>::ANY_STATE {
        return false;
    }
    let Some(message) = StateMachineEvents::get_any_controller_message(event) else {
        return false;
    };
    let time_limit = || base.info.required().random_mission_info_base().time_limit;
    if let Some(enter) = message_as::<SystemEnterMessage>(&message) {
        if base.elapsed.get() <= time_limit() {
            this.update_location(enter.client.get(), enter.system.get());
        }
        return true;
    } else if let Some(launched) = message_as::<PlayerLaunchedMessage>(&message) {
        let client = launched.client.get();
        let contains = base.player_map.borrow().contains_key(&client);
        if contains {
            this.require_player(client).clear_objectives();
            this.refresh_player_objectives(client);
        }
        if base.elapsed.get() <= time_limit() {
            this.update_location(client, launched.system.get());
        }
        return true;
    } else if let Some(heartbeat) = message_as::<HeartbeatMessage>(&message) {
        if (SessionSettings::current().system_lifetime == SystemLifetime::Persistent
            || this.required_owner_player().ship.borrow().is_some())
            && base.elapsed.get() != -1.0
        {
            if base.elapsed.get() >= time_limit() {
                base.elapsed.set(-1.0);
                let players = base.player_list.borrow().clone();
                for player in players {
                    player.clamp_attitudes.set(false);
                }
            } else {
                base.elapsed.set(base.elapsed.get() + heartbeat.seconds);
            }
        }
        mission_on_message(this, &message);
    } else if let Some(abort) = message_as::<AbortMissionMessage>(&message) {
        this.group_left(abort.base.client.get());
    } else if let Some(destroyed) = message_as::<ObjectDestroyedMessage>(&message) {
        let contains = base
            .player_map
            .borrow()
            .contains_key(&destroyed.owner_player.get());
        if contains && this.decrement_players_left() <= 0 {
            this.mission_failed(if SessionSettings::current().max_players == 1 {
                MissionFailureReason::PlayerDied
            } else {
                MissionFailureReason::GroupLivesExhausted
            });
        }
    } else if message_is::<NewLeaderMessage>(&message) {
    } else if let Some(loaded) = message_as::<CharacterLoadedMessage>(&message) {
        let client = loaded.client;
        let contains = base.player_map.borrow().contains_key(&client);
        if contains {
            this.add_player(client);
        }
    } else if let Some(joined) = message_as::<GroupMemberAddedMessage>(&message) {
        this.join(joined.base.client.get());
    } else if let Some(logout) = message_as::<LogoutMessage>(&message) {
        this.player_leaves(logout.base.client.get(), MissionFailureReason::LeftGame);
        mission_on_message(this, &message);
    } else if let Some(removed) = message_as::<GroupMemberRemovedMessage>(&message) {
        this.player_leaves(removed.base.client.get(), MissionFailureReason::Aborted);
        mission_on_message(this, &message);
    } else {
        mission_on_message(this, &message);
    }
    true
}

pub fn random_mission_set_client<This: RandomMission + ?Sized>(this: &This, client: ClientId) {
    let base = this.random_mission_base();
    base.player_map.borrow_mut().clear();
    base.player_list.borrow_mut().clear();
    mission_set_client(this, client);
    if client == ClientId::none() {
        base.base.owner_client.set(ClientId::none());
        *base.base.owner_player.borrow_mut() = None;
        return;
    }
    let members = this.required_owner_player().get_group_member_clients();
    for member in members {
        let player = ContentPlayer::require(member);
        base.player_map
            .borrow_mut()
            .entry(member)
            .or_insert(player.clone());
        base.player_list.borrow_mut().push(player.clone());
        let name = player.get_name();
        if !base.player_names.contains(&name) {
            if (base.player_names.base.borrow().len() as u32)
                < RandomMissionBase::MAX_COUNTED_PLAYERS
            {
                base.players_left
                    .set(base.players_left.get().wrapping_add(1));
            }
            base.player_names.add_unique(&name);
        }
    }
}

pub fn random_mission_mission_failed<This: RandomMission + ?Sized>(
    this: &This,
    result: MissionFailureReason,
) {
    let base = this.random_mission_base();
    let music = RandomMissionBase::end_music(Some("music_failure"));
    let players = base.player_list.borrow().clone();
    for player in players {
        player.clear_restrictions();
        if player.ship.borrow().is_some() {
            ClientAudio::set_music(player.client, music);
        }
    }
    let offer_group = base
        .info
        .required()
        .random_mission_info_base()
        .offer_group
        .get();
    let amount = Empathy::get_for_event(
        offer_group,
        if result == MissionFailureReason::Aborted {
            EmpathyEvent::Abortion
        } else {
            EmpathyEvent::Failure
        },
    );
    this.change_all_players_reputation_once(
        offer_group,
        amount,
        result != MissionFailureReason::Aborted,
    );
    this.clear_objectives();
    this.end_mission();
    let owner = ContentPlayer::find(base.base.owner_client.get());
    if let Some(owner) = owner
        && owner.mission.get() == base.base.id
    {
        owner.end_mission(VisitedMissionState::Failed, true);
    }
}

pub fn random_mission_player_failed<This: RandomMission + ?Sized>(
    this: &This,
    client: ClientId,
    reason: MissionFailureReason,
) {
    let base = this.random_mission_base();
    let offer_group = base
        .info
        .required()
        .random_mission_info_base()
        .offer_group
        .get();
    let amount = Empathy::get_for_event(
        offer_group,
        if reason == MissionFailureReason::Aborted {
            EmpathyEvent::Abortion
        } else {
            EmpathyEvent::Failure
        },
    );
    this.change_player_reputation_once(client, offer_group, amount, false, true);
    this.remove_player_id(client);
    base.player_map.borrow_mut().remove(&client);
    let values: Vec<Rc<ContentPlayer>> = base.player_map.borrow().values().cloned().collect();
    {
        let mut list = base.player_list.borrow_mut();
        list.clear();
        list.extend(values);
    }
    let first = base.player_map.borrow().keys().next().copied();
    mission_set_client(this, first.unwrap_or(ClientId::none()));
    let Some(player) = ContentPlayer::find(client) else {
        return;
    };
    player.clear_restrictions();
    match reason {
        MissionFailureReason::Aborted => player.end_mission(VisitedMissionState::Aborted, false),
        MissionFailureReason::LeftGame => {}
        _ => player.end_mission(VisitedMissionState::Failed, false),
    }
}

pub fn random_mission_succeed<This: RandomMission + ?Sized>(this: &This) {
    let base = this.random_mission_base();
    let music = RandomMissionBase::end_music(Some("music_victory"));
    let players = base.player_list.borrow().clone();
    for player in players {
        player.add_rm_completed(base.base.mission_type.get());
        if player.ship.borrow().is_some() {
            ClientAudio::set_music(player.client, music);
        }
    }
    let offer_group = base
        .info
        .required()
        .random_mission_info_base()
        .offer_group
        .get();
    this.change_all_players_reputation(
        offer_group,
        Empathy::get_for_event(offer_group, EmpathyEvent::Success),
    );
    mission_succeed(this);
}

pub fn random_mission_change_player_reputation_once<This: RandomMission + ?Sized>(
    this: &This,
    client: ClientId,
    faction: ReputationGroupId,
    amount: f32,
    always: bool,
    empathy: bool,
) {
    if !always && this.has_reputation_change(client, faction) {
        return;
    }
    this.random_mission_base()
        .reputation_changes
        .borrow_mut()
        .insert((RandomMissionBase::get_player_name(client), faction));
    let mut reputation: i32 = 0;
    Player::get_reputation(client, &mut reputation);
    Empathy::apply_bribe(reputation, amount, faction, empathy);
}

pub fn random_mission_change_player_reputation<This: RandomMission + ?Sized>(
    _this: &This,
    client: ClientId,
    faction: ReputationGroupId,
    amount: f32,
) {
    let mut reputation: i32 = 0;
    Player::get_reputation(client, &mut reputation);
    Empathy::apply_bribe(reputation, amount, faction, true);
}

pub fn random_mission_change_all_players_reputation_once<This: RandomMission + ?Sized>(
    this: &This,
    faction: ReputationGroupId,
    amount: f32,
    empathy: bool,
) {
    let clients: Vec<ClientId> = this
        .random_mission_base()
        .player_map
        .borrow()
        .keys()
        .copied()
        .collect();
    for client in clients {
        this.change_player_reputation_once(client, faction, amount, false, empathy);
    }
}

pub fn random_mission_change_all_players_reputation<This: RandomMission + ?Sized>(
    this: &This,
    faction: ReputationGroupId,
    amount: f32,
) {
    let clients: Vec<ClientId> = this
        .random_mission_base()
        .player_map
        .borrow()
        .keys()
        .copied()
        .collect();
    for client in clients {
        this.change_player_reputation(client, faction, amount);
    }
}

fn random_mission_info_of(
    parameters: &Rc<dyn ControllersCreateParameters>,
) -> Rc<dyn RandomMissionInfo> {
    let any: Rc<dyn Any> = parameters.clone();
    match any.downcast::<DestroyMissionInfo>() {
        Ok(info) => info,
        Err(_) => panic!("Unable to cast object to type 'RandomMissionInfo'."),
    }
}

fn object_objective_marker(
    objective: &Rc<dyn MissionObjective>,
) -> Rc<FormattedTextNavigationMarker> {
    let any: Rc<dyn Any> = objective.clone();
    match any.downcast::<ObjectObjectiveBase>() {
        Ok(object) => object.marker.clone(),
        Err(any) => match any.downcast::<ObjectObjective6>() {
            Ok(object) => object.base.marker.clone(),
            Err(_) => panic!("Unable to cast object to type 'ObjectObjective'."),
        },
    }
}
