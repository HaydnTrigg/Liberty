use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::IdString;
use crate::common::ObjectId;
use crate::common::RoomId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::ai::BehaviorType;
use crate::content::ContentModule;
use crate::content::ContentTime;
use crate::content::ControlledObject;
use crate::content::IReferenceCounted;
use crate::content::MissionCreateInfo;
use crate::content::MissionCreateInfoBase;
use crate::content::MissionKind;
use crate::content::NameLimits;
use crate::content::ObjectIds;
use crate::content::PlayerKnowledge;
use crate::content::ReputationInstance;
use crate::content::ReputationInstanceBase;
use crate::content::StoryState;
use crate::content::TradeLaneException;
use crate::content::TradeLaneRing;
use crate::content::VectorSet;
use crate::content::VisitedMissionState;
use crate::content::VisitedNpc;
use crate::content::bases::BaseInfo;
use crate::content::docking::GateLocks;
use crate::content::messages::MissionStartedMessage;
use crate::content::players::ContentPlayerStats;
use crate::content::players::PlayerShip;
use crate::content::players::TradeLaneAccess;
use crate::content::random_missions::MissionBoard;
use crate::content::systems::SystemInfo;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::ControllersCreateParameters;
use crate::server::ControllersPriority;
use crate::server::GameApi;
use crate::server::RankSource;
use crate::server::Reputations;
use crate::server::SessionSettings;
use crate::server::ShipTypeKills;
use crate::server::bases::Gameflow;
use crate::server::players::Player;
use glam::Vec3;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ContentPlayer {
    pub this: Weak<Self>,
    pub base: ReputationInstanceBase,
    pub client: ClientId,
    pub ship: RefCell<Option<Rc<PlayerShip>>>,
    pub room_id: Cell<RoomId>,
    pub system: RefCell<Option<Rc<SystemInfo>>>,
    pub base_2: RefCell<Option<Rc<BaseInfo>>>,
    pub can_dock: Cell<bool>,
    pub dock_exceptions: RefCell<Vec<ObjectId>>,
    pub can_use_trade_lanes: Cell<bool>,
    pub trade_lane_exceptions: RefCell<Vec<TradeLaneException>>,
    pub stats: Rc<ContentPlayerStats>,
    pub clamp_attitudes: Cell<bool>,
    pub no_trade_lane_attacks: Cell<bool>,
    pub random_population: Cell<bool>,
    pub hostile_clamp_on: Cell<bool>,
    pub attack_clamp: Cell<bool>,
    pub tradelane_attacks: Cell<bool>,
    pub clamp_attitudes_timer: Cell<f32>,
    pub mission: Cell<u32>,
    pub script_missions: RefCell<Vec<u32>>,
    pub story_state: Cell<StoryState>,
    pub next_offer: Cell<i32>,
    pub maneuver: Cell<BehaviorType>,
    pub maneuver_target: Cell<ObjectId>,
    pub visited_npcs: RefCell<Vec<Rc<VisitedNpc>>>,
    pub known: RefCell<Vec<PlayerKnowledge>>,
}

