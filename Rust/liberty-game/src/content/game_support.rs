use crate::common::ArchetypeId;
use crate::common::BaseId;
use crate::common::ClientId;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::ReputationGroupId;
use crate::common::RoomId;
use crate::common::SystemId;
use crate::content::ContentData;
use crate::content::ContentModule;
use crate::content::ContentObject;
use crate::content::ContentObjectBase;
use crate::content::GuideWaypoint;
use crate::content::IReferenceCounted;
use crate::content::MissionKind;
use crate::content::NpcObjectInfo;
use crate::content::PathDirection;
use crate::content::PlayerShipInfo;
use crate::content::ReputationInstance;
use crate::content::ShipClasses;
use crate::content::TimerMessageRouter;
use crate::content::TradeLane;
use crate::content::VectorSet;
use crate::content::bases::BaseInfo;
use crate::content::content_object_destruct;
use crate::content::docking::GateLocks;
use crate::content::players::ContentPlayer;
use crate::content::players::PlayerShip;
use crate::content::space::RoutePlanning;
use crate::content::systems::SystemInfo;
use crate::content::systems::SystemPaths;
use crate::server::BestPath;
use crate::server::BestPathWaypoint;
use crate::server::ConnectionType;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::PlayerStats;
use crate::server::RankSource;
use crate::server::ReputationRelation;
use crate::server::Reputations;
use crate::server::ReputationsEnumerator;
use crate::server::ReputationsEnumeratorBase;
use crate::server::SessionSettings;
use crate::server::ShipTypeKills;
use crate::server::messages::BaseEnterMessage;
use crate::server::messages::BaseExitMessage;
use crate::server::messages::BestPathMessage;
use crate::server::messages::CharacterLoadedMessage;
use crate::server::messages::ClientMessage;
use crate::server::messages::HeartbeatMessage;
use crate::server::messages::LoadGameMessage;
use crate::server::messages::LocationEnterMessage;
use crate::server::messages::LocationExitMessage;
use crate::server::messages::LocationMessage;
use crate::server::messages::LogoutMessage;
use crate::server::messages::ObjectDestroyedMessage;
use crate::server::messages::PlayerChangedMessage;
use crate::server::messages::PlayerLaunchedMessage;
use crate::server::messages::PlayerStatsMessage;
use crate::server::messages::SaveGameMessage;
use crate::server::messages::ShipDestroyedMessage;
use crate::server::messages::ShipJumpedMessage;
use crate::server::messages::SystemEnterMessage;
use crate::server::messages::SystemExitMessage;
use crate::server::messages::TradelaneEnterMessage;
use crate::server::messages::TradelaneLeaveMessage;
use crate::server::messages::TradelaneMessage;
use crate::server::messages::WriteSaveMessage;
use crate::server::players::Player;
use crate::server::space::SpaceObjects;
use glam::Vec3;
use liberty_files::ini::Numbers;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GameSupport {
    pub this: Weak<Self>,
    pub base: ContentObjectBase,
    controller: u32,
}

