use crate::GameRandom;
use crate::common::ArchetypeId;
use crate::common::ClientId;
use crate::common::DamageCause;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquipmentItemVector;
use crate::common::FormationRequestResult;
use crate::common::GoodId;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::ReputationGroupId;
use crate::common::SystemId;
use crate::common::ai::BehaviorType;
use crate::common::ai::NpcCreationType;
use crate::content::ContentModule;
use crate::content::ContentObject;
use crate::content::ContentObjectBase;
use crate::content::ControlledObject;
use crate::content::DockReservation;
use crate::content::EmpathyEvent;
use crate::content::LootProperties;
use crate::content::NpcDirectives;
use crate::content::NpcDirectivesBase;
use crate::content::NpcObjectInfo;
use crate::content::NpcShip;
use crate::content::NpcShipInfo;
use crate::content::ObjectIds;
use crate::content::PhantomLoot;
use crate::content::ReputationInstance;
use crate::content::ReputationScale;
use crate::content::ShipClasses;
use crate::content::TimerMessageRouter;
use crate::content::VectorSet;
use crate::content::comms::GcsDockEvent;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsEventKind;
use crate::content::comms::GcsHandlerKind;
use crate::content::comms::GcsHandlers;
use crate::content::comms::GcsLaunchEvent;
use crate::content::comms::GcsPhantomHandler;
use crate::content::comms::GcsSettings;
use crate::content::directives::NpcDelayDirective;
use crate::content::docking::DockPoints;
use crate::content::docking::DockRequests;
use crate::content::docking::GateLocks;
use crate::content::docking::WingDocking;
use crate::content::messages::AngerMessage;
use crate::content::messages::CombatDriftMessage;
use crate::content::messages::CombatStateMessage;
use crate::content::messages::FleeMessage;
use crate::content::messages::HelpMessage;
use crate::content::messages::InsightsMessage;
use crate::content::messages::JumpgateActivatedMessage;
use crate::content::messages::NewLeaderMessage;
use crate::content::messages::NpcCreatedMessage;
use crate::content::players::ContentPlayer;
use crate::content::players::TradeLaneAccess;
use crate::content::random_missions::Empathy;
use crate::content::random_missions::FactionNames;
use crate::content::space::NpcGroups;
use crate::content::space::ShipQueue;
use crate::content::systems::SystemInfo;
use crate::server::ClientAudio;
use crate::server::ClientAudioMusicSet;
use crate::server::ControllerMessage;
use crate::server::ControllerMessageBase;
use crate::server::Controllers;
use crate::server::DestroyType;
use crate::server::DockHostResponse;
use crate::server::GameApi;
use crate::server::Reputations;
use crate::server::SessionSettings;
use crate::server::messages::CommCompleteMessage;
use crate::server::messages::DamageMessage;
use crate::server::messages::DeathFuseMessage;
use crate::server::messages::DockCancelMessage;
use crate::server::messages::DockRequestMessage;
use crate::server::messages::DockedMessage;
use crate::server::messages::EquipmentLootMessage;
use crate::server::messages::FormationCancelMessage;
use crate::server::messages::FormationRequestMessage;
use crate::server::messages::FreeTerminalMessage;
use crate::server::messages::HailMessage;
use crate::server::messages::HeartbeatMessage;
use crate::server::messages::JumpOutMessage;
use crate::server::messages::LaneCancelMessage;
use crate::server::messages::LaneRequestMessage;
use crate::server::messages::LaunchCompleteMessage;
use crate::server::messages::ManeuverMessage;
use crate::server::messages::ObjectDestroyedMessage;
use crate::server::messages::PhantomEnterMessage;
use crate::server::messages::PhantomLeaveMessage;
use crate::server::messages::PlayerLaunchedMessage;
use crate::server::messages::ShipDestroyedMessage;
use crate::server::messages::ShipJumpedMessage;
use crate::server::messages::ShipRequestMessage;
use crate::server::messages::SystemEnterMessage;
use crate::server::messages::SystemExitMessage;
use crate::server::messages::SystemLoadedMessage;
use crate::server::messages::SystemUnloadedMessage;
use crate::server::messages::TimerExpiredMessage;
use crate::server::players::Player;
use crate::server::space::PhantomListener;
use crate::server::space::SpaceObjects;
use crate::server::space::SpaceObjectsTerminalInfo;
use crate::server::space::StarSystems;
use glam::{Mat3, Vec3};
use liberty_platform::FloatConversion;
use liberty_platform::ListSort;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SPACE_SUPPORT_ATTITUDE_TYPES: Cell<ObjectTypeSet> = Cell::new(ObjectTypeSet::ships().union(ObjectTypeSet::create(&[ObjectType::DockingRing, ObjectType::JumpGate, ObjectType::TradelaneRing, ObjectType::Station, ObjectType::WeaponsPlatform, ObjectType::DestroyableDepot])));
}

#[derive(Default)]
pub struct SpaceSupport {
    pub this: Weak<Self>,
    pub base: ContentObjectBase,
}

fn is_message<T: 'static>(message: &Rc<dyn Any>) -> bool {
    message.is::<T>()
}

fn as_message<T: 'static>(message: &Rc<dyn Any>) -> Option<Rc<T>> {
    message.clone().downcast::<T>().ok()
}

fn npc_ship_of(npc: &Rc<dyn NpcDirectives>) -> Rc<NpcShip> {
    (npc.clone() as Rc<dyn Any>)
        .downcast::<NpcShip>()
        .unwrap_or_else(|_| panic!("Specified cast is not valid."))
}