impl ContentPlayer {
    pub fn new(client: ClientId) -> Rc<Self> {
        let player = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ReputationInstanceBase::new(),
            client,
            ship: RefCell::new(None),
            room_id: Cell::new(RoomId::default()),
            system: RefCell::new(None),
            base_2: RefCell::new(None),
            can_dock: Cell::new(true),
            dock_exceptions: RefCell::new(Vec::new()),
            can_use_trade_lanes: Cell::new(true),
            trade_lane_exceptions: RefCell::new(Vec::new()),
            stats: ContentPlayerStats::new(),
            clamp_attitudes: Cell::new(false),
            no_trade_lane_attacks: Cell::new(false),
            random_population: Cell::new(true),
            hostile_clamp_on: Cell::new(true),
            attack_clamp: Cell::new(false),
            tradelane_attacks: Cell::new(true),
            clamp_attitudes_timer: Cell::new(ContentTime::NOT_SET),
            mission: Cell::new(0),
            script_missions: RefCell::new(Vec::new()),
            story_state: Cell::new(StoryState::default()),
            next_offer: Cell::new(1),
            maneuver: Cell::new(BehaviorType::default()),
            maneuver_target: Cell::new(ObjectId::default()),
            visited_npcs: RefCell::new(Vec::new()),
            known: RefCell::new(Vec::new()),
        });

        let mut reputation = player.base.reputation.get();
        Player::get_reputation(client, &mut reputation);
        player.base.reputation.set(reputation);
        player
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn has_ship(&self) -> bool {
        self.ship.borrow().is_some()
    }
    pub fn get_ship(&self) -> Option<Rc<PlayerShip>> {
        self.ship.borrow().clone()
    }
    pub fn required_ship(&self) -> Rc<PlayerShip> {
        self.get_ship().expect("The player has no ship.")
    }
    pub fn knows(&self, id: StringId) -> bool {
        self.get_known(id) != 0
    }
    pub fn find_meeting(&self, base: BaseId, npc: u32) -> Option<Rc<VisitedNpc>> {
        self.visited_npcs
            .borrow()
            .iter()
            .find(|meeting| meeting.base_2 == base && meeting.npc == npc)
            .cloned()
    }
    pub fn clear_restrictions(&self) {
        self.clamp_attitudes.set(false);
        self.no_trade_lane_attacks.set(false);
    }
    pub fn set_ship(&self, ship: Option<Rc<PlayerShip>>) {
        let old = self.ship.borrow().clone();
        if let Some(old) = old {
            old.delete();
        }
        *self.ship.borrow_mut() = ship.clone();
        if let Some(ship) = ship {
            *ship.owner.borrow_mut() = Some(self.this.clone());
        }
    }
    pub fn get_ship_id(&self) -> ObjectId {
        match self.get_ship() {
            Some(ship) => ship.base.base.id.get(),
            None => ObjectId::none(),
        }
    }
    pub fn get_system_id(&self) -> SystemId {
        match self.get_system() {
            Some(system) => system.get_id(),
            None => SystemId::none(),
        }
    }
    pub fn get_system(&self) -> Option<Rc<SystemInfo>> {
        self.system.borrow().clone()
    }
    pub fn required_system(&self) -> Rc<SystemInfo> {
        self.get_system().expect("The player is in no system.")
    }
    pub fn set_system(&self, system: SystemId) {
        *self.system.borrow_mut() = SystemInfo::get(system);
        if let Some(ship) = self.get_ship() {
            ship.set_system(self.get_system());
        }
        if system.is_valid() {
            self.stats.visit_system(system);
        }
    }
    pub fn get_base(&self) -> Option<Rc<BaseInfo>> {
        self.base_2.borrow().clone()
    }
    pub fn required_base(&self) -> Rc<BaseInfo> {
        self.get_base().expect("The player is docked at no base.")
    }
    pub fn get_base_id(&self) -> BaseId {
        match self.get_base() {
            Some(base) => base.base_2,
            None => BaseId::none(),
        }
    }
    pub fn set_base(&self, base: BaseId) {
        *self.base_2.borrow_mut() = BaseInfo::find(base);
        if base.is_valid() {
            self.stats.visit_base(base);
        }
    }
    pub fn get_position(&self) -> Vec3 {
        let mut position = Vec3::new(0.0, 0.0, 0.0);
        if let Some(ship) = self.get_ship() {
            position = ship.get_position();
        } else {
            Gameflow::get_base_position(self.get_system_id(), self.get_base_id(), &mut position);
        }
        position
    }
    pub fn set_mission_state(&self, state: StoryState, advance: bool) {
        if advance && ContentPlayer::is_rank_state(state) {
            let mut rank = 0;
            Player::get_rank(self.client, &mut rank);
            rank = rank.wrapping_add(1);
            Player::set_rank(self.client, rank);
        }
        self.story_state.set(state);
    }
    pub fn set_dock(&self, can_dock: bool, exceptions: Option<&[ObjectId]>) {
        self.can_dock.set(can_dock);
        let mut dock_exceptions = self.dock_exceptions.borrow_mut();
        dock_exceptions.clear();
        for exception in exceptions.unwrap_or(&[]) {
            dock_exceptions.push(*exception);
        }
    }
    pub fn may_dock(&self, target: ObjectId) -> bool {
        let excepted = self.dock_exceptions.borrow().contains(&target);
        self.can_dock.get() != excepted
    }
    pub fn set_trade_lanes(
        &self,
        can_use_trade_lanes: bool,
        exceptions: Option<&[TradeLaneException]>,
    ) {
        self.can_use_trade_lanes.set(can_use_trade_lanes);
        let mut trade_lane_exceptions = self.trade_lane_exceptions.borrow_mut();
        trade_lane_exceptions.clear();
        if let Some(exceptions) = exceptions
            && !exceptions.is_empty()
        {
            trade_lane_exceptions.extend_from_slice(exceptions);
        }
    }
    pub fn check_trade_lane(&self, ring: ObjectId, next: ObjectId) -> TradeLaneAccess {
        let mut result = if self.can_use_trade_lanes.get() {
            TradeLaneAccess::Allowed
        } else {
            TradeLaneAccess::Denied
        };
        let system = self.get_system();
        let exceptions = self.trade_lane_exceptions.borrow().clone();
        let Some(system) = system.filter(|_| !exceptions.is_empty()) else {
            return result;
        };

        let mut lane: Vec<Rc<TradeLaneRing>> = Vec::new();
        system.get_trade_lane(ring, &mut lane);
        for lane_ring in &lane {
            for exception in &exceptions {
                if lane_ring.ring.get() == exception.first_ring && ring == exception.first_ring {
                    if ContentPlayer::is_between_rings(
                        &lane,
                        exception.first_ring,
                        exception.last_ring,
                        next,
                    ) {
                        result = if self.can_use_trade_lanes.get() {
                            TradeLaneAccess::Denied
                        } else {
                            TradeLaneAccess::Allowed
                        };
                    } else {
                        result = TradeLaneAccess::OutsideException;
                    }
                }
            }
        }
        result
    }
    pub fn adjust_cash(&self, amount: i32) {
        Player::adjust_cash(self.client, amount);
    }
    pub fn reward_group(&self, amount: i32) {
        Player::reward_group(self.client, amount);
    }
    pub fn get_worth(&self) -> f32 {
        let mut cash = 0;
        Player::inspect_cash(self.client, &mut cash);
        let mut assets = 0.0f32;
        Player::get_asset_value(self.client, &mut assets);
        cash as f32 + assets
    }
    pub fn get_group_size(&self) -> u32 {
        let mut size = 1;
        Player::get_group_size(self.client, &mut size);
        size
    }
    pub fn get_name(&self) -> String {
        let mut name = String::new();
        Player::get_name(self.client, &mut name);
        name
    }
    pub fn is_group_member(&self, client: ClientId) -> bool {
        if self.client == client {
            return true;
        }

        let mut member = false;
        Player::is_group_member(self.client, client, &mut member);
        member
    }
    pub fn get_group_member_clients(&self) -> Vec<ClientId> {
        ContentPlayer::get_group_members(self.client)
    }
    pub fn get_group_mission(&self) -> u32 {
        if self.mission.get() != 0 {
            return self.mission.get();
        }

        for member in ContentPlayer::get_group_members(self.client) {
            if let Some(player) = ContentPlayer::find(member)
                && player.mission.get() != 0
            {
                return player.mission.get();
            }
        }
        0
    }
    pub fn start_mission(
        &self,
        mission: u32,
        base: BaseId,
        npc: IdString,
        announce_save: bool,
        save_strid: StringId,
    ) {
        if base != BaseId::none()
            && !npc.is_empty()
            && let Some(meeting) = self.find_meeting(base, npc.get_id())
        {
            meeting.mission_state.set(VisitedMissionState::Running);
        }

        for member in ContentPlayer::get_group_members(self.client) {
            if let Some(player) = ContentPlayer::find(member) {
                player.set_mission(mission, self.client, announce_save, save_strid);
            }
        }
    }
    pub fn end_mission(&self, result: VisitedMissionState, group: bool) {
        for npc in self.visited_npcs.borrow().iter() {
            if npc.mission_state.get() == VisitedMissionState::Running {
                npc.mission_state.set(result);
            }
        }

        if !group {
            self.set_mission(0, ClientId::none(), false, StringId::None);
            return;
        }

        for member in ContentPlayer::get_group_members(self.client) {
            if let Some(player) = ContentPlayer::find(member) {
                player.set_mission(0, ClientId::none(), false, StringId::None);
            }
        }
    }
    pub fn set_mission(&self, id: u32, owner: ClientId, announce_save: bool, save_strid: StringId) {
        self.mission.set(id);

        let arguments = MissionStartedMessage::new();
        arguments.mission.set(self.mission.get());
        arguments.base.client.set(self.client);
        Controllers::send_message(ObjectIds::ALL, &(arguments as Rc<dyn ControllerMessage>));
        Player::set_mission_id(
            self.client,
            self.mission.get(),
            if owner != ClientId::none() {
                owner
            } else {
                self.client
            },
            announce_save,
            save_strid,
        );
    }
    pub fn set_maneuver(&self, value: BehaviorType) {
        self.maneuver.set(value);
    }
    pub fn next_offer_id(&self) -> i32 {
        let offer = self.next_offer.get();
        self.next_offer.set(offer.wrapping_add(1));
        offer
    }
    pub fn get_meeting_count(&self, base: BaseId, npc: u32) -> i32 {
        match self.find_meeting(base, npc) {
            Some(meeting) => meeting.meeting_count.get(),
            None => 0,
        }
    }
    pub fn get_vnpc_state(
        &self,
        base: BaseId,
        npc: IdString,
        state: &mut VisitedMissionState,
    ) -> bool {
        for visited in self.visited_npcs.borrow().iter() {
            if visited.base_2 == base && visited.npc == npc.get_id() {
                *state = visited.mission_state.get();
                return true;
            }
        }
        false
    }
    pub fn meet(&self, base: BaseId, npc: IdString) {
        if npc.get_id() == 0 {
            return;
        }

        let meeting = self.find_meeting(base, npc.get_id());
        let Some(meeting) = meeting.filter(|meeting| meeting.meeting_count.get() != 0) else {
            self.visited_npcs.borrow_mut().push(VisitedNpc::new(
                base,
                npc.get_id(),
                1,
                VisitedMissionState::None,
            ));
            return;
        };

        if meeting.mission_state.get() != VisitedMissionState::Running {
            meeting.mission_state.set(VisitedMissionState::None);
        }
        meeting
            .meeting_count
            .set(meeting.meeting_count.get().wrapping_add(1));
    }
    pub fn get_known(&self, id: StringId) -> u32 {
        for knowledge in self.known.borrow().iter() {
            if knowledge.id == id {
                return knowledge.count;
            }
        }
        0
    }
    pub fn learn(&self, knowledge: StringId) {
        let mut known = self.known.borrow_mut();
        for entry in known.iter_mut() {
            if entry.id == knowledge {
                entry.count = entry.count.wrapping_add(1);
                return;
            }
        }
        known.push(PlayerKnowledge::new(knowledge, 1));
    }
    pub fn save(&self, file: &mut String) {
        let gates = VectorSet::new();
        GateLocks::get_locked_gates(self.client, &gates);

        file.push_str("[mPlayer]\r\n");
        for gate in gates.base.borrow().iter() {
            file.push_str(&format!("locked_gate = {}\r\n", gate));
        }

        for npc in self.visited_npcs.borrow().iter() {
            let mut base_name = String::new();
            GameApi::get_base_nickname(&mut base_name, 64, npc.base_2);

            let mut nickname = IdString::new();
            nickname.id = npc.npc;
            file.push_str(&format!(
                "vnpc = {}, {}, {}, {} ; {}, {}\r\n",
                npc.base_2,
                nickname.get_id(),
                npc.meeting_count.get() as u32,
                npc.mission_state.get().0 as u32,
                base_name,
                nickname.get_string()
            ));
        }

        for rumor in self.known.borrow().iter() {
            file.push_str(&format!("rumor = {}, {}\r\n", rumor.id.0, rumor.count));
        }

        file.push_str(&format!(
            "can_dock = {}\r\n",
            if self.can_dock.get() { 1 } else { 0 }
        ));
        for dock in self.dock_exceptions.borrow().iter() {
            file.push_str(&format!("dock_exception = {}\r\n", dock));
        }

        file.push_str(&format!(
            "can_tl = {}\r\n",
            if self.can_use_trade_lanes.get() { 1 } else { 0 }
        ));
        for lane in self.trade_lane_exceptions.borrow().iter() {
            file.push_str(&format!(
                "tlr_exception = {}, {}\r\n",
                lane.first_ring, lane.last_ring
            ));
        }

        self.stats.save(file);
    }
    pub fn load(&self, ini: &mut IniReader) {
        self.visited_npcs.borrow_mut().clear();
        self.known.borrow_mut().clear();

        let state = ini.position();
        while ini.read_header() {
            if ini.is_header("mPlayer") {
                while ini.read_value() {
                    if ini.is_value("locked_gate") {
                        GateLocks::lock_gate(self.client, ObjectId::new(ini.get_int(0) as u32));
                    } else if ini.is_value("vnpc") {
                        let npc_state = ini.get_int(3);
                        let npc_count = ini.get_int(2);
                        let npc = ini.get_int(1) as u32;
                        let npc_base = BaseId::new(ini.get_int(0) as u32);
                        self.visited_npcs.borrow_mut().push(VisitedNpc::new(
                            npc_base,
                            npc,
                            npc_count,
                            VisitedMissionState(npc_state),
                        ));
                    } else if ini.is_value("can_dock") {
                        self.can_dock.set(ini.get_bool(0));
                    } else if ini.is_value("dock_exception") {
                        self.dock_exceptions
                            .borrow_mut()
                            .push(ObjectId::new(ini.get_int(0) as u32));
                    } else if ini.is_value("can_tl") {
                        self.can_use_trade_lanes.set(ini.get_bool(0));
                    } else if ini.is_value("tlr_exception") {
                        let last = ObjectId::new(ini.get_int(1) as u32);
                        let first = ObjectId::new(ini.get_int(0) as u32);
                        self.trade_lane_exceptions
                            .borrow_mut()
                            .push(TradeLaneException::new(first, last));
                    } else if ini.is_value("rumor") {
                        let value = ini.get_int(1) as u32;
                        let id = StringId(ini.get_int(0) as u32);
                        self.known
                            .borrow_mut()
                            .push(PlayerKnowledge::new(id, value));
                    } else {
                        self.stats.read_value(ini);
                    }
                }
            } else if ini.is_header("RandomMission") && ini.read_value() {
                self.load_mission(ini);
            }
        }

        self.update_rank();
        ini.set_position(state);
    }
    pub fn load_mission(&self, ini: &mut IniReader) {
        loop {
            if ini.is_value("type") {
                let name = NameLimits::cut(Some(&ini.get_string(0)), NameLimits::MISSION_NAME);

                let info: Rc<dyn MissionCreateInfo> = MissionCreateInfoBase::new_rc();
                MissionBoard::create_mission_creator(&info);
                let mut parameters: Option<Rc<dyn ControllersCreateParameters>> = None;
                let creator = info.required_creator();
                if creator.load(ini, &mut parameters, self.client) {
                    self.mission.set(Controllers::create(
                        "content.dll",
                        name.as_deref(),
                        parameters.as_ref(),
                        ControllersPriority::PriorityAboveNormal,
                    ));

                    let arguments = MissionStartedMessage::new();
                    arguments.mission.set(self.mission.get());
                    arguments.base.client.set(self.client);
                    Controllers::send_message(
                        ObjectIds::ALL,
                        &(arguments as Rc<dyn ControllerMessage>),
                    );
                    Player::set_mission_id(
                        self.client,
                        self.mission.get(),
                        self.client,
                        false,
                        StringId::None,
                    );
                }
                creator.release();
            }
            if !ini.read_value() {
                break;
            }
        }
    }
    pub fn is_rank_state(state: StoryState) -> bool {
        matches!(
            state,
            StoryState::Mission01bLoaded
                | StoryState::Freetime0102
                | StoryState::Mission02Loaded
                | StoryState::Freetime0203
                | StoryState::Mission03Loaded
                | StoryState::Freetime0304
                | StoryState::Mission04Loaded
                | StoryState::Freetime0405
                | StoryState::Mission05Loaded
                | StoryState::Freetime0506
                | StoryState::Mission06Loaded
                | StoryState::Mission07Loaded
                | StoryState::Freetime0708
                | StoryState::Mission08Loaded
                | StoryState::Freetime0809
                | StoryState::Mission09Loaded
                | StoryState::Mission10Loaded
                | StoryState::End
        )
    }
    pub fn get_group_members(client: ClientId) -> Vec<ClientId> {
        let mut members = Vec::new();
        Player::get_group_members(client, &mut members);
        members
    }
    pub fn is_between_rings(
        lane: &[Rc<TradeLaneRing>],
        first: ObjectId,
        last: ObjectId,
        ring: ObjectId,
    ) -> bool {
        if ring == first || ring == last {
            return true;
        }

        let mut inside = false;
        for lane_ring in lane {
            if lane_ring.ring.get() == first || lane_ring.ring.get() == last {
                inside = !inside;
            }
            if lane_ring.ring.get() == ring && inside {
                return true;
            }
        }
        false
    }
    pub fn find(client: ClientId) -> Option<Rc<ContentPlayer>> {
        ContentModule::current()
            .players
            .borrow()
            .get(&client)
            .cloned()
    }
    pub fn require(client: ClientId) -> Rc<ContentPlayer> {
        ContentPlayer::find(client)
            .unwrap_or_else(|| panic!("There is no player of client {}.", client))
    }
    pub fn find_by_mission(mission: u32) -> Option<Rc<ContentPlayer>> {
        ContentModule::current()
            .players
            .borrow()
            .values()
            .find(|player| {
                player.mission.get() == mission
                    || player.script_missions.borrow().contains(&mission)
            })
            .cloned()
    }
    pub fn find_by_ship(ship: ObjectId) -> Option<Rc<ContentPlayer>> {
        let players: Vec<Rc<ContentPlayer>> = ContentModule::current()
            .players
            .borrow()
            .values()
            .cloned()
            .collect();
        for player in players {
            if let Some(player_ship) = player.get_ship()
                && player_ship.get_id() == ship
            {
                return Some(player);
            }
        }
        None
    }
    pub fn require_by_ship(ship: ObjectId) -> Rc<ContentPlayer> {
        ContentPlayer::find_by_ship(ship)
            .unwrap_or_else(|| panic!("No player flies the ship {}.", ship.value))
    }
    pub fn any_in_system(system: SystemId) -> bool {
        !SystemInfo::require(system)
            .get_players()
            .base
            .borrow()
            .is_empty()
    }
    pub fn add_ship_kill(&self, r#type: ArchetypeId) {
        let mut killed = self.stats.ship_types_killed.borrow_mut();
        let count = killed.get(&r#type).copied().unwrap_or_default();
        killed.insert(r#type, count.wrapping_add(1));
    }
    pub fn add_time(&self, time: f32) {
        self.stats
            .total_time_played
            .set(self.stats.total_time_played.get() + time);
        if self.clamp_attitudes_timer.get() != ContentTime::NOT_SET {
            self.clamp_attitudes_timer
                .set(self.clamp_attitudes_timer.get() - time);
            if self.clamp_attitudes_timer.get() <= 0.0 {
                self.clamp_attitudes_timer.set(ContentTime::NOT_SET);
                self.clamp_attitudes.set(false);
            }
        }
    }
    pub fn add_rm_completed(&self, r#type: MissionKind) {
        let mut completed = self.stats.random_missions_completed.borrow_mut();
        let count = completed.get(&r#type).copied().unwrap_or_default();
        completed.insert(r#type, count.wrapping_add(1));
    }
    pub fn get_rm_completed(&self, r#type: MissionKind) -> i32 {
        self.stats
            .random_missions_completed
            .borrow()
            .get(&r#type)
            .copied()
            .unwrap_or_default()
    }
    pub fn get_bases_visited(&self) -> i32 {
        self.stats.bases_visited.base.borrow().len() as i32
    }
    pub fn get_holes_visited(&self) -> i32 {
        self.stats.holes_visited.base.borrow().len() as i32
    }
    pub fn get_systems_visited(&self) -> i32 {
        self.stats.systems_visited.base.borrow().len() as i32
    }
    pub fn get_time_played(&self) -> i32 {
        FloatConversion::float_to_int(self.stats.total_time_played.get())
    }
    pub fn get_ship_kill_types(&self) -> i32 {
        self.stats.ship_types_killed.borrow().len() as i32
    }
    pub fn get_ship_kills(&self, kills: &mut [ShipTypeKills]) {
        for (index, (r#type, count)) in self.stats.ship_types_killed.borrow().iter().enumerate() {
            kills[index].ship_archetype = *r#type;
            kills[index].count = *count;
        }
    }
    pub fn update_rank(&self) {
        let worth = FloatConversion::float_to_long(self.get_worth()) as u32;

        let mut next_worth = 0.0f32;
        let mut rank: u32 = 0;
        for point in ContentModule::current().toughness_scale.borrow().iter() {
            if point.worth > worth {
                next_worth = point.worth as f32;
                break;
            }
            rank = point.rank as u32;
        }
        Reputations::set_rank(self.get_reputation(), rank as f32);

        if SessionSettings::current().rank_source == RankSource::Worth {
            let mut next_level_worth = ContentModule::current()
                .toughness_scale
                .borrow()
                .iter()
                .find(|point| point.rank as u32 > rank)
                .map_or(0.0, |point| point.worth as f32);
            Player::set_money_needed_to_next_rank(
                self.client,
                ContentPlayerStats::get_money_needed(
                    worth,
                    &mut next_level_worth,
                    rank,
                    rank as i32,
                ),
            );
        } else if self.story_state.get() == StoryState::End {
            let mut player_rank = 0;
            Player::get_rank(self.client, &mut player_rank);
            Player::set_money_needed_to_next_rank(
                self.client,
                ContentPlayerStats::get_money_needed(worth, &mut next_worth, rank, player_rank),
            );
            if rank > player_rank as u32 {
                Player::set_rank(self.client, rank as i32);
            }
        }
    }
}

impl ReputationInstance for ContentPlayer {
    fn reputation_instance_base(&self) -> &ReputationInstanceBase {
        &self.base
    }
    fn reputation_instance_rc(&self) -> Rc<dyn ReputationInstance> {
        self.rc()
    }
}

impl IReferenceCounted for ContentPlayer {
    fn reference_count(&self) -> i32 {
        crate::content::reputation_instance_eference_count(self)
    }
    fn set_reference_count(&self, value: i32) {
        crate::content::reputation_instance_set_reference_count(self, value)
    }
    fn delete(&self) {
        crate::content::reputation_instance_delete(self)
    }
    fn release(&self) {
        self.set_reference_count(self.reference_count().wrapping_sub(1));
    }
}