impl GameSupport {
    pub const NAME: &str = "GameSupport";
    const MAX_PATH_POINTS: i32 = 99;
    const PLAYER_PATH_RADIUS: f32 = 500.0;
    const PATH_RADIUS: f32 = 1.0;
    pub fn new(id: u32) -> Rc<Self> {
        let support = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ContentObjectBase::new(),
            controller: id,
        });
        Controllers::set_heartbeat_interval(support.controller, 1.0);

        TimerMessageRouter::new();
        ContentData::load();
        support
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn load_player(&self, message: &Rc<CharacterLoadedMessage>) {
        GameSupport::remove_player(message.client);

        let player = ContentPlayer::new(message.client);
        ContentModule::current()
            .players
            .borrow_mut()
            .insert(message.client, player.clone());
        let mut ini = message.ini.borrow_mut();
        ini.reset();
        player.load(&mut ini);
    }
    pub fn next_serial_number() -> u32 {
        let module = ContentModule::current();
        module
            .serial_number
            .set(module.serial_number.get().wrapping_add(1));
        module.serial_number.get()
    }
    pub fn get_game_time() -> f64 {
        ContentModule::current().game_time.get()
    }
    pub fn get_time_difference(first: f64, second: f64) -> f64 {
        if first == -1.0 || second == -1.0 {
            return -1.0;
        }
        (first - second).abs()
    }
    fn send_system_path(request: &Rc<BestPathMessage>) {
        let answer = BestPath::new();
        answer.id.set(request.id.get());
        let Some(system) = SystemInfo::get(request.from_system.get()) else {
            answer.failed.set(true);
            Player::return_best_path(request.client.get(), &answer);
            return;
        };
        system.load(false);

        let mut path: Vec<Rc<GuideWaypoint>> = Vec::new();
        let found = RoutePlanning::find_player_path(
            &system,
            request.from.get(),
            request.to.get(),
            &mut path,
            GameSupport::PLAYER_PATH_RADIUS,
        );

        answer.failed.set(!found);

        let mut last = Vec3::new(0.0, 0.0, 0.0);
        for waypoint in &path {
            let mut waypoints = answer.waypoints.borrow_mut();
            if last != waypoint.start.get()
                && (!waypoints.is_empty() || waypoint.start_ring.get() != ObjectId::none())
            {
                waypoints.push(BestPathWaypoint {
                    position: waypoint.start.get(),
                    object: waypoint.start_ring.get(),
                    system: request.from_system.get(),
                });
            }
            waypoints.push(BestPathWaypoint {
                position: waypoint.end.get(),
                object: waypoint.end_ring.get(),
                system: request.from_system.get(),
            });
            last = waypoint.end.get();
        }
        Player::return_best_path(request.client.get(), &answer);
        system.unload();
    }
    fn route_hops(request: &BestPathMessage) -> Vec<(SystemId, ConnectionType)> {
        let destination = request.to_system.get();
        let mut hops = Vec::new();
        let mut current = request.from_system.get();
        while current != destination {
            let gates = SystemPaths::get_path(current, destination, ConnectionType::JumpGate);
            if gates.len() >= 2 {
                hops.extend(
                    gates[1..]
                        .iter()
                        .map(|&system| (system, ConnectionType::JumpGate)),
                );
                break;
            }
            let next = SystemPaths::get_path(current, destination, ConnectionType::Any)
                .get(1)
                .copied();
            match next {
                Some(next)
                    if request.jump_holes.get()
                        && hops.iter().all(|&(system, _)| system != next) =>
                {
                    hops.push((next, ConnectionType::Any));
                    current = next;
                }
                _ => break,
            }
        }
        hops
    }
    fn send_gate_path(request: &Rc<BestPathMessage>) {
        let answer = BestPath::new();
        answer.id.set(request.id.get());
        let hops = Self::route_hops(request);
        let locked_gates = VectorSet::new();
        GateLocks::get_locked_gates(request.client.get(), &locked_gates);

        if hops.last().map(|&(system, _)| system) != Some(request.to_system.get()) {
            answer.failed.set(true);
            Player::return_best_path(request.client.get(), &answer);
            return;
        }

        let mut failed = false;
        let mut next_index = 0;
        let mut current_system = request.from_system.get();
        let mut previous_system = current_system;
        let mut entry_connection = ConnectionType::JumpGate;
        loop {
            let (next_system, exit_connection) = hops
                .get(next_index)
                .copied()
                .unwrap_or((request.to_system.get(), ConnectionType::JumpGate));
            next_index += 1;

            let Some(system) = SystemInfo::get(current_system) else {
                failed = true;
                break;
            };
            system.load(false);

            let mut start_position = Vec3::new(0.0, 0.0, 0.0);
            if current_system == request.from_system.get() {
                start_position = request.from.get();
            } else {
                let entry_gate =
                    SystemPaths::get_next_jump(current_system, previous_system, entry_connection);
                SystemPaths::get_jump_position(current_system, entry_gate, &mut start_position);
                if locked_gates.base.borrow().contains(&entry_gate) {
                    system.unload();
                    failed = true;
                    break;
                }
            }

            let mut destination = Vec3::new(0.0, 0.0, 0.0);
            let mut ends_at_gate = false;
            let mut exit_gate = ObjectId::none();
            if current_system == request.to_system.get() {
                destination = request.to.get();
            } else {
                exit_gate =
                    SystemPaths::get_next_jump(current_system, next_system, exit_connection);
                SystemPaths::get_jump_position(current_system, exit_gate, &mut destination);
                ends_at_gate = true;
            }

            let mut path: Vec<Rc<GuideWaypoint>> = Vec::new();
            if !RoutePlanning::plan_waypoints(
                &system,
                start_position,
                destination,
                &mut path,
                GameSupport::PATH_RADIUS,
            ) {
                system.unload();
                failed = true;
                break;
            }

            {
                let mut points = answer.waypoints.borrow_mut();
                let first_new_point = points.len();

                let mut last = Vec3::new(0.0, 0.0, 0.0);
                for waypoint in &path {
                    if points.len() as i32 >= GameSupport::MAX_PATH_POINTS - 1 {
                        break;
                    }

                    if last != waypoint.start.get()
                        && (!points.is_empty() || waypoint.start_ring.get() != ObjectId::none())
                    {
                        points.push(BestPathWaypoint {
                            position: waypoint.start.get(),
                            object: waypoint.start_ring.get(),
                            system: current_system,
                        });
                    }
                    points.push(BestPathWaypoint {
                        position: waypoint.end.get(),
                        object: waypoint.end_ring.get(),
                        system: current_system,
                    });
                    last = waypoint.end.get();
                }

                if points.len() > first_new_point && ends_at_gate {
                    points.last_mut().expect("points").object = exit_gate;
                }
            }

            system.unload();

            if current_system == next_system {
                break;
            }
            previous_system = current_system;
            current_system = next_system;
            entry_connection = exit_connection;

            if !((answer.waypoints.borrow().len() as i32) < GameSupport::MAX_PATH_POINTS - 1) {
                break;
            }
        }

        answer.failed.set(failed);
        if failed {
            answer.waypoints.borrow_mut().clear();
        }
        Player::return_best_path(request.client.get(), &answer);
    }
    fn send_player_stats(client: ClientId, player: &Rc<ContentPlayer>) {
        let mut reputation = -1;
        Player::get_reputation(client, &mut reputation);
        let reputations = GameSupportGroupFeelings::new(reputation);
        Reputations::enumerate_groups(&(reputations.clone() as Rc<dyn ReputationsEnumerator>));

        let stats = PlayerStats::new();

        stats.kills.borrow_mut().resize(
            player.get_ship_kill_types().max(0) as usize,
            ShipTypeKills::default(),
        );
        player.get_ship_kills(&mut stats.kills.borrow_mut());
        stats
            .missions_completed
            .set(player.get_rm_completed(MissionKind::Story));
        let mut mission_type = MissionKind::KillShips.0;
        while mission_type <= MissionKind::TractorLoot.0 {
            stats.missions_completed.set(
                stats
                    .missions_completed
                    .get()
                    .wrapping_add(player.get_rm_completed(MissionKind(mission_type))),
            );
            mission_type += 1;
        }
        stats.bases_visited.set(player.get_bases_visited());
        stats.holes_visited.set(player.get_holes_visited());
        stats.systems_visited.set(player.get_systems_visited());
        stats.time_played.set(player.get_time_played() as f32);

        if SessionSettings::current().rank_source == RankSource::Story {
            let mut rank = stats.rank.get();
            Player::get_rank(client, &mut rank);
            stats.rank.set(rank);
        } else {
            let mut rank = 0.0f32;
            Reputations::get_rank(reputation, &mut rank);
            stats.rank.set(Numbers::truncate_to_int(rank as f64));
        }

        let mut cash = 0;
        Player::inspect_cash(client, &mut cash);
        let mut assets = 0.0f32;
        Player::get_asset_value(client, &mut assets);
        stats
            .worth
            .set(cash.wrapping_add(Numbers::truncate_to_int(assets as f64)));
        let mut money_to_next_rank = stats.money_to_next_rank.get();
        Player::get_money_needed_to_next_rank(client, &mut money_to_next_rank);
        stats.money_to_next_rank.set(money_to_next_rank);

        let feelings = reputations.feelings.borrow().clone();
        stats.feelings.borrow_mut().extend(feelings);
        Player::return_player_stats(client, &stats);
    }
    fn create_player_ship(client: ClientId) {
        let info = PlayerShipInfo::new();
        let mut ship = info.ship.get();
        Player::get_ship(client, &mut ship);
        info.ship.set(ship);
        let mut archetype = ArchetypeId::none();
        Player::get_ship_id(client, &mut archetype);
        info.base.ship_archetype.set(archetype);
        ShipClasses::get(archetype, &info.base.members);

        let player = ContentPlayer::require(client);
        info.base
            .base
            .reputation
            .copy_from_other(Some(player.clone() as Rc<dyn ReputationInstance>));
        *info.base.base.system.borrow_mut() = player.get_system();

        let mut r#type = ObjectType::None;
        SpaceObjects::get_type(info.ship.get(), &mut r#type);
        if r#type == ObjectType::Fighter {
            info.base.members.add_unique(&ShipClasses::fighter());
        } else if r#type == ObjectType::Freighter {
            info.base.members.add_unique(&ShipClasses::freighter());
        }

        player.set_ship(Some(PlayerShip::new(&info)));

        info.delete();
    }
    fn enter_trade_lane(message: &Rc<dyn TradelaneMessage>) {
        let base = message.tradelane_message_base();
        let Some(system) = SystemInfo::get(base.system.get()) else {
            return;
        };
        let ship = system.find_ship(base.ship.get());
        let mut lane: Option<Rc<TradeLane>> = None;
        let Some(ship) = ship else {
            return;
        };
        if !system.find_trade_lane(base.first_ring.get(), &mut lane) {
            return;
        }
        let lane = lane.expect("lane");
        let rings = lane.rings.base.borrow().clone();

        const NONE: u32 = u32::MAX;
        let mut entry_ring_index = NONE;
        let mut target_ring_index = NONE;
        for ring_index in 0..rings.len() as u32 {
            if rings[ring_index as usize].ring.get() == base.first_ring.get() {
                entry_ring_index = ring_index;
                if target_ring_index != NONE {
                    break;
                }
            } else if rings[ring_index as usize].ring.get() == base.second_ring.get() {
                target_ring_index = ring_index;
                if entry_ring_index != NONE {
                    break;
                }
            }
        }

        if entry_ring_index < target_ring_index {
            ship.set_lane_rings(base.first_ring.get(), rings[rings.len() - 1].ring.get());
            system.enter_trade_lane(base.first_ring.get(), PathDirection::Forward, ship.get_id());
        } else {
            ship.set_lane_rings(base.first_ring.get(), rings[0].ring.get());
            system.enter_trade_lane(
                base.first_ring.get(),
                PathDirection::Backward,
                ship.get_id(),
            );
        }
    }
    fn leave_trade_lane(message: &Rc<dyn TradelaneMessage>) {
        let base = message.tradelane_message_base();
        if let Some(system) = SystemInfo::get(base.system.get())
            && let Some(ship) = system.find_ship(base.ship.get())
        {
            ship.set_lane_rings(ObjectId::none(), ObjectId::none());
            system.leave_trade_lane(base.ship.get(), base.first_ring.get());
        }
    }
    fn remove_player(client: ClientId) {
        let module = ContentModule::current();
        let player = module.players.borrow().get(&client).cloned();
        if let Some(player) = player {
            player.delete();
            module.players.borrow_mut().remove(&client);
        }
    }
}