impl SpaceSupport {
    pub const NAME: &str = "SpaceSupport";
    const ANGER_PER_SECOND: f32 = 10.0;
    const ANGER_PER_DAMAGE: f32 = 50.0;
    const ANGER_WARN: f32 = 25.0;
    const ANGER_HOSTILE: f32 = 50.0;
    const ATTITUDE_EPSILON: f64 = 0.01;
    fn attitude_types() -> ObjectTypeSet {
        SPACE_SUPPORT_ATTITUDE_TYPES.with(Cell::get)
    }
    const ATTITUDE_RANGE: f32 = 5000.0;
    const MAX_OBJECTS: u32 = 32;
    const HOSTILE_ATTITUDE: f32 = -0.6;
    pub const LAUNCH_HAIL_DELAY: i32 = 30;
    pub const ANY_PHANTOM: Option<Rc<PhantomListener>> = None;
    pub const HEARTBEAT_INTERVAL: f32 = 1.0;
    pub const GCS_DOCK_INTERVAL: f32 = 12.0;
    pub const GCS_CHATTER_INTERVAL: f32 = 30.0;
    pub const GCS_COMBAT_INTERVAL: f32 = 3.0;
    pub const GCS_DEFAULT_INTERVAL: f32 = 15.0;
    pub const DEATH_MUSIC_NICKNAME: &str = "music_death";
    pub const LOOT_PLAYER_RANGE: f32 = 5000.0;
    pub fn new(id: u32) -> Rc<Self> {
        let module = ContentModule::current();
        module.space_support_id.set(id);
        Controllers::set_heartbeat_interval(
            module.space_support_id.get(),
            Self::HEARTBEAT_INTERVAL,
        );
        let support = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ContentObjectBase::new(),
        });
        support.init_gcs();
        support
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn handle_dock_request(&self, request: &Rc<DockRequestMessage>) {
        let mut r#type = ObjectType::None;
        SpaceObjects::get_type(request.target.get(), &mut r#type);
        let mut index = if r#type == ObjectType::DockingRing {
            0
        } else {
            -1
        };
        let result = DockRequests::request_dock(
            request.system.get(),
            request.ship.get(),
            request.target.get(),
            &mut index,
            request.no_timeout.get(),
        );
        let system = SystemInfo::get(request.system.get());
        if result != DockHostResponse::Dock {
            let event = GcsDockEvent::new(system.as_ref());
            if index != -1 {
                let terminal = SpaceObjectsTerminalInfo::new();
                SpaceObjects::get_terminal_info(request.target.get(), index, &terminal);
                event.dock_type.set(terminal.r#type.get());
            } else {
                let classes = DockPoints::get_class_set(
                    &SystemInfo::require(request.system.get()).require_ship(request.ship.get()),
                );
                event
                    .dock_type
                    .set(DockPoints::get_dock_type(request.target.get(), &classes));
            }
            event.base.sender.set(request.target.get());
            event.base.receiver.set(request.ship.get());
            event.dock_index.set(index);
            event.response.set(result);
            ContentModule::current()
                .gcs_manager
                .handle(&(event as Rc<dyn GcsEvent>));
        }
        if result == DockHostResponse::ProceedDock {
            let mut target_type = ObjectType::None;
            SpaceObjects::get_type(request.target.get(), &mut target_type);
            SpaceObjects::dock(
                request.ship.get(),
                request.target.get(),
                index,
                DockHostResponse::ProceedDock,
            );
            if !target_type.is_gate() {
                let players =
                    target_type == ObjectType::DockingRing || target_type == ObjectType::Station;
                WingDocking::dock_followers(
                    request.system.get(),
                    request.ship.get(),
                    false,
                    players,
                );
            } else {
                WingDocking::dock_followers_at_once(
                    request.system.get(),
                    request.ship.get(),
                    request.target.get(),
                    index,
                );
            }
        } else if result == DockHostResponse::DockInUse {
            let waiting = DockReservation::new();
            waiting.system.set(request.system.get());
            waiting.target.set(request.target.get());
            waiting.scripted.set(false);
            waiting.dock_point_index.set(index);
            waiting.ship.set(request.ship.get());
            waiting.at_point.set(false);
            let mut behind_players = true;
            if ContentPlayer::find_by_ship(waiting.ship.get()).is_none()
                && !WingDocking::has_player_in_group(
                    &SystemInfo::require(request.system.get()),
                    waiting.ship.get(),
                )
            {
                let npc =
                    SystemInfo::require(request.system.get()).find_npc_ship(waiting.ship.get());
                behind_players = npc.is_some_and(|npc| {
                    npc.creation_type == NpcCreationType::Mission
                        || npc.creation_type == NpcCreationType::Encounter
                });
            }
            let module = ContentModule::current();
            let mut before = None;
            if behind_players {
                before = module.dock_queue.first();
                while let Some(node) = before.clone() {
                    if ContentPlayer::find_by_ship(node.value().ship.get()).is_none() {
                        break;
                    }
                    before = node.next();
                }
            }
            match before {
                Some(before) => {
                    module.dock_queue.add_before(&before, waiting);
                }
                None => {
                    module.dock_queue.add_last(waiting);
                }
            }
            SpaceObjects::dock(
                request.ship.get(),
                request.target.get(),
                -1,
                DockHostResponse::DockInUse,
            );
        } else if result == DockHostResponse::DockDenied
            || result == DockHostResponse::AccessDenied
            || result == DockHostResponse::Hostile
            || result == DockHostResponse::Dock
        {
            SpaceObjects::dock(request.ship.get(), request.target.get(), index, result);
        }
    }
    pub fn on_damage(&self, info: &Rc<DamageMessage>) {
        Self::react_to_damage(info);
    }
    pub fn on_kill(&self, npc: &Rc<dyn ControlledObject>, killer: ObjectId) {
        let Some(player) = ContentPlayer::find_by_ship(killer) else {
            return;
        };
        if player.attack_clamp.get() {
            return;
        }
        let mut reputation = 0;
        SpaceObjects::get_reputation(npc.controlled_object_base().id.get(), &mut reputation);
        let mut faction = ReputationGroupId::default();
        Reputations::get_affiliation(reputation, &mut faction);
        let change = Empathy::get_for_event(faction, EmpathyEvent::ObjectDestruction);
        if change != ReputationScale::NEUTRAL {
            Empathy::apply_bribe(player.get_reputation(), change, faction, true);
        }
    }
    pub fn update_attitudes() {
        let multiplayer = !SessionSettings::current().story;
        for system in SystemInfo::get_all().values() {
            let players = system.get_players().base.borrow().clone();
            for player in players {
                if player.ship.borrow().is_some() {
                    Self::update_player_attitudes(system, &player, multiplayer);
                }
            }
        }
    }
    fn react_to_damage(info: &Rc<DamageMessage>) {
        let hit = DamageMessage::duplicate(info);
        if hit.cause.get() < DamageCause::Gun || hit.cause.get() > DamageCause::Mine {
            return;
        }
        if ContentPlayer::find_by_ship(hit.inflictor.get()).is_none()
            || hit.inflictor.get() == hit.object.get()
        {
            return;
        }
        let mut parent = ObjectId::none();
        if SpaceObjects::get_solar_parent(hit.object.get(), &mut parent) {
            hit.object.set(parent);
        }
        let mut r#type = ObjectType::None;
        if hit.object.get() != ObjectId::none() {
            SpaceObjects::get_type(hit.object.get(), &mut r#type);
            if !r#type.is_ship()
                && !(r#type == ObjectType::Satellite
                    || r#type == ObjectType::Station
                    || r#type == ObjectType::WeaponsPlatform
                    || r#type == ObjectType::DestroyableDepot
                    || r#type == ObjectType::MissionSatellite)
            {
                return;
            }
        }
        let mut inflictor_reputation = -1;
        SpaceObjects::get_reputation(hit.inflictor.get(), &mut inflictor_reputation);
        let mut inflictor_faction = ReputationGroupId::none();
        Reputations::get_affiliation(inflictor_reputation, &mut inflictor_faction);
        let mut victim_reputation = -1;
        SpaceObjects::get_reputation(hit.object.get(), &mut victim_reputation);
        let mut victim_faction = ReputationGroupId::none();
        Reputations::get_affiliation(victim_reputation, &mut victim_faction);
        if r#type == ObjectType::DestroyableDepot
            && hit.relative_health.get() <= 0.0
            && hit.equipment_type.get() == EquipType::CargoPod
        {
            Empathy::apply_bribe(inflictor_reputation, -0.1, victim_faction, true);
        }
        if inflictor_reputation == -1
            || victim_reputation == -1
            || (inflictor_faction == ReputationGroupId::none()
                && victim_faction == ReputationGroupId::none())
        {
            return;
        }
        let mut player_attitude = 0.0f32;
        Reputations::get_attitude(
            inflictor_reputation,
            victim_reputation,
            &mut player_attitude,
        );
        let mut attitude = 0.0f32;
        Reputations::get_attitude(victim_reputation, inflictor_reputation, &mut attitude);
        if player_attitude <= ReputationScale::HOSTILE
            || attitude <= ReputationScale::HOSTILE
            || attitude >= ReputationScale::FRIENDLY_MAXIMUM
        {
            return;
        }
        let mut now = 0.0f64;
        GameApi::get_game_time(&mut now);
        let system = SystemInfo::require(hit.system.get());
        let Some(npc) = system.find_object(hit.inflictor.get()) else {
            return;
        };
        if let Some(player) = ContentPlayer::find_by_ship(hit.inflictor.get()) {
            let ship = player.ship.borrow().clone();
            if player.mission.get() != 0 && ship.is_some_and(|ship| ship.is_in_combat()) {
                return;
            }
        }
        let mut attacker = None;
        if !npc.get_attacker(hit.object.get(), &mut attacker) {
            return;
        }
        let attacker = attacker.expect("The attacker was found.");
        let message = AngerMessage::new();
        message.player_ship.set(hit.inflictor.get());
        message.object.set(hit.object.get());
        message.system.set(system.get_id());
        if hit.cause.get() == DamageCause::Missile
            || hit.cause.get() == DamageCause::CruiseDisruptor
        {
            message.hostile.set(true);
            Controllers::send_message(
                ObjectIds::ALL,
                &(message.clone() as Rc<dyn ControllerMessage>),
            );
            Reputations::set_attitude(
                victim_reputation,
                inflictor_reputation,
                ReputationScale::HOSTILE_MAXIMUM,
            );
            return;
        }
        let mut elapsed = (now - attacker.last_attack_time.get() as f64) as f32;
        attacker.last_attack_time.set(now as f32);
        if attacker.ship.get() != hit.object.get() {
            attacker.ship.set(hit.object.get());
            attacker.anger_time.set(now as f32);
            elapsed = 0.0;
        }
        if elapsed as f64 > 1.0 {
            attacker.anger_time.set(now as f32);
        }
        if ((now - attacker.anger_time.get() as f64) as f32) > 1.0 {
            attacker.anger_time.set(now as f32);
            attacker
                .anger
                .set(attacker.anger.get() + Self::ANGER_PER_SECOND);
        }
        attacker
            .anger
            .set(attacker.anger.get() + hit.relative_damage.get() * Self::ANGER_PER_DAMAGE);
        if attacker.anger.get() >= Self::ANGER_HOSTILE && !attacker.hostile.get() {
            attacker.hostile.set(true);
            message.hostile.set(true);
            Controllers::send_message(
                ObjectIds::ALL,
                &(message.clone() as Rc<dyn ControllerMessage>),
            );
            Reputations::set_attitude(
                victim_reputation,
                inflictor_reputation,
                ReputationScale::HOSTILE_MAXIMUM,
            );
            let ship = system.find_npc_ship(hit.object.get());
            if let Some(ship) = ship {
                let leader = ship.npc_directives_base().leader.get();
                if leader != -1 {
                    let members = system.ships.borrow().clone();
                    for member in members {
                        if member.npc_directives_base().leader.get() == leader {
                            let mut reputation = -1;
                            SpaceObjects::get_reputation(member.get_id(), &mut reputation);
                            Reputations::set_attitude(
                                reputation,
                                inflictor_reputation,
                                ReputationScale::HOSTILE_MAXIMUM,
                            );
                        }
                    }
                }
            }
        } else if attacker.anger.get() > Self::ANGER_WARN && !attacker.warned.get() {
            attacker.warned.set(true);
            message.hostile.set(false);
            Controllers::send_message(
                ObjectIds::ALL,
                &(message.clone() as Rc<dyn ControllerMessage>),
            );
        }
    }
    fn read_reputation_object(
        system: &Rc<SystemInfo>,
        players: &Rc<VectorSet<Rc<ContentPlayer>>>,
        multiplayer: bool,
        id: ObjectId,
        object: &Rc<SpaceSupportReputationObject>,
    ) {
        object.clear();
        object.object.set(id);
        let player_list = players.base.borrow().clone();
        for player in player_list {
            let ship = player.ship.borrow().clone();
            if let Some(ship) = ship
                && ship.get_id() == id
            {
                object.is_player.set(true);
            }
        }
        if object.object.get() == ObjectId::none() {
            return;
        }
        let mut skip = false;
        if let Some(npc) = system.find_npc_ship(id) {
            if !multiplayer
                && (npc.creation_type == NpcCreationType::Mission
                    || npc.creation_type == NpcCreationType::Encounter)
            {
                skip = true;
            }
            if npc.in_trade_lane() {
                skip = true;
            }
        }
        let left_alone = system.get_solars();
        if (!multiplayer && left_alone.contains(&id)) || skip {
            object.valid.set(false);
            return;
        }
        let mut orientation = Mat3::default();
        let mut position = object.position.get();
        let located = SpaceObjects::get_location_orientation(
            object.object.get(),
            &mut position,
            &mut orientation,
        );
        object.position.set(position);
        object.r#type.set(ObjectType::None);
        let mut r#type = object.r#type.get();
        SpaceObjects::get_type(object.object.get(), &mut r#type);
        object.r#type.set(r#type);
        let mut reputation = object.reputation.get();
        let mut has_reputation = true;
        let mut needs_reputation = !object.r#type.get().is_solar();
        if !needs_reputation {
            has_reputation =
                SpaceObjects::get_solar_reputation(object.object.get(), &mut reputation);
            needs_reputation = !has_reputation;
        }
        if needs_reputation {
            has_reputation = SpaceObjects::get_reputation(object.object.get(), &mut reputation);
        }
        object.reputation.set(reputation);
        let mut affiliation = object.affiliation.get();
        let affiliated = Reputations::get_affiliation(object.reputation.get(), &mut affiliation);
        object.affiliation.set(affiliation);
        if !located || !has_reputation || !affiliated {
            object.object.set(ObjectId::none());
            object.valid.set(false);
        }
    }
    fn is_usable(object: &Rc<SpaceSupportReputationObject>) -> bool {
        object.valid.get() && object.object.get() != ObjectId::none()
    }
    fn is_near(
        first: &Rc<SpaceSupportReputationObject>,
        second: &Rc<SpaceSupportReputationObject>,
    ) -> bool {
        first.position.get().distance(second.position.get()) <= Self::ATTITUDE_RANGE
    }
    fn take_sides(
        taker: &Rc<SpaceSupportReputationObject>,
        enemy: &Rc<SpaceSupportReputationObject>,
        friend_object: &Rc<SpaceSupportReputationObject>,
        system: SystemId,
    ) {
        Reputations::set_attitude(
            taker.reputation.get(),
            enemy.reputation.get(),
            Self::HOSTILE_ATTITUDE,
        );
        let message = HelpMessage::new();
        message.base.system.set(system);
        message.base.ship.set(taker.object.get());
        message.base.object.set(friend_object.object.get());
        Controllers::send_message(
            ContentModule::current().space_support_id.get(),
            &(message as Rc<dyn ControllerMessage>),
        );
    }
    fn update_player_attitudes(
        system: &Rc<SystemInfo>,
        player: &Rc<ContentPlayer>,
        multiplayer: bool,
    ) {
        let players = system.get_players();
        let position = player.required_ship().get_position();
        let mut ids = [ObjectId::default(); Self::MAX_OBJECTS as usize];
        let mut count: u32 = 0;
        StarSystems::scan_objects(
            system.get_id(),
            &mut ids,
            Self::MAX_OBJECTS,
            position,
            Self::ATTITUDE_RANGE,
            Self::attitude_types(),
            &mut count,
        );
        let objects = ContentModule::current().reputation_objects.clone();
        for object_index in 0..count as usize {
            Self::read_reputation_object(
                system,
                &players,
                multiplayer,
                ids[object_index],
                &objects[object_index],
            );
        }
        for from_index in 0..count as usize {
            if !Self::is_usable(&objects[from_index]) {
                continue;
            }
            for to_index in 0..count as usize {
                if !Self::is_usable(&objects[to_index]) {
                    continue;
                }
                if from_index == to_index {
                    objects[from_index].attitudes.borrow_mut()[to_index] = 0.0;
                } else {
                    let mut attitude = objects[from_index].attitudes.borrow()[to_index];
                    Reputations::get_attitude(
                        objects[from_index].reputation.get(),
                        objects[to_index].reputation.get(),
                        &mut attitude,
                    );
                    objects[from_index].attitudes.borrow_mut()[to_index] = attitude;
                }
            }
        }
        for observer_index in 0..count as usize {
            let observer = &objects[observer_index];
            if !Self::is_usable(observer) || observer.affiliation.get() == ReputationGroupId::none()
            {
                continue;
            }
            for liked_index in 0..count as usize {
                let liked = &objects[liked_index];
                if observer_index == liked_index
                    || !Self::is_usable(liked)
                    || !Self::is_near(observer, liked)
                {
                    continue;
                }
                let observer_to_liked = observer.attitudes.borrow()[liked_index];
                if observer_to_liked < ReputationScale::FRIENDLY {
                    continue;
                }
                for (rival_index, rival) in objects[..count as usize].iter().enumerate() {
                    if liked_index == rival_index || !Self::is_usable(rival) {
                        continue;
                    }
                    if (liked.is_player.get() && rival.is_player.get())
                        || (liked.affiliation.get() == ReputationGroupId::none()
                            && rival.affiliation.get() == ReputationGroupId::none())
                    {
                        continue;
                    }
                    if observer.r#type.get() == ObjectType::TradelaneRing
                        && (liked.r#type.get() == ObjectType::TradelaneRing
                            || rival.r#type.get() == ObjectType::TradelaneRing)
                    {
                        continue;
                    }
                    if !Self::is_near(liked, rival) {
                        continue;
                    }
                    let observer_to_rival = observer.attitudes.borrow()[rival_index];
                    if observer_to_rival < ReputationScale::HOSTILE {
                        continue;
                    }
                    let hostile = if rival.affiliation.get() == ReputationGroupId::none() {
                        liked.attitudes.borrow()[rival_index] <= ReputationScale::HOSTILE
                    } else {
                        rival.attitudes.borrow()[liked_index] <= ReputationScale::HOSTILE
                    };
                    if !hostile {
                        continue;
                    }
                    let observer_likes_rival = observer_to_rival >= ReputationScale::FRIENDLY;
                    if liked.affiliation.get() == ReputationGroupId::none() {
                        if !observer_likes_rival {
                            continue;
                        }
                        let mut reputation = 0.0f32;
                        Reputations::get_reputation_group_feelings(
                            liked.reputation.get(),
                            rival.affiliation.get(),
                            &mut reputation,
                        );
                        let unchanged = ((reputation - rival.attitudes.borrow()[liked_index]).abs()
                            as f64)
                            < Self::ATTITUDE_EPSILON + Self::ATTITUDE_EPSILON;
                        if !unchanged {
                            if observer_to_liked < ReputationScale::FRIENDLY_MAXIMUM {
                                Self::take_sides(observer, liked, rival, system.get_id());
                            }
                        } else if observer_to_rival < ReputationScale::FRIENDLY_MAXIMUM {
                            Self::take_sides(observer, rival, liked, system.get_id());
                        }
                    } else if !observer_likes_rival
                        && observer_to_rival < ReputationScale::FRIENDLY_MAXIMUM
                        && observer_to_rival > ReputationScale::HOSTILE
                    {
                        Self::take_sides(observer, rival, liked, system.get_id());
                    }
                }
            }
        }
    }
    pub fn pick_leader(&self, wing: &mut Vec<Rc<dyn NpcDirectives>>) -> Rc<NpcShip> {
        let large_ships = NicknameId::create(Some("LARGE_SHIPS"));
        let mut best_index: i32 = -1;
        let mut best: Option<Rc<NpcShip>> = None;
        for (index, member) in wing.iter().enumerate() {
            if !member.is_npc_ship() {
                continue;
            }
            let ship = npc_ship_of(member);
            if let Some(best) = &best {
                let large = ship.is_class_member(large_ships);
                let best_large = best.is_class_member(large_ships);
                if if large != best_large {
                    !large
                } else {
                    best.get_rank() >= ship.get_rank()
                } {
                    continue;
                }
            }
            best = Some(ship);
            best_index = index as i32;
        }
        let leader = npc_ship_of(&wing[best_index as usize]);
        wing.remove(best_index as usize);
        wing.insert(0, leader.clone());
        leader
    }
    pub fn replace_leader(&self, leader: Option<&Rc<NpcShip>>) -> bool {
        let Some(leader) = leader else {
            return false;
        };
        let leader_npc = leader.clone() as Rc<dyn NpcDirectives>;
        if NpcDirectivesBase::is_follower(&leader_npc) {
            return false;
        }
        let followers = NpcGroups::collect_followers(leader.get_leader_id());
        let mut npcs: Vec<Rc<dyn NpcDirectives>> = Vec::new();
        let mut players: Vec<Rc<dyn NpcDirectives>> = Vec::new();
        for follower in followers {
            if NpcDirectivesBase::is_follower(&follower) {
                if ContentPlayer::find_by_ship(follower.get_id()).is_none() {
                    npcs.push(follower);
                } else {
                    players.push(follower);
                }
            }
        }
        if npcs.is_empty() {
            for player in &players {
                NpcGroups::leave_group(player);
            }
            return false;
        }
        npcs.extend(players);
        let new_leader = self.pick_leader(&mut npcs);
        NpcGroups::form_ships(&mut npcs, &leader.required_formation(), false);
        for follower in &npcs {
            NpcDelayDirective::resume_squad_wait(follower);
        }
        new_leader.copy_directives(&leader_npc);
        let behavior = leader.behavior.object.borrow().clone();
        new_leader.set_behavior_new_behavior_reset(behavior.as_ref(), true, false);
        let message: Rc<dyn ControllerMessage> = Rc::new_cyclic(|this| NewLeaderMessage {
            this: this.clone(),
            base: ControllerMessageBase::new(),
            ships: vec![new_leader.clone(), leader.clone()],
        });
        Controllers::send_message(ObjectIds::ALL, &message);
        true
    }
    pub fn leave_leader(ship: Option<&Rc<dyn NpcDirectives>>) {
        if let Some(ship) = ship {
            let leader = ship.npc_directives_base().leader.get();
            if leader != -1 {
                WingDocking::cancel_leader_dock(ship, leader);
                ship.set_leader(-1, 0, None);
            }
        }
    }
    pub fn update_solar_attitudes(&self, system: SystemId, client: ClientId) {
        let mut ship = ObjectId::none();
        Player::get_ship(client, &mut ship);
        if ship == ObjectId::none() {
            return;
        }
        let mut objects = vec![ObjectId::default(); 1000];
        let mut count: u32 = 0;
        StarSystems::scan_objects(
            system,
            &mut objects,
            1000,
            Vec3::ZERO,
            f32::MAX,
            ObjectTypeSet::solars(),
            &mut count,
        );
        let mut player_reputation = -1;
        if !SpaceObjects::get_reputation(ship, &mut player_reputation) || player_reputation == -1 {
            return;
        }
        for &object in &objects[..count as usize] {
            let mut solar_reputation = -1;
            let mut affiliation = ReputationGroupId::none();
            if SpaceObjects::get_solar_reputation(object, &mut solar_reputation)
                && Reputations::get_affiliation(solar_reputation, &mut affiliation)
            {
                let mut attitude = 0.0f32;
                let mut reputation = 0.0f32;
                Reputations::get_attitude(solar_reputation, player_reputation, &mut attitude);
                Reputations::get_reputation_group_feelings(
                    player_reputation,
                    affiliation,
                    &mut reputation,
                );
                if ((attitude - reputation).abs() as f64) > 0.01 {
                    Reputations::set_attitude(solar_reputation, player_reputation, reputation);
                }
            }
        }
    }
    fn init_gcs_mission_kinds() -> Vec<GcsEventKind> {
        vec![
            GcsEventKind::Damage,
            GcsEventKind::Kill,
            GcsEventKind::Insights,
            GcsEventKind::AllClear,
            GcsEventKind::NoEngagement,
            GcsEventKind::CombatDrift,
            GcsEventKind::Flight,
            GcsEventKind::FriendlyFire,
            GcsEventKind::NewLeader,
        ]
    }
    pub fn init_gcs(&self) {
        let module = ContentModule::current();
        module.gcs_handlers.add(GcsHandlerKind::Phantom);
        module.gcs_handlers.add(GcsHandlerKind::Combat);
        module.gcs_handlers.add(GcsHandlerKind::Chatter);
        GcsSettings::set_interval(GcsEventKind::Docking, Self::GCS_DOCK_INTERVAL);
        GcsSettings::set_interval(GcsEventKind::Chatter, Self::GCS_CHATTER_INTERVAL);
        GcsSettings::set_default_interval(Self::GCS_DEFAULT_INTERVAL as f64);
        GcsSettings::set_chance(GcsEventKind::Kill, 0.4);
        GcsSettings::set_chance(GcsEventKind::Damage, 0.05);
        GcsSettings::set_interval(GcsEventKind::Damage, Self::GCS_COMBAT_INTERVAL * 2.0);
        GcsSettings::set_interval(GcsEventKind::Kill, 0.0);
        GcsSettings::set_interval(GcsEventKind::Insights, Self::GCS_COMBAT_INTERVAL * 2.0);
        GcsSettings::set_interval(GcsEventKind::Engage, Self::GCS_COMBAT_INTERVAL);
        GcsSettings::set_interval(GcsEventKind::AllClear, Self::GCS_COMBAT_INTERVAL);
        GcsSettings::set_interval(GcsEventKind::NoEngagement, Self::GCS_COMBAT_INTERVAL);
        GcsSettings::set_interval(GcsEventKind::CombatDrift, Self::GCS_COMBAT_INTERVAL);
        GcsSettings::set_interval(GcsEventKind::Flight, Self::GCS_COMBAT_INTERVAL);
        GcsSettings::set_interval(GcsEventKind::FriendlyFire, Self::GCS_COMBAT_INTERVAL);
        GcsSettings::set_interval(GcsEventKind::NewLeader, Self::GCS_COMBAT_INTERVAL);
        for kind in Self::init_gcs_mission_kinds() {
            GcsSettings::add_sender_kind(kind);
            GcsSettings::add_receiver_kind(kind);
        }
    }
    pub fn update_space(delta: f32) {
        for system in SystemInfo::get_all().values() {
            if system.has_player_in_space() {
                system.update_ships(Self::HEARTBEAT_INTERVAL);
                system.despawn_far_solars();
            }
        }
        DockRequests::update_dock_reservations();
        ShipQueue::create_queued_ships();
        Self::update_attitudes();
        let players: Vec<Rc<ContentPlayer>> = ContentModule::current()
            .players
            .borrow()
            .values()
            .cloned()
            .collect();
        for player in players {
            let ship = player.ship.borrow().clone();
            if let Some(ship) = ship {
                ship.update(delta);
            }
        }
        ContentModule::current().gcs_manager.update(delta);
    }
    pub fn clear_ship_queue() {
        let module = ContentModule::current();
        let queues: Vec<Vec<Rc<NpcShipInfo>>> = module
            .queued_npc_ships
            .borrow()
            .values()
            .rev()
            .map(|waiting| waiting.values())
            .collect();
        for waiting in queues {
            for info in waiting {
                info.delete();
            }
        }
        module.queued_npc_ships.borrow_mut().clear();
    }
    pub fn ship_destroyed(support: &Rc<SpaceSupport>, destroyed: &Rc<ObjectDestroyedMessage>) {
        let ship = destroyed.object.get();
        let module = ContentModule::current();
        let players: Vec<Rc<ContentPlayer>> = module.players.borrow().values().cloned().collect();
        for player in &players {
            if player.maneuver_target.get() == ship {
                player.maneuver_target.set(ObjectId::none());
            }
        }
        let system = SystemInfo::get(destroyed.system.get());
        if let Some(system) = &system {
            system.leave_trade_lane(ship, ObjectId::none());
            if let Some(npc) = system.find_ship(ship) {
                let npc_ship = if npc.is_npc_ship() {
                    Some(npc_ship_of(&npc))
                } else {
                    None
                };
                let mut replaced = false;
                if destroyed.r#type.get() == DestroyType::Fuse {
                    let mut player = ObjectId::none();
                    let mut any = ObjectId::none();
                    npc.get_top_threats(&mut player, &mut any);
                    if player != ObjectId::none() && player == any {
                        support.make_loot(
                            system,
                            npc.controlled_object_base().id.get(),
                            &destroyed.loot,
                            true,
                        );
                    } else {
                        destroyed.loot.equip.borrow_mut().clear();
                    }
                    support.on_kill(
                        &(npc.clone() as Rc<dyn ControlledObject>),
                        if player != ObjectId::none() {
                            player
                        } else {
                            destroyed.killer.get()
                        },
                    );
                    if let Some(npc_ship) = &npc_ship {
                        replaced = support.replace_leader(Some(npc_ship));
                    }
                    if let Some(killer) = ContentPlayer::find_by_ship(destroyed.killer.get()) {
                        killer.add_ship_kill(npc.npc_directives_base().ship_archetype);
                    }
                }
                if let Some(npc_ship) = &npc_ship
                    && !replaced
                    && npc_ship.get_behavior().is_some()
                {
                    npc_ship.behavior.required().set_owner(None);
                }
            }
        }
        if destroyed.owner_player.get() != ClientId::none()
            && destroyed.r#type.get() == DestroyType::Fuse
        {
            let mut music = ClientAudioMusicSet::new();
            music.override_music = GameApi::get_nickname_id(Some(Self::DEATH_MUSIC_NICKNAME));
            music.play_once = true;
            ClientAudio::set_music(destroyed.owner_player.get(), music);
        }
        let queued = module
            .queued_npc_ships
            .borrow()
            .get(&ship)
            .map(|waiting| waiting.values());
        if let Some(queued) = queued {
            for info in queued {
                info.delete();
            }
        }
        module.queued_npc_ships.borrow_mut().remove(&ship);
        GateLocks::unlock_gate_for_npcs(ship);
        GateLocks::unlock_gate(ClientId::all(), ship);
        if let Some(system) = &system {
            system.remove_ship(ship, true);
            system.remove_solar(ship);
        }
        DockRequests::cancel_dock(ship, false);
        let pending = module
            .pending_dock_activations
            .borrow()
            .iter()
            .position(|activation| activation.object.get() == ship);
        if let Some(pending) = pending {
            module.pending_dock_activations.borrow_mut().remove(pending);
        }
        let active = module
            .dock_activations
            .borrow()
            .iter()
            .position(|activation| activation.object.get() == ship);
        if let Some(active) = active {
            module.dock_activations.borrow_mut().remove(active);
        }
    }
    pub fn player_launched(support: &Rc<SpaceSupport>, launched: &Rc<PlayerLaunchedMessage>) {
        if !SessionSettings::current().story {
            support.update_solar_attitudes(launched.system.get(), launched.client.get());
        }
        let mut r#type = ObjectType::None;
        if !SpaceObjects::get_type(launched.dock_object.get(), &mut r#type) || !r#type.is_dockable()
        {
            return;
        }
        let reservation = DockReservation::new();
        reservation.system.set(launched.system.get());
        reservation.target.set(launched.dock_object.get());
        reservation.dock_point_index.set(launched.dock_index.get());
        let mut reserved_ship = reservation.ship.get();
        Player::get_ship(launched.client.get(), &mut reserved_ship);
        reservation.ship.set(reserved_ship);
        reservation.at_point.set(true);
        ContentModule::current()
            .dock_requests
            .add_last(DockReservation::duplicate(&reservation));
        if r#type == ObjectType::Station || r#type == ObjectType::Capital {
            let handler = GcsHandlers::require(GcsHandlerKind::Phantom) as Rc<dyn Any>;
            let phantom = handler
                .downcast::<GcsPhantomHandler>()
                .unwrap_or_else(|_| panic!("Specified cast is not valid."));
            phantom.add_pending_hail(
                reservation.ship.get(),
                Self::ANY_PHANTOM.as_ref(),
                Self::LAUNCH_HAIL_DELAY,
            );
        }
        let event = GcsLaunchEvent::new(SystemInfo::get(launched.system.get()).as_ref());
        let terminal = SpaceObjectsTerminalInfo::new();
        SpaceObjects::get_terminal_info(
            reservation.target.get(),
            reservation.dock_point_index.get(),
            &terminal,
        );
        event.dock_type.set(terminal.r#type.get());
        event.base.sender.set(reservation.target.get());
        event.base.receiver.set(reservation.ship.get());
        ContentModule::current()
            .gcs_manager
            .handle(&(event as Rc<dyn GcsEvent>));
    }
    pub fn player_entered(entered: &Rc<SystemEnterMessage>) {
        if let Some(system) = SystemInfo::get(entered.system.get()) {
            let player = ContentPlayer::require(entered.client.get());
            system.add_player(&player);
            let ship = player.ship.borrow().clone();
            if let Some(ship) = ship {
                ship.npc_directives_base().being_scanned.set(false);
                ship.reset_threats();
            }
        }
        let mut r#type = ObjectType::None;
        if entered.gate.get() != ObjectId::none()
            && SpaceObjects::get_type(entered.gate.get(), &mut r#type)
            && r#type == ObjectType::AirlockGate
        {
            let reservation = DockReservation::new();
            reservation.system.set(entered.system.get());
            reservation.target.set(entered.gate.get());
            reservation.dock_point_index.set(0);
            let mut reserved_ship = reservation.ship.get();
            Player::get_ship(entered.client.get(), &mut reserved_ship);
            reservation.ship.set(reserved_ship);
            reservation.at_point.set(true);
            ContentModule::current().dock_requests.add_last(reservation);
        }
    }
    pub fn player_left(left: &Rc<SystemExitMessage>) {
        if !left.system.get().is_valid() || !ContentPlayer::any_in_system(left.system.get()) {
            Self::clear_ship_queue();
        }
        let Some(system) = SystemInfo::get(left.system.get()) else {
            return;
        };
        let player = ContentPlayer::require(left.client.get());
        let ship = player.ship.borrow().clone();
        if let Some(ship) = ship {
            let entry = ShipQueue::find_dock_entry(
                &ContentModule::current().dock_requests,
                ship.controlled_object_base().id.get(),
            );
            if let Some(entry) = entry
                && entry.value().system.get() != left.to_system.get()
            {
                DockRequests::release_dock_reservation(&entry);
            }
        }
        system.remove_player(&player);
    }
    pub fn make_loot(
        &self,
        system: &Rc<SystemInfo>,
        ship: ObjectId,
        loot: &Rc<EquipmentItemVector>,
        phantom: bool,
    ) {
        {
            let mut items = loot.equip.borrow_mut();
            ListSort::sort_as_visual_cpp(&mut items, |first, second| {
                first
                    .get_archetype_id()
                    .compare_to(second.get_archetype_id())
                    < 0
            });
            let mut index = 0;
            while index < items.len() {
                let equipment = items[index].clone();
                while index + 1 < items.len()
                    && items[index + 1].get_archetype_id() == equipment.get_archetype_id()
                {
                    equipment.set_count(
                        equipment
                            .get_count()
                            .wrapping_add(items[index + 1].get_count()),
                    );
                    items.remove(index + 1);
                }
                index += 1;
            }
        }
        let Some(npc) = system.find_ship(ship) else {
            return;
        };
        let mut players = Vec::new();
        let mut worth = 0.0f32;
        system.get_players_near(npc.get_position(), Self::LOOT_PLAYER_RANGE, &mut players);
        for player in &players {
            worth += player.get_worth();
        }
        let items = loot.equip.borrow().clone();
        for equipment in &items {
            let total_worth = FloatConversion::float_to_int(worth);
            let mut good = GoodId::none();
            let mut commodity = false;
            GameApi::translate_archetype_to_good(equipment.get_archetype_id(), &mut good);
            GameApi::is_commodity(good, &mut commodity);
            let properties = match LootProperties::find(good) {
                Some(properties) => properties,
                None => {
                    if commodity {
                        LootProperties::find_default_commodity_loot()
                    } else {
                        LootProperties::find_default_equipment_loot()
                    }
                }
            };
            let item_count = equipment.get_count();
            let mut count = 0;
            if total_worth >= properties.min_worth.get() {
                let excess = total_worth.wrapping_sub(properties.min_worth.get());
                let mut droppable = 0;
                if excess > 0 {
                    droppable = item_count;
                    let multiplier = properties.worth_multiplier.get();
                    if multiplier != 0 {
                        let share = excess.wrapping_div(multiplier);
                        droppable = FloatConversion::double_to_int(
                            ((if item_count < share {
                                item_count
                            } else {
                                share
                            }) as f64
                                + 0.5)
                                .floor(),
                        );
                    }
                }
                let most = properties.min_drop.get().wrapping_add(droppable);
                droppable = if properties.max_drop.get() < most {
                    properties.max_drop.get()
                } else {
                    most
                };
                let amount = (if item_count < droppable {
                    item_count
                } else {
                    droppable
                }) as f32
                    * properties.drop_chance.get();
                let mut drop = FloatConversion::double_to_int((amount as f64).floor());
                if GameRandom::chance(amount - amount.floor()) {
                    drop = drop.wrapping_add(1);
                }
                count = if properties.max_drop_large.get() < drop {
                    properties.max_drop_large.get()
                } else {
                    drop
                };
            }
            equipment
                .status
                .set((GameRandom::fraction() * 0.3f32 as f64 + 0.5) as f32);
            equipment.set_count(count);
        }
        if phantom && npc.is_npc_ship() && npc.get_affiliation() != ReputationGroupId::nomads() {
            let mut phantoms = Vec::new();
            PhantomLoot::get(npc_ship_of(&npc).get_rank(), &mut phantoms);
            for loot_type in &phantoms {
                if GameRandom::chance(loot_type.chance.get()) {
                    let equipment = EquipmentItem::new();
                    equipment
                        .archetype_id
                        .set(ArchetypeId::new(loot_type.nickname.get().get_id()));
                    equipment.set_count(GameRandom::range(
                        loot_type.min_drop.get(),
                        loot_type.max_drop.get(),
                    ) as i32);
                    loot.equip.borrow_mut().push(equipment);
                }
            }
        }
    }
    pub fn player_loot(&self, message: &Rc<EquipmentLootMessage>) {
        if ContentPlayer::find_by_ship(message.inflictor.get()).is_none() {
            message.item.set_count(0);
            return;
        }
        let loot = EquipmentItemVector::new();
        loot.equip
            .borrow_mut()
            .push(EquipmentItem::duplicate(&message.item));
        self.make_loot(
            &SystemInfo::require(message.system.get()),
            message.object.get(),
            &loot,
            false,
        );
        let first = loot.equip.borrow()[0].clone();
        message.item.copy_from(&first);
    }
    pub fn deactivate_lane(&self, request: &Rc<dyn ShipRequestMessage>) {
        let base = request.ship_request_message_base();
        SpaceObjects::activate_lane_ring(base.target.get(), false, base.ship.get());
    }
    pub fn request_lane(&self, request: &Rc<LaneRequestMessage>) {
        let mut r#type = ObjectType::None;
        SpaceObjects::get_type(request.target.get(), &mut r#type);
        let mut response = DockHostResponse::Dock;
        if r#type == ObjectType::TradelaneRing {
            if let Some(player) = ContentPlayer::find_by_ship(request.ship.get()) {
                let result = player.check_trade_lane(request.target.get(), request.next_ring.get());
                if result == TradeLaneAccess::Denied || result == TradeLaneAccess::OutsideException
                {
                    response = DockHostResponse::AccessDenied;
                }
            }
            if response == DockHostResponse::Dock {
                response = DockHostResponse::ProceedDock;
                let event = GcsDockEvent::new_target_ship_response(
                    SystemInfo::get(request.system.get()).as_ref(),
                    request.target.get(),
                    request.ship.get(),
                    response,
                );
                ContentModule::current()
                    .gcs_manager
                    .handle(&(event as Rc<dyn GcsEvent>));
            }
        }
        SpaceObjects::lane_response(request.ship.get(), response);
        if response == DockHostResponse::ProceedDock {
            SpaceObjects::activate_lane_ring(request.target.get(), true, request.ship.get());
        }
    }
}

impl ContentObject for SpaceSupport {
    fn content_object_base(&self) -> &ContentObjectBase {
        &self.base
    }
    fn content_object_rc(&self) -> Rc<dyn ContentObject> {
        self.rc()
    }
    fn handle_message(&self, message: &Rc<dyn ControllerMessage>) {
        let any = message.clone() as Rc<dyn Any>;
        let module = ContentModule::current();
        if is_message::<DamageMessage>(&any)
            || is_message::<HailMessage>(&any)
            || is_message::<HeartbeatMessage>(&any)
            || is_message::<PhantomEnterMessage>(&any)
            || is_message::<PhantomLeaveMessage>(&any)
            || is_message::<DeathFuseMessage>(&any)
            || is_message::<ObjectDestroyedMessage>(&any)
            || is_message::<TimerExpiredMessage>(&any)
            || is_message::<CombatStateMessage>(&any)
            || is_message::<CombatDriftMessage>(&any)
            || is_message::<HelpMessage>(&any)
            || is_message::<InsightsMessage>(&any)
            || is_message::<FleeMessage>(&any)
            || is_message::<AngerMessage>(&any)
            || is_message::<NewLeaderMessage>(&any)
        {
            module.gcs_handlers.receive(message);
        }
        if is_message::<CommCompleteMessage>(&any)
            || is_message::<ObjectDestroyedMessage>(&any)
            || is_message::<TimerExpiredMessage>(&any)
        {
            module.npc_ship_events.receive(message);
        }
        if let Some(heartbeat) = as_message::<HeartbeatMessage>(&any) {
            Self::update_space(heartbeat.seconds);
        } else if let Some(timer) = as_message::<TimerExpiredMessage>(&any) {
            FactionNames::release_names(&timer);
            let router = module.required_message_router() as Rc<dyn Any>;
            let router = router
                .downcast::<TimerMessageRouter>()
                .unwrap_or_else(|_| panic!("Specified cast is not valid."));
            router.timer_expired(&timer);
        } else if let Some(damage) = as_message::<DamageMessage>(&any) {
            self.on_damage(&damage);
            let victim = SystemInfo::require(damage.system.get()).find_ship(damage.object.get());
            if let Some(victim) = victim {
                victim.add_threat(damage.inflictor.get(), damage.damage.get());
            }
        } else if let Some(loot) = as_message::<EquipmentLootMessage>(&any) {
            self.player_loot(&loot);
        } else if let Some(destroyed) = as_message::<ObjectDestroyedMessage>(&any) {
            Self::ship_destroyed(&self.rc(), &destroyed);
        } else if let Some(done) = as_message::<CommCompleteMessage>(&any) {
            if let Some(system) = SystemInfo::get(done.system.get()) {
                system.cancel_comm(done.line.get());
            }
            module.gcs_manager.comm_done(&done);
        } else if let Some(request) = as_message::<FormationRequestMessage>(&any) {
            let system = SystemInfo::require(request.base.system.get());
            let response = NpcGroups::join_formation(
                request.base.ship.get(),
                request.base.target.get(),
                &system,
            );
            if response == FormationRequestResult::Joined {
                let npc = system.require_ship(request.base.ship.get());
                NpcGroups::update_formation(&npc);
                SpaceObjects::formation_response(
                    request.base.ship.get(),
                    FormationRequestResult::Joined,
                );
                WingDocking::follow_leader_dock(&npc);
            } else {
                SpaceObjects::formation_response(request.base.ship.get(), response);
            }
        } else if let Some(request) = as_message::<FormationCancelMessage>(&any) {
            let system = SystemInfo::require(request.base.system.get());
            Self::leave_leader(system.find_ship(request.base.ship.get()).as_ref());
            NpcGroups::update_formation(&system.require_ship(request.base.ship.get()));
            if let Some(player) = ContentPlayer::find_by_ship(request.base.ship.get())
                && player.maneuver.get() == BehaviorType::Formation
            {
                player.set_maneuver(BehaviorType::Null);
            }
        } else if let Some(docked) = as_message::<DockedMessage>(&any) {
            if docked.landed.get() {
                DockRequests::cancel_dock(docked.ship.get(), false);
            } else {
                let entry = ShipQueue::find_dock_entry(&module.dock_requests, docked.ship.get());
                if let Some(entry) = entry {
                    let reservation = entry.value();
                    reservation.at_point.set(true);
                    DockRequests::set_dock_activation(
                        reservation.target.get(),
                        reservation.dock_point_index.get(),
                        false,
                    );
                    DockRequests::update_dock_reservations();
                }
            }
        } else if let Some(jump) = as_message::<JumpOutMessage>(&any) {
            if let Some(system) = SystemInfo::get(jump.system.get()) {
                WingDocking::dock_followers(system.get_id(), jump.ship.get(), true, false);
                WingDocking::set_ship_lights(jump.ship.get(), false);
                let entry = ShipQueue::find_dock_entry(&module.dock_requests, jump.ship.get());
                if let Some(entry) = entry {
                    DockRequests::release_dock_reservation(&entry);
                    DockRequests::update_dock_reservations();
                }
            }
        } else if let Some(jumped) = as_message::<ShipJumpedMessage>(&any) {
            if let Some(system) = SystemInfo::get(jumped.system.get())
                && system.find_npc_ship(jumped.ship.get()).is_some()
            {
                SpaceObjects::destroy(jumped.ship.get(), DestroyType::Vanish);
            }
        } else if let Some(exit) = as_message::<SystemExitMessage>(&any) {
            Self::player_left(&exit);
        } else if let Some(enter) = as_message::<SystemEnterMessage>(&any) {
            Self::player_entered(&enter);
        } else if let Some(request) = as_message::<DockRequestMessage>(&any) {
            let entry = ShipQueue::find_dock_entry(&module.dock_requests, request.ship.get());
            if let Some(entry) = entry {
                DockRequests::release_dock_reservation(&entry);
            }
            self.handle_dock_request(&request);
        } else if let Some(request) = as_message::<DockCancelMessage>(&any) {
            DockRequests::cancel_dock(request.base.ship.get(), true);
        } else if let Some(launch) = as_message::<LaunchCompleteMessage>(&any) {
            let entry = ShipQueue::find_dock_entry(&module.dock_requests, launch.base.ship.get());
            if let Some(entry) = entry {
                DockRequests::release_dock_reservation(&entry);
            }
        } else if let Some(request) = as_message::<LaneRequestMessage>(&any) {
            self.request_lane(&request);
        } else if let Some(cancel) = as_message::<LaneCancelMessage>(&any) {
            self.deactivate_lane(&(cancel as Rc<dyn ShipRequestMessage>));
        } else if let Some(destroyed) = as_message::<ShipDestroyedMessage>(&any) {
            if !destroyed.system.get().is_valid()
                || !ContentPlayer::any_in_system(destroyed.system.get())
            {
                Self::clear_ship_queue();
            }
            if let Some(system) = SystemInfo::get(destroyed.system.get()) {
                system.player_changed();
            }
        } else if let Some(launched) = as_message::<PlayerLaunchedMessage>(&any) {
            Self::player_launched(&self.rc(), &launched);
        } else if let Some(request) = as_message::<FreeTerminalMessage>(&any) {
            let mut ship = ArchetypeId::none();
            Player::get_ship_id(request.client.get(), &mut ship);
            let classes = VectorSet::<u32>::new();
            if ShipClasses::get(ship, &classes) {
                let mut terminal = if SessionSettings::current().max_players == 1 {
                    0
                } else {
                    -1
                };
                if DockPoints::pick_dock_point(&classes, request.object.get(), None, &mut terminal)
                    == DockHostResponse::ProceedDock
                {
                    GameApi::report_free_terminal(terminal);
                }
            }
        } else if let Some(unloaded) = as_message::<SystemUnloadedMessage>(&any) {
            SystemInfo::require(unloaded.system).deactivate();
            module.dock_activations.borrow_mut().clear();
        } else if let Some(loaded) = as_message::<SystemLoadedMessage>(&any) {
            SystemInfo::require(loaded.system).activate();
        } else if let Some(maneuver) = as_message::<ManeuverMessage>(&any) {
            if let Some(player) = ContentPlayer::find(maneuver.client.get()) {
                player.set_maneuver(maneuver.maneuver.get());
                player.maneuver_target.set(maneuver.ship.get());
            }
        } else if let Some(anger) = as_message::<AngerMessage>(&any) {
            if let Some(system) = SystemInfo::get(anger.system.get())
                && anger.hostile.get()
            {
                let player_ship = system.find_ship(anger.player_ship.get());
                let target = system.find_ship(anger.object.get());
                if let (Some(player_ship), Some(target)) = (player_ship, target)
                    && ContentPlayer::find_by_ship(anger.player_ship.get()).is_some()
                    && player_ship.npc_directives_base().leader.get()
                        == target.npc_directives_base().leader.get()
                {
                    NpcGroups::break_formation(&player_ship);
                }
            }
        } else if let Some(created) = as_message::<NpcCreatedMessage>(&any) {
            NpcGroups::update_formation(&(created.ship.clone() as Rc<dyn NpcDirectives>));
        }
        if is_message::<SystemLoadedMessage>(&any) || is_message::<SystemUnloadedMessage>(&any) {
            module.gcs_handlers.receive(message);
        }
        if !is_message::<JumpgateActivatedMessage>(&any) {
            DockRequests::update_dock_activations();
        }
        let mut node = module.behavior_ships.first();
        while let Some(current) = node {
            if let Some(ship) = current.value() {
                ship.update_behavior(message);
            }
            node = current.next();
        }
        let mut node = module.behavior_ships.first();
        while let Some(current) = node {
            let next = current.next();
            if current.value().is_none() {
                module.behavior_ships.remove_node(&current);
            }
            node = next;
        }
    }
}

#[derive(Default)]
pub struct SpaceSupportReputationObject {
    pub this: Weak<Self>,
    pub valid: Cell<bool>,
    pub object: Cell<ObjectId>,
    pub position: Cell<Vec3>,
    pub r#type: Cell<ObjectType>,
    pub affiliation: Cell<ReputationGroupId>,
    pub reputation: Cell<i32>,
    pub is_player: Cell<bool>,
    pub attitudes: RefCell<Vec<f32>>,
}

impl SpaceSupportReputationObject {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            valid: Cell::new(false),
            object: Cell::new(ObjectId::default()),
            position: Cell::new(Vec3::default()),
            r#type: Cell::new(ObjectType::default()),
            affiliation: Cell::new(ReputationGroupId::default()),
            reputation: Cell::new(0),
            is_player: Cell::new(false),
            attitudes: RefCell::new(vec![0.0; 32]),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        self.valid.set(true);
        self.object.set(ObjectId::none());
        self.r#type.set(ObjectType::None);
        self.affiliation.set(ReputationGroupId::none());
        self.reputation.set(-1);
        self.is_player.set(false);
        self.attitudes
            .borrow_mut()
            .iter_mut()
            .for_each(|attitude| *attitude = 0.0);
    }
}