impl ContentObject for GameSupport {
    fn content_object_base(&self) -> &ContentObjectBase {
        &self.base
    }
    fn content_object_rc(&self) -> Rc<dyn ContentObject> {
        self.rc()
    }
    fn handle_message(&self, message: &Rc<dyn ControllerMessage>) {
        let any = message.clone() as Rc<dyn Any>;
        let module = ContentModule::current();
        if let Some(heartbeat) = any.downcast_ref::<HeartbeatMessage>() {
            let frame_time = heartbeat.seconds;
            module
                .game_time
                .set(module.game_time.get() + frame_time as f64);
            let players: Vec<Rc<ContentPlayer>> =
                module.players.borrow().values().cloned().collect();
            for player in &players {
                player.add_time(frame_time);
            }
        } else if let Some(destroyed) = any.downcast_ref::<ObjectDestroyedMessage>() {
            if let Some(player) = ContentPlayer::find_by_ship(destroyed.object.get()) {
                player.set_ship(None);
            }
        } else if let Ok(lane) = any.clone().downcast::<TradelaneLeaveMessage>() {
            GameSupport::leave_trade_lane(&(lane as Rc<dyn TradelaneMessage>));
        } else if let Ok(lane) = any.clone().downcast::<TradelaneEnterMessage>() {
            GameSupport::enter_trade_lane(&(lane as Rc<dyn TradelaneMessage>));
        } else if let Some(jumped) = any.downcast_ref::<ShipJumpedMessage>() {
            if let Some(player) = ContentPlayer::find_by_ship(jumped.ship.get()) {
                player
                    .required_ship()
                    .set_last_jump_object(jumped.gate.get());
            }
        } else if let Some(launched) = any.downcast_ref::<PlayerLaunchedMessage>() {
            GameSupport::create_player_ship(launched.client.get());
        } else if let Some(destroyed) = any.downcast_ref::<ShipDestroyedMessage>() {
            ContentPlayer::require(destroyed.client.get()).set_ship(None);
        } else if let Some(enter) = any.downcast_ref::<SystemEnterMessage>() {
            ContentPlayer::require(enter.client.get()).set_system(enter.system.get());
        } else if let Some(exit) = any.downcast_ref::<SystemExitMessage>() {
            ContentPlayer::require(exit.client.get()).set_system(SystemId::none());
        } else if let Some(arguments) = any.downcast_ref::<BaseEnterMessage>() {
            let client = arguments.client_message_base().client.get();
            ContentPlayer::require(client).set_base(arguments.base.base_2);

            if let Some(base) = BaseInfo::find(arguments.base.base_2) {
                base.load(None);
                base.add_client(client);
            }
        } else if let Some(arguments) = any.downcast_ref::<BaseExitMessage>() {
            let client = arguments.client_message_base().client.get();
            let base = BaseInfo::find(arguments.base.base_2);
            if let Some(player) = ContentPlayer::find(client) {
                if let Some(base) = base {
                    base.remove_client(client);
                }
                player.set_base(BaseId::none());
            }
        } else if let Ok(request) = any.clone().downcast::<BestPathMessage>() {
            if request.from_system.get() == request.to_system.get() {
                GameSupport::send_system_path(&request);
            } else {
                GameSupport::send_gate_path(&request);
            }
        } else if let Some(statistics) = any.downcast_ref::<PlayerStatsMessage>() {
            let client = statistics.client_message_base().client.get();
            if let Some(player) = ContentPlayer::find(client) {
                GameSupport::send_player_stats(client, &player);
            }
        } else if let Some(arguments) = any.downcast_ref::<LocationExitMessage>() {
            ContentPlayer::require(arguments.client_message_base().client.get())
                .room_id
                .set(RoomId::none());
        } else if let Some(arguments) = any.downcast_ref::<LocationEnterMessage>() {
            ContentPlayer::require(arguments.client_message_base().client.get())
                .room_id
                .set(arguments.location_message_base().location);
        } else if let Some(changed) = any.downcast_ref::<PlayerChangedMessage>() {
            ContentPlayer::require(changed.client_message_base().client.get()).update_rank();
        } else if let Some(save) = any.downcast_ref::<WriteSaveMessage>() {
            ContentPlayer::require(save.client).save(&mut save.file.borrow_mut());
        } else if let Ok(loaded) = any.clone().downcast::<CharacterLoadedMessage>() {
            self.load_player(&loaded);
        } else if let Some(logout) = any.downcast_ref::<LogoutMessage>() {
            GameSupport::remove_player(logout.client_message_base().client.get());
        } else if let Some(load) = any.downcast_ref::<LoadGameMessage>() {
            BaseInfo::load_all();
            load.ini.borrow_mut().reset();
            GateLocks::load(&mut load.ini.borrow_mut());
            load.ini.borrow_mut().reset();
            SystemInfo::load_all();
            SystemPaths::initialize();
        } else if let Some(save) = any.downcast_ref::<SaveGameMessage>() {
            GateLocks::save(&mut save.file.borrow_mut());
        }
    }
    fn destruct(&self) {
        ContentData::clear();
        let router = ContentModule::current().message_router.borrow().clone();
        if let Some(router) = router {
            (router as Rc<dyn Any>)
                .downcast::<TimerMessageRouter>()
                .unwrap_or_else(|_| panic!("Specified cast is not valid."))
                .delete();
        }
        content_object_destruct(self);
    }
}

#[derive(Default)]
pub struct GameSupportGroupFeelings {
    pub this: Weak<Self>,
    pub base: ReputationsEnumeratorBase,
    pub feelings: RefCell<Vec<ReputationRelation>>,
    pub reputation: i32,
}

impl GameSupportGroupFeelings {
    pub fn new(reputation: i32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ReputationsEnumeratorBase::new(),
            feelings: RefCell::new(Default::default()),
            reputation,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ReputationsEnumerator for GameSupportGroupFeelings {
    fn reputations_enumerator_base(&self) -> &ReputationsEnumeratorBase {
        &self.base
    }
    fn reputations_enumerator_rc(&self) -> Rc<dyn ReputationsEnumerator> {
        self.rc()
    }
    fn process(&self, group: ReputationGroupId) -> bool {
        let mut entry = ReputationRelation {
            group,
            ..Default::default()
        };
        Reputations::get_group_feelings_towards(self.reputation, group, &mut entry.feeling);
        self.feelings.borrow_mut().push(entry);
        true
    }
}
