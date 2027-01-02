use crate::common::ArchetypeId;
use crate::common::AttackWeapons;
use crate::common::ClientId;
use crate::common::DirectiveInfo;
use crate::common::DirectiveInfoKind;
use crate::common::EquippedObjectBase;
use crate::common::GoodId;
use crate::common::ICopyFrom;
use crate::common::LootPreference;
use crate::common::ObjectId;
use crate::common::Ship;
use crate::common::SimpleObject;
use crate::common::SpaceObject;
use crate::common::SystemManager;
use crate::common::TerminalType;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorType;
use crate::common::ai::BehaviorTypes;
use crate::common::ai::CombatState;
use crate::common::ai::DirectionWeights;
use crate::common::ai::FaceType;
use crate::common::ai::FleeDestinationType;
use crate::common::ai::Formation;
use crate::common::ai::NpcCreationType;
use crate::common::ai::PathfindManagerUserZone;
use crate::server::AiFlag;
use crate::server::AttackSubtarget;
use crate::server::AttackTarget;
use crate::server::DirectiveKind;
use crate::server::FieldTargeting;
use crate::server::FireStyle;
use crate::server::FormationExitMode;
use crate::server::GotoType;
use crate::server::ServerModule;
use crate::server::SetDirectivePacket;
use crate::server::UserZoneType;
use crate::server::ZoneMode;
use crate::server::space::ServerSpace;
use glam::{Affine3, Mat3, Vec3};
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::f32::consts::FRAC_PI_4;
use std::f32::consts::FRAC_PI_6;
use std::f32::consts::FRAC_PI_8;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SHIP_AI_SET_PERSONALITY_PARAMETERS_KEEP: Rc<ShipAiSetPersonalityParametersKeepCallback> = ShipAiSetPersonalityParameters::initial_keep();
}

fn downcast_operation<T: ShipAiOperation>(operation: &Rc<dyn ShipAiOperation>) -> Rc<T> {
    let any: Rc<dyn Any> = operation.clone();
    any.downcast::<T>()
        .expect("The operation does not match its type.")
}

fn same_object<T: ?Sized>(
    callback: Option<&Rc<T>>,
    keep: &Rc<ShipAiSetPersonalityParametersKeepCallback>,
) -> bool {
    callback
        .is_some_and(|callback| Rc::as_ptr(callback) as *const () == Rc::as_ptr(keep) as *const ())
}

fn same_space_object(
    left: Option<&Rc<dyn SpaceObject>>,
    right: Option<&Rc<dyn SpaceObject>>,
) -> bool {
    match (left, right) {
        (Some(left), Some(right)) => Rc::ptr_eq(left, right),
        (None, None) => true,
        _ => false,
    }
}

pub struct ShipAi;

impl ShipAi {
    pub const RANGE_THRESHOLD: f32 = 5000.0;
    pub fn submit_state(ship: ObjectId, operation: &Rc<dyn ShipAiOperation>) {
        if !ship.is_valid() {
            return;
        }
        let Some(object) = ServerSpace::get_live_object(ship) else {
            return;
        };

        let Some(manager) = BehaviorManager::get_or_create(Some(&object)) else {
            return;
        };

        match operation.ship_ai_operation_base().r#type.get() {
            ShipAiOperationType::SetPersonality => {
                let parameters = downcast_operation::<ShipAiSetPersonalityParameters>(operation);
                manager.set_state_graph(parameters.state_graph.get(), false);
                let keep = ShipAiSetPersonalityParameters::keep();
                let directive_callback = parameters.directive_callback.borrow().clone();
                if !same_object(directive_callback.as_ref(), &keep) {
                    manager.set_directive_callback(directive_callback.as_ref());
                }
                let content_callback = parameters.content_callback.borrow().clone();
                if !same_object(content_callback.as_ref(), &keep) {
                    manager.set_content_callback(content_callback);
                }
                if parameters.personality_valid.get() {
                    manager.set_personality(&parameters.personality);
                }
            }
            ShipAiOperationType::SetZoneBehavior => {
                let parameters = downcast_operation::<ShipAiSetZoneBehaviorParameters>(operation);
                let pathfind = manager.pathfind_manager.clone();
                let zone = PathfindManagerUserZone::new();

                match parameters.mode.get() {
                    ZoneMode::KeepIn => zone.exclude.set(0),
                    ZoneMode::KeepOut => zone.exclude.set(1),
                    ZoneMode::Clear => {
                        pathfind.clear_user_zone();
                        return;
                    }
                }

                match parameters.zone_type.get() {
                    UserZoneType::Sphere => {
                        zone.r#type.set(UserZoneType::Sphere);
                        zone.sphere.center.set(parameters.position.get());
                        zone.sphere.radius.set(parameters.radius.get());
                    }
                    UserZoneType::Box => {
                        zone.r#type.set(UserZoneType::Box);
                        let corner = parameters.corner.get();
                        let center = (corner + parameters.opposite_corner.get()) * 0.5;
                        zone.r#box.transform.set(Affine3::from_translation(center));
                        zone.r#box.half_extents.set((corner - center).abs());
                    }
                    UserZoneType::ObjectSphere => {
                        zone.r#type.set(UserZoneType::ObjectSphere);
                        zone.object.set(parameters.object.get());
                        zone.sphere.radius.set(parameters.radius.get());
                    }
                }

                pathfind.submit_user_zone(&zone);
            }
            ShipAiOperationType::SetFlag => {
                let parameters = downcast_operation::<ShipAiSetFlagParameters>(operation);
                match parameters.flag.get() {
                    AiFlag::PathFinder => {
                        manager.pathfind_manager.enabled.set(parameters.value.get())
                    }
                    AiFlag::Maneuvers => {
                        manager.pilot.set_maneuvers_enabled(parameters.value.get())
                    }
                    _ => {}
                }
            }
            _ => {}
        }
    }
    pub fn submit_directive(
        ship: ObjectId,
        operation: &Rc<dyn ShipAiOperation>,
    ) -> ShipAiOperationResult {
        if !ship.is_valid() {
            return ShipAiOperationResult::NoShip;
        }
        if !operation.validate() {
            return ShipAiOperationResult::Failed;
        }

        let Some(object) = ServerSpace::get_live_object(ship) else {
            return ShipAiOperationResult::Failed;
        };
        let Some(simple) = object
            .get_common_object()
            .and_then(|common| common.as_simple_object())
        else {
            return ShipAiOperationResult::Failed;
        };
        if simple
            .simple_object_base()
            .object_database
            .borrow()
            .is_none()
        {
            return ShipAiOperationResult::Failed;
        }

        let client = simple.get_owner_player();
        if ServerModule::current()
            .players
            .is_logged_in_ship_owner(client, ship)
        {
            return Self::submit_player_directive(client, operation);
        }

        let Some(manager) = BehaviorManager::get_or_create(Some(&object)) else {
            return ShipAiOperationResult::Failed;
        };

        let directive = DirectiveInfo::new();
        directive.kind.set(DirectiveInfoKind::None);
        directive
            .fire_weapons
            .set(operation.ship_ai_operation_base().fire_weapons.get());
        directive.behavior.set(BehaviorType::None);

        match operation.ship_ai_operation_base().r#type.get() {
            ShipAiOperationType::DirectiveWaitForPlayerManeuver => {
                let wait = downcast_operation::<ShipAiWaitForPlayerManeuverDirective>(operation);
                let behavior = BehaviorTypes::get_behavior_id(wait.maneuver.borrow().as_deref());
                if behavior == BehaviorType::None {
                    return ShipAiOperationResult::Failed;
                }
                directive.kind.set(DirectiveInfoKind::Maneuver);
                directive.behavior.set(behavior);
                manager.set_current_directive(&directive, Some(operation));
                return ShipAiOperationResult::Accepted;
            }
            ShipAiOperationType::DirectiveCancel => {
                manager.set_current_directive(&directive, Some(operation));
                return ShipAiOperationResult::Accepted;
            }
            _ => {}
        }

        if manager.get_current_directive().kind.get() != DirectiveInfoKind::None {
            return ShipAiOperationResult::Busy;
        }

        let directive_behavior =
            Self::directive_behavior(operation.ship_ai_operation_base().r#type.get());
        if directive_behavior == BehaviorType::None {
            return ShipAiOperationResult::Failed;
        }
        directive.kind.set(DirectiveInfoKind::Behavior);
        directive.behavior.set(directive_behavior);
        if manager.set_current_directive(&directive, Some(operation)) {
            ShipAiOperationResult::Accepted
        } else {
            ShipAiOperationResult::Failed
        }
    }
    pub fn update_formation_state(ship: ObjectId, leader: ObjectId, offset: Vec3) {
        let Some(object) = ServerSpace::get_live_object(ship) else {
            return;
        };

        let mut old_leader: Option<Rc<dyn SpaceObject>> = None;
        object.get_formation_leader(&mut old_leader);
        let new_leader = ServerSpace::get_live_object(leader);

        let same = same_space_object(new_leader.as_ref(), old_leader.as_ref());

        if !same && let Some(old_leader) = &old_leader {
            Self::send_formation(old_leader, Some(&object));
        }

        if let Some(old_leader) = &old_leader
            && old_leader.get_id() != object.get_id()
        {
            old_leader.remove_formation_follower(Some(&object));
        }

        object.set_formation_leader(new_leader.as_ref());
        object.set_formation_offset(offset);
        if let Some(new_leader) = &new_leader
            && !Rc::ptr_eq(new_leader, &object)
        {
            new_leader.add_formation_follower(Some(&object));
        }

        if !same && let Some(new_leader) = &new_leader {
            Self::send_formation(new_leader, None);
        }
    }
    pub fn set_directive_priority(ship: ObjectId, priority: ShipAiDirectivePriority) {
        let Some(object) = ServerSpace::get_live_object(ship) else {
            return;
        };
        let Some(manager) = BehaviorManager::get_or_create(Some(&object)) else {
            return;
        };
        manager.set_directive_priority(priority);
    }
    pub fn get_behavior_id(ship: ObjectId) -> BehaviorType {
        let Some(object) = ServerSpace::get_live_object(ship) else {
            return BehaviorType::None;
        };
        if object.is_player() {
            return EquippedObjectBase::cast_game_object(object.get_common_object().as_ref())
                .map_or(BehaviorType::None, |ship| {
                    ship.equipped_object_base().own_behavior.get()
                });
        }
        let Some(manager) = BehaviorManager::get_or_create(Some(&object)) else {
            return BehaviorType::None;
        };
        manager.current_behavior.get()
    }
    pub fn get_state_graph_id(ship: ObjectId) -> i32 {
        let Some(object) = ServerSpace::get_live_object(ship) else {
            return -1;
        };
        let Some(manager) = BehaviorManager::get_or_create(Some(&object)) else {
            return -1;
        };
        let state_graph = manager.state_graph.borrow().clone();
        match state_graph {
            Some(state_graph) => state_graph.id.get(),
            None => -1,
        }
    }
    pub fn get_personality(ship: ObjectId, personality: &Rc<ShipAiPersonality>) -> bool {
        let Some(object) = ServerSpace::get_live_object(ship) else {
            return false;
        };
        let Some(manager) = BehaviorManager::get_or_create(Some(&object)) else {
            return false;
        };
        manager.get_personality(personality);
        true
    }
    pub fn enable_maneuver(ship: ObjectId, maneuver: BehaviorType, enable: bool) -> bool {
        let Some(object) = ServerSpace::get_live_object(ship) else {
            return false;
        };
        let Some(manager) = BehaviorManager::get_or_create(Some(&object)) else {
            return false;
        };
        manager.enable_maneuver(maneuver, enable);
        Self::send_maneuvers(&object, &manager);
        true
    }
    pub fn lock_maneuvers(ship: ObjectId, lock: bool) -> bool {
        let Some(object) = ServerSpace::get_live_object(ship) else {
            return false;
        };
        let Some(manager) = BehaviorManager::get_or_create(Some(&object)) else {
            return false;
        };
        manager.lock_maneuvers(lock);
        Self::send_maneuvers(&object, &manager);
        true
    }
    fn send_maneuvers(object: &Rc<dyn SpaceObject>, manager: &Rc<BehaviorManager>) {
        if let Some(ship) = Self::player_ship(object) {
            let disabled: Vec<BehaviorType> = manager
                .disabled_maneuvers
                .borrow()
                .iter()
                .copied()
                .collect();
            ServerModule::current().client().send_set_maneuvers(
                ship.get_owner_player(),
                manager.maneuvers_locked.get(),
                &disabled,
            );
        }
    }
    pub fn get_scan_response(
        scanner: ObjectId,
        ship: ObjectId,
        good: GoodId,
    ) -> ShipAiScanResponse {
        let Some(object) = ServerSpace::get_live_object(ship) else {
            return ShipAiScanResponse::Comply;
        };

        let simple = object
            .get_common_object()
            .and_then(|common| common.as_simple_object());
        let client = match &simple {
            Some(simple) => simple.get_owner_player(),
            None => ClientId::none(),
        };
        let module = ServerModule::current();
        if module.players.is_logged_in_ship_owner(client, ship) {
            module.client().send_scan_notify(client, scanner, good);
            return ShipAiScanResponse::PlayerTold;
        }

        let Some(manager) = BehaviorManager::get_or_create(Some(&object)) else {
            return ShipAiScanResponse::Comply;
        };
        manager.get_scan_response()
    }
    pub fn submit_forced_target(ship: ObjectId, target: ObjectId) {
        let Some(object) = ServerSpace::get_live_object(ship) else {
            return;
        };
        let Some(manager) = BehaviorManager::get_or_create(Some(&object)) else {
            return;
        };
        manager
            .pilot
            .get_target_manager()
            .submit_forced_target(target);
    }
    pub fn clear_forced_targets(ship: ObjectId) {
        let Some(object) = ServerSpace::get_live_object(ship) else {
            return;
        };
        let Some(manager) = BehaviorManager::get_or_create(Some(&object)) else {
            return;
        };
        manager.pilot.get_target_manager().clear_forced_targets();
    }
    pub fn set_player_enemy_clamp(ship: ObjectId, minimum: i32, max: i32) {
        let Some(object) = ServerSpace::get_live_object(ship) else {
            return;
        };
        let Some(manager) = BehaviorManager::get_or_create(Some(&object)) else {
            return;
        };
        manager
            .pilot
            .get_target_manager()
            .set_player_enemy_clamp(minimum, max);
    }
    pub fn directive_behavior(r#type: ShipAiOperationType) -> BehaviorType {
        match r#type {
            ShipAiOperationType::DirectiveGoto => BehaviorType::Goto,
            ShipAiOperationType::DirectiveFollow => BehaviorType::Follow,
            ShipAiOperationType::DirectiveTrail => BehaviorType::Trail,
            ShipAiOperationType::DirectiveFace => BehaviorType::Face,
            ShipAiOperationType::DirectiveTractorBeam => BehaviorType::Loot,
            ShipAiOperationType::DirectiveDelay => BehaviorType::Delay,
            ShipAiOperationType::DirectiveDock => BehaviorType::Dock,
            ShipAiOperationType::DirectiveLaunch => BehaviorType::Launch,
            ShipAiOperationType::DirectiveInstantTradelane => BehaviorType::InstantTradeLane,
            ShipAiOperationType::DirectiveGuide => BehaviorType::Guide,
            ShipAiOperationType::DirectiveIdle => BehaviorType::Idle,
            _ => BehaviorType::None,
        }
    }
    fn follower(followers: &[Option<Rc<dyn SpaceObject>>], index: u32) -> Rc<dyn SpaceObject> {
        followers[index as usize]
            .clone()
            .expect("The formation lists no ship at the index.")
    }
    pub fn player_ship(object: &Rc<dyn SpaceObject>) -> Option<Rc<Ship>> {
        let ship = object
            .get_common_object()
            .and_then(|common| common.downcast::<Ship>());
        ship.filter(|ship| ship.is_player())
    }
    pub fn send_formation(
        leader: &Rc<dyn SpaceObject>,
        leaving_ship: Option<&Rc<dyn SpaceObject>>,
    ) {
        let mut followers: Vec<Option<Rc<dyn SpaceObject>>> =
            vec![None; Formation::LISTED_FOLLOWERS as usize];
        let mut count = leader.get_formation_follower_count() as u32;
        leader.get_formation_followers(&mut followers, Formation::LISTED_FOLLOWERS as u32);
        if count > Formation::LISTED_FOLLOWERS as u32 {
            count = Formation::LISTED_FOLLOWERS as u32;
        }

        let mut formation: Vec<ObjectId> = Vec::new();
        if leaving_ship.is_none() || count != 0 {
            formation.push(leader.get_id());
        }
        for follower_index in 0..count {
            if leaving_ship.is_none_or(|leaving_ship| {
                Self::follower(&followers, follower_index).get_id() != leaving_ship.get_id()
            }) {
                formation.push(Self::follower(&followers, follower_index).get_id());
            }
        }

        let module = ServerModule::current();
        for follower_index in 0..count {
            if let Some(ship) = Self::player_ship(&Self::follower(&followers, follower_index)) {
                module
                    .client()
                    .send_formation_members(ship.get_owner_player(), &mut formation);
            }
        }
        if let Some(leader_ship) = Self::player_ship(leader) {
            module
                .client()
                .send_formation_members(leader_ship.get_owner_player(), &mut formation);
        }
    }
    pub fn submit_player_directive(
        client: ClientId,
        operation: &Rc<dyn ShipAiOperation>,
    ) -> ShipAiOperationResult {
        let directive = SetDirectivePacket::new();

        match operation.ship_ai_operation_base().r#type.get() {
            ShipAiOperationType::DirectiveCancel => directive.kind.set(DirectiveKind::Cancel),
            ShipAiOperationType::DirectiveDelay => {
                let delay = downcast_operation::<ShipAiDelayDirective>(operation);
                directive.kind.set(DirectiveKind::Delay);
                directive.delay_time.set(delay.time.get());
            }
            ShipAiOperationType::DirectiveDock => {
                let dock = downcast_operation::<ShipAiDockDirective>(operation);
                directive.kind.set(DirectiveKind::Dock);
                directive.dock_target.set(dock.target.get());
                directive.dock_direction_ring.set(dock.direction_ring.get());
                directive.dock_use_index.set(dock.use_index.get());
                directive.dock_index.set(dock.index.get());
                directive.pace_object.set(dock.pace_object.get());
                directive
                    .pace_near_distance
                    .set(dock.pace_near_distance.get());
                directive
                    .pace_far_distance
                    .set(dock.pace_far_distance.get());
            }
            ShipAiOperationType::DirectiveFollow => {
                let follow = downcast_operation::<ShipAiFollowDirective>(operation);
                directive.kind.set(DirectiveKind::Follow);
                directive.follow_target.set(follow.target.get());
                directive.follow_distance.set(follow.distance.get());
                directive.follow_offset.set(follow.offset.get());
                directive.follow_max_range.set(follow.max_range.get());
            }
            ShipAiOperationType::DirectiveIdle => directive.kind.set(DirectiveKind::Idle),
            ShipAiOperationType::DirectiveGoto => {
                let goto_operation = downcast_operation::<ShipAiGotoDirective>(operation);
                directive.kind.set(DirectiveKind::Goto);
                directive.goto_type.set(goto_operation.goto_type.get());
                directive.goto_position.set(goto_operation.position.get());
                directive.goto_target.set(goto_operation.target.get());
                let points = goto_operation.spline.points.borrow().clone();
                directive.goto_spline0.set(points[0]);
                directive.goto_spline1.set(points[1]);
                directive.goto_spline2.set(points[2]);
                directive.goto_spline3.set(points[3]);
                directive.goto_range.set(goto_operation.range.get());
                directive.goto_thrust.set(goto_operation.thrust.get());
                directive
                    .goto_keep_moving
                    .set(goto_operation.keep_moving.get());
                directive
                    .goto_force_cruise
                    .set(goto_operation.force_cruise.get());
                directive.goto_no_cruise.set(goto_operation.no_cruise.get());
                directive.pace_object.set(goto_operation.pace_object.get());
                directive
                    .pace_near_distance
                    .set(goto_operation.pace_near_distance.get());
                directive
                    .pace_far_distance
                    .set(goto_operation.pace_far_distance.get());
                directive
                    .goto_no_avoidance
                    .set(goto_operation.no_avoidance.get());
            }
            _ => return ShipAiOperationResult::Failed,
        }

        ServerModule::current()
            .client()
            .send_set_directive(client, &directive);
        ShipAiOperationResult::Accepted
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ShipAiOperationType {
    #[default]
    SetPersonality = 0,
    SetZoneBehavior = 1,
    SetFlag = 2,
    DirectiveGoto = 3,
    DirectiveFollow = 4,
    DirectiveTrail = 5,
    DirectiveStrafe = 6,
    DirectiveFace = 7,
    DirectiveTractorBeam = 8,
    DirectiveDelay = 9,
    DirectiveDock = 10,
    DirectiveLaunch = 11,
    DirectiveInstantTradelane = 12,
    DirectiveFormation = 13,
    DirectiveGuide = 14,
    DirectiveWaitForPlayerManeuver = 15,
    DirectiveIdle = 16,
    DirectiveCancel = 17,
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ShipAiOperationResult {
    #[default]
    Accepted = 0,
    Busy = 1,
    NoDirective = 2,
    NoShip = 3,
    Failed = 4,
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ShipAiScanResponse {
    #[default]
    Comply = 0,
    Refuse = 1,
    PlayerTold = 2,
}

liberty_platform::open_enum! {
    pub struct ShipAiDirectivePriority(i32) {
        HoldFire = 0,
        MayFight = 1,
    }
}

#[derive(Default)]
pub struct ShipAiOperationBase {
    pub r#type: Cell<ShipAiOperationType>,
    pub fire_weapons: Cell<ShipAiDirectivePriority>,
}

impl ShipAiOperationBase {
    pub fn new(operation_type: ShipAiOperationType) -> Self {
        Self {
            r#type: Cell::new(operation_type),
            fire_weapons: Cell::new(Default::default()),
        }
    }
}

pub trait ShipAiOperation: Any {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase;
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation>;
    fn validate(&self) -> bool;
}

pub trait ShipAiIDirectiveCallback: Any {
    fn directive_event(&self);
}

pub trait ShipAiIContentCallback: Any {
    fn tether_object_event(
        &self,
        _ship: ObjectId,
        _object_id: ObjectId,
        _status: ShipAiIContentCallbackTetherStatusType,
        _position: Vec3,
    ) {
    }
    fn lead_object_event(
        &self,
        _object_id: ObjectId,
        _status: ShipAiIContentCallbackLeadProgressType,
        _distance: f32,
        _position: Vec3,
    ) {
    }
    fn ship_in_sights_event(&self, _object_id: ObjectId) {}
    fn request_flee_destination(
        &self,
        _reason: ShipAiIContentCallbackFleeReason,
        _destination_type: &mut FleeDestinationType,
        _position: &mut Vec3,
        _object_id: &mut ObjectId,
        _distance: &mut f32,
    ) -> bool {
        false
    }
    fn scan_state_change(&self, _scanning: bool) {}
    fn combat_state_notification(
        &self,
        _state: CombatState,
        _sender: ObjectId,
        _receiver: ObjectId,
    ) {
    }
    fn combat_drift_event(&self) {}
    fn get_creation_type(&self) -> NpcCreationType {
        NpcCreationType::Other
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ShipAiIContentCallbackFleeReason {
    #[default]
    SceneTooTough = 0,
    LeaderFled = 1,
    Damaged = 2,
    NoWeapons = 3,
    Other = 4,
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ShipAiIContentCallbackLeadProgressType {
    #[default]
    None = 0,
    FollowStartNear = 1,
    FollowStartFar = 2,
    NotClosing = 3,
    KeepingUp = 4,
    FollowOnCourse = 5,
    FollowEndOffCourse = 6,
    FollowEndClose = 7,
    FollowEndStopped = 8,
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ShipAiIContentCallbackTetherStatusType {
    #[default]
    None = 0,
    EnterNear = 1,
    EnterFar = 2,
    ExitFar = 3,
}

pub struct ShipAiSetPersonalityParameters {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
    pub state_graph: Cell<i32>,
    pub content_callback: RefCell<Option<Rc<dyn ShipAiIContentCallback>>>,
    pub directive_callback: RefCell<Option<Rc<dyn ShipAiIDirectiveCallback>>>,
    pub personality_valid: Cell<bool>,
    pub personality: Rc<ShipAiPersonality>,
}

impl ShipAiSetPersonalityParameters {
    fn initial_keep() -> Rc<ShipAiSetPersonalityParametersKeepCallback> {
        ShipAiSetPersonalityParametersKeepCallback::new()
    }
    pub fn keep() -> Rc<ShipAiSetPersonalityParametersKeepCallback> {
        SHIP_AI_SET_PERSONALITY_PARAMETERS_KEEP.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::SetPersonality),
            state_graph: Cell::new(-1),
            content_callback: RefCell::new(Some(Self::keep() as Rc<dyn ShipAiIContentCallback>)),
            directive_callback: RefCell::new(
                Some(Self::keep() as Rc<dyn ShipAiIDirectiveCallback>),
            ),
            personality_valid: Cell::new(false),
            personality: ShipAiPersonality::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ShipAiOperation for ShipAiSetPersonalityParameters {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        self.state_graph.get() != -1
    }
}

#[derive(Default)]
pub struct ShipAiSetPersonalityParametersKeepCallback {
    pub this: Weak<Self>,
}

impl ShipAiSetPersonalityParametersKeepCallback {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self { this: this.clone() })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ShipAiIContentCallback for ShipAiSetPersonalityParametersKeepCallback {}

impl ShipAiIDirectiveCallback for ShipAiSetPersonalityParametersKeepCallback {
    fn directive_event(&self) {
        panic!("the -1 directive callback was called");
    }
}

#[derive(Default)]
pub struct ShipAiSetZoneBehaviorParameters {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
    pub zone_type: Cell<UserZoneType>,
    pub mode: Cell<ZoneMode>,
    pub position: Cell<Vec3>,
    pub object: Cell<ObjectId>,
    pub corner: Cell<Vec3>,
    pub opposite_corner: Cell<Vec3>,
    pub radius: Cell<f32>,
}

impl ShipAiSetZoneBehaviorParameters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::SetZoneBehavior),
            zone_type: Cell::new(UserZoneType::default()),
            mode: Cell::new(ZoneMode::Clear),
            position: Cell::new(Vec3::default()),
            object: Cell::new(ObjectId::default()),
            corner: Cell::new(Vec3::default()),
            opposite_corner: Cell::new(Vec3::default()),
            radius: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ShipAiOperation for ShipAiSetZoneBehaviorParameters {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        if self.mode.get() != ZoneMode::Clear {
            if self.radius.get() == 0.0 {
                return false;
            }
            if self.object.get() == ObjectId::none() {
                return self.position.get().length_squared() > 0.0;
            }
        }
        true
    }
}

#[derive(Default)]
pub struct ShipAiSetFlagParameters {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
    pub flag: Cell<AiFlag>,
    pub value: Cell<bool>,
}

impl ShipAiSetFlagParameters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::SetFlag),
            flag: Cell::new(AiFlag::None),
            value: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ShipAiOperation for ShipAiSetFlagParameters {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        self.flag.get() != AiFlag::None
    }
}

#[derive(Default)]
pub struct ShipAiPathSpline {
    pub this: Weak<Self>,
    pub points: RefCell<Vec<Vec3>>,
}

impl ShipAiPathSpline {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            points: RefCell::new(vec![Vec3::default(); 4]),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct ShipAiGotoDirective {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
    pub goto_type: Cell<GotoType>,
    pub position: Cell<Vec3>,
    pub target: Cell<ObjectId>,
    pub spline: Rc<ShipAiPathSpline>,
    pub range: Cell<f32>,
    pub thrust: Cell<f32>,
    pub keep_moving: Cell<bool>,
    pub force_cruise: Cell<bool>,
    pub no_cruise: Cell<bool>,
    pub pace_object: Cell<ObjectId>,
    pub pace_near_distance: Cell<f32>,
    pub pace_far_distance: Cell<f32>,
    pub pace_speed_ratio: Cell<f32>,
    pub no_avoidance: Cell<bool>,
}

impl ShipAiGotoDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::DirectiveGoto),
            goto_type: Cell::new(GotoType::None),
            position: Cell::new(Vec3::default()),
            target: Cell::new(ObjectId::default()),
            spline: ShipAiPathSpline::new(),
            range: Cell::new(500.0),
            thrust: Cell::new(-1.0),
            keep_moving: Cell::new(false),
            force_cruise: Cell::new(false),
            no_cruise: Cell::new(false),
            pace_object: Cell::new(ObjectId::default()),
            pace_near_distance: Cell::new(200.0),
            pace_far_distance: Cell::new(500.0),
            pace_speed_ratio: Cell::new(0.0),
            no_avoidance: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ShipAiOperation for ShipAiGotoDirective {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        let position = self.position.get();
        if self.target.get() != ObjectId::none() && position.length_squared() > 0.0 {
            return false;
        }
        if self.range.get() < 0.0 {
            return false;
        }
        if self.force_cruise.get() && self.no_cruise.get() {
            return false;
        }
        if self.pace_near_distance.get() > self.pace_far_distance.get() {
            return false;
        }
        true
    }
}

#[derive(Default)]
pub struct ShipAiFollowDirective {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
    pub target: Cell<ObjectId>,
    pub distance: Cell<f32>,
    pub offset: Cell<Vec3>,
    pub max_range: Cell<f32>,
}

impl ShipAiFollowDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::DirectiveFollow),
            target: Cell::new(ObjectId::default()),
            distance: Cell::new(150.0),
            offset: Cell::new(Vec3::default()),
            max_range: Cell::new(400.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ShipAiOperation for ShipAiFollowDirective {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        self.target.get() != ObjectId::none()
    }
}

#[derive(Default)]
pub struct ShipAiTrailDirective {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
    pub target: Cell<ObjectId>,
    pub distance: Cell<f32>,
}

impl ShipAiTrailDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::DirectiveTrail),
            target: Cell::new(ObjectId::default()),
            distance: Cell::new(150.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ShipAiOperation for ShipAiTrailDirective {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        self.target.get() != ObjectId::none()
    }
}

#[derive(Default)]
pub struct ShipAiStrafeDirective {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
    pub target: Cell<ObjectId>,
}

impl ShipAiStrafeDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::DirectiveStrafe),
            target: Cell::new(ObjectId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ShipAiOperation for ShipAiStrafeDirective {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        self.target.get() != ObjectId::none()
    }
}

#[derive(Default)]
pub struct ShipAiFaceDirective {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
    pub face_type: Cell<FaceType>,
    pub target: Cell<ObjectId>,
    pub position: Cell<Vec3>,
    pub orientation: Mat3,
    pub engine_kill: Cell<bool>,
}

impl ShipAiFaceDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::DirectiveFace),
            face_type: Cell::new(FaceType::default()),
            target: Cell::new(ObjectId::default()),
            position: Cell::new(Vec3::default()),
            orientation: Mat3::default(),
            engine_kill: Cell::new(true),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ShipAiOperation for ShipAiFaceDirective {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        if self.face_type.get() == FaceType::None {
            return false;
        }
        if self.face_type.get() == FaceType::Object && self.target.get() == ObjectId::none() {
            return false;
        }
        true
    }
}

#[derive(Default)]
pub struct ShipAiTractorBeamDirective {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
    pub target: Cell<ObjectId>,
}

impl ShipAiTractorBeamDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::DirectiveTractorBeam),
            target: Cell::new(ObjectId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ShipAiOperation for ShipAiTractorBeamDirective {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        self.target.get() != ObjectId::none()
    }
}

#[derive(Default)]
pub struct ShipAiFormationDirective {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
}

impl ShipAiFormationDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::DirectiveFormation),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ShipAiOperation for ShipAiFormationDirective {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        true
    }
}

#[derive(Default)]
pub struct ShipAiDockDirective {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
    pub target: Cell<ObjectId>,
    pub direction_ring: Cell<ObjectId>,
    pub use_index: Cell<bool>,
    pub index: Cell<i32>,
    pub pace_object: Cell<ObjectId>,
    pub pace_near_distance: Cell<f32>,
    pub pace_far_distance: Cell<f32>,
    pub pace_speed_ratio: Cell<f32>,
}

impl ShipAiDockDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::DirectiveDock),
            target: Cell::new(ObjectId::default()),
            direction_ring: Cell::new(ObjectId::default()),
            use_index: Cell::new(false),
            index: Cell::new(-1),
            pace_object: Cell::new(ObjectId::default()),
            pace_near_distance: Cell::new(200.0),
            pace_far_distance: Cell::new(500.0),
            pace_speed_ratio: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ShipAiDockDirective> {
        let copy = ShipAiDockDirective::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<ShipAiDockDirective>) {
        self.base.fire_weapons.set(other.base.fire_weapons.get());
        self.target.set(other.target.get());
        self.direction_ring.set(other.direction_ring.get());
        self.use_index.set(other.use_index.get());
        self.index.set(other.index.get());
        self.pace_object.set(other.pace_object.get());
        self.pace_near_distance.set(other.pace_near_distance.get());
        self.pace_far_distance.set(other.pace_far_distance.get());
        self.pace_speed_ratio.set(other.pace_speed_ratio.get());
    }
}

impl ShipAiOperation for ShipAiDockDirective {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        if self.target.get() == ObjectId::none() {
            return false;
        }
        if self.use_index.get() && self.index.get() == -1 {
            return false;
        }
        if self.pace_near_distance.get() > self.pace_far_distance.get() {
            return false;
        }
        true
    }
}

#[derive(Default)]
pub struct ShipAiLaunchDirective {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
    pub target: Cell<ObjectId>,
    pub index: Cell<i32>,
    pub terminal: Cell<TerminalType>,
}

impl ShipAiLaunchDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::DirectiveLaunch),
            target: Cell::new(ObjectId::default()),
            index: Cell::new(-1),
            terminal: Cell::new(TerminalType::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ShipAiOperation for ShipAiLaunchDirective {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        if self.target.get() == ObjectId::none() {
            return false;
        }
        if self.index.get() == -1 {
            return false;
        }
        if self.terminal.get() == TerminalType::None {
            return false;
        }
        true
    }
}

#[derive(Default)]
pub struct ShipAiInstantTradelaneDirective {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
    pub target: Cell<ObjectId>,
    pub next_ring: Cell<ObjectId>,
}

impl ShipAiInstantTradelaneDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::DirectiveInstantTradelane),
            target: Cell::new(ObjectId::default()),
            next_ring: Cell::new(ObjectId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ShipAiOperation for ShipAiInstantTradelaneDirective {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        self.target.get() != ObjectId::none()
    }
}

#[derive(Default)]
pub struct ShipAiDelayDirective {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
    pub time: Cell<f32>,
    pub squad_wait: RefCell<Option<Rc<ShipAiSquadWait>>>,
}

impl ShipAiDelayDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::DirectiveDelay),
            time: Cell::new(0.0),
            squad_wait: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub struct ShipAiSquadWait {
    pub arrival_range: f32,
    pub ends: Cell<Option<f64>>,
}

impl ShipAiSquadWait {
    pub fn new(arrival_range: f32) -> Rc<Self> {
        Rc::new(Self {
            arrival_range,
            ends: Cell::new(None),
        })
    }
}

impl ShipAiOperation for ShipAiDelayDirective {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        self.time.get() != 0.0
    }
}

#[derive(Default)]
pub struct ShipAiCancelDirective {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
}

impl ShipAiCancelDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::DirectiveCancel),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ShipAiOperation for ShipAiCancelDirective {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        true
    }
}

#[derive(Default)]
pub struct ShipAiWaitForPlayerManeuverDirective {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
    pub maneuver: RefCell<Option<String>>,
}

impl ShipAiWaitForPlayerManeuverDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::DirectiveWaitForPlayerManeuver),
            maneuver: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ShipAiOperation for ShipAiWaitForPlayerManeuverDirective {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        let behavior = BehaviorTypes::get_behavior_id(self.maneuver.borrow().as_deref());
        behavior.0 < BehaviorTypes::COUNT && behavior != BehaviorType::None
    }
}

#[derive(Default)]
pub struct ShipAiIdleDirective {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
}

impl ShipAiIdleDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::DirectiveIdle),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ShipAiOperation for ShipAiIdleDirective {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        true
    }
}

pub struct ShipAiGuideDirective {
    pub this: Weak<Self>,
    pub base: ShipAiOperationBase,
    pub goto: Rc<ShipAiGotoDirective>,
    pub follow: Rc<ShipAiFollowDirective>,
    pub lead: Cell<bool>,
    pub period: Cell<f32>,
    pub max_angle: Cell<f32>,
    pub max_closing: Cell<f32>,
    pub min_closing: Cell<f32>,
    pub range: f32,
}

impl ShipAiGuideDirective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ShipAiOperationBase::new(ShipAiOperationType::DirectiveGuide),
            goto: ShipAiGotoDirective::new(),
            follow: ShipAiFollowDirective::new(),
            lead: Cell::new(true),
            period: Cell::new(10.0),
            max_angle: Cell::new(FRAC_PI_8),
            max_closing: Cell::new(10.0),
            min_closing: Cell::new(-10.0),
            range: 400.0,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ShipAiOperation for ShipAiGuideDirective {
    fn ship_ai_operation_base(&self) -> &ShipAiOperationBase {
        &self.base
    }
    fn ship_ai_operation_rc(&self) -> Rc<dyn ShipAiOperation> {
        self.rc()
    }
    fn validate(&self) -> bool {
        self.goto.validate() && self.follow.validate()
    }
}

pub struct ShipAiPersonality {
    pub this: Weak<Self>,
    pub evade_dodge: Rc<ShipAiPersonalityEvadeDodgeUse>,
    pub evade_break: Rc<ShipAiPersonalityEvadeBreakUse>,
    pub buzz_head_toward: Rc<ShipAiPersonalityBuzzHeadTowardUse>,
    pub buzz_pass_by: Rc<ShipAiPersonalityBuzzPassByUse>,
    pub trail: Rc<ShipAiPersonalityTrailUse>,
    pub strafe: Rc<ShipAiPersonalityStrafeUse>,
    pub engine_kill: Rc<ShipAiPersonalityEngineKillUse>,
    pub repair: Rc<ShipAiPersonalityRepairUse>,
    pub gun: Rc<ShipAiPersonalityGunUse>,
    pub mine: Rc<ShipAiPersonalityMineUse>,
    pub missile: Rc<ShipAiPersonalityMissileUse>,
    pub damage_reaction: Rc<ShipAiPersonalityDamageReactionSettings>,
    pub missile_reaction: Rc<ShipAiPersonalityMissileReactionSettings>,
    pub countermeasure: Rc<ShipAiPersonalityCountermeasureUse>,
    pub formation: Rc<ShipAiPersonalityFormationUse>,
    pub job: Rc<ShipAiPersonalityJobSettings>,
}

impl ShipAiPersonality {
    pub const SCAN_CHANCE_DEFAULT: f32 = -1.0;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            evade_dodge: ShipAiPersonalityEvadeDodgeUse::new(),
            evade_break: ShipAiPersonalityEvadeBreakUse::new(),
            buzz_head_toward: ShipAiPersonalityBuzzHeadTowardUse::new(),
            buzz_pass_by: ShipAiPersonalityBuzzPassByUse::new(),
            trail: ShipAiPersonalityTrailUse::new(),
            strafe: ShipAiPersonalityStrafeUse::new(),
            engine_kill: ShipAiPersonalityEngineKillUse::new(),
            repair: ShipAiPersonalityRepairUse::new(),
            gun: ShipAiPersonalityGunUse::new(),
            mine: ShipAiPersonalityMineUse::new(),
            missile: ShipAiPersonalityMissileUse::new(),
            damage_reaction: ShipAiPersonalityDamageReactionSettings::new(),
            missile_reaction: ShipAiPersonalityMissileReactionSettings::new(),
            countermeasure: ShipAiPersonalityCountermeasureUse::new(),
            formation: ShipAiPersonalityFormationUse::new(),
            job: ShipAiPersonalityJobSettings::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_range_threshold_value(&self) -> f32 {
        if self.job.range_threshold.get() == 1 {
            return ShipAi::RANGE_THRESHOLD * (2.0 / 3.0);
        }
        if self.job.range_threshold.get() == 2 {
            return ShipAi::RANGE_THRESHOLD * (1.0 / 3.0);
        }
        ShipAi::RANGE_THRESHOLD
    }
    pub fn get_toughness_ratio(&self, toughness: ShipAiPersonalityToughnessType) -> f32 {
        match toughness {
            ShipAiPersonalityToughnessType::Easiest => 0.15,
            ShipAiPersonalityToughnessType::Easy => 0.35,
            ShipAiPersonalityToughnessType::Equal => 0.65,
            ShipAiPersonalityToughnessType::Hard => 0.85,
            ShipAiPersonalityToughnessType::Hardest => 1.0,
        }
    }
    pub fn duplicate(&self) -> Rc<ShipAiPersonality> {
        let copy = ShipAiPersonality::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<ShipAiPersonality>) {
        self.evade_dodge.copy_from(&other.evade_dodge);
        self.evade_break.copy_from(&other.evade_break);
        self.buzz_head_toward.copy_from(&other.buzz_head_toward);
        self.buzz_pass_by.copy_from(&other.buzz_pass_by);
        self.trail.copy_from(&other.trail);
        self.strafe.copy_from(&other.strafe);
        self.engine_kill.copy_from(&other.engine_kill);
        self.repair.copy_from(&other.repair);
        self.gun.copy_from(&other.gun);
        self.mine.copy_from(&other.mine);
        self.missile.copy_from(&other.missile);
        self.damage_reaction.copy_from(&other.damage_reaction);
        self.missile_reaction.copy_from(&other.missile_reaction);
        self.countermeasure.copy_from(&other.countermeasure);
        self.formation.copy_from(&other.formation);
        self.job.copy_from(&other.job);
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum ShipAiPersonalityToughnessType {
    #[default]
    Easiest = 0,
    Easy = 1,
    Equal = 2,
    Hard = 3,
    Hardest = 4,
}

#[derive(Default)]
pub struct ShipAiPersonalityBuzzHeadTowardUse {
    pub this: Weak<Self>,
    pub buzz_max_time_to_head_away: Cell<f32>,
    pub buzz_head_toward_style_weight: RefCell<Vec<f32>>,
    pub buzz_min_distance_to_head_toward: Cell<f32>,
    pub buzz_min_distance_to_head_toward_variance_percent: Cell<f32>,
    pub buzz_head_toward_engine_throttle: Cell<f32>,
    pub buzz_head_toward_turn_throttle: Cell<f32>,
    pub buzz_head_toward_roll_throttle: Cell<f32>,
    pub buzz_head_toward_roll_flip_direction: Cell<bool>,
    pub buzz_dodge_direction_weight: Cell<DirectionWeights>,
    pub buzz_dodge_turn_throttle: Cell<f32>,
    pub buzz_dodge_cone_angle: Cell<f32>,
    pub buzz_dodge_cone_angle_variance_percent: Cell<f32>,
    pub buzz_dodge_waggle_axis_cone_angle: Cell<f32>,
    pub buzz_dodge_roll_angle: Cell<f32>,
    pub buzz_dodge_interval_time: Cell<f32>,
    pub buzz_dodge_interval_time_variance_percent: Cell<f32>,
    pub buzz_slide_throttle: Cell<f32>,
    pub buzz_slide_interval_time: Cell<f32>,
    pub buzz_slide_interval_time_variance_percent: Cell<f32>,
}

impl ShipAiPersonalityBuzzHeadTowardUse {
    pub const STYLE_COUNT: i32 = 3;
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            buzz_head_toward_style_weight: RefCell::new(vec![
                Default::default();
                Self::STYLE_COUNT as usize
            ]),
            ..Default::default()
        });
        value.buzz_head_toward_style_weight.borrow_mut()[0] = 0.0;
        value.buzz_head_toward_style_weight.borrow_mut()[1] = 0.0;
        value.buzz_head_toward_style_weight.borrow_mut()[2] = 0.0;
        value.buzz_head_toward_engine_throttle.set(1.0);
        value.buzz_head_toward_turn_throttle.set(1.0);
        value.buzz_head_toward_roll_throttle.set(0.0);
        value.buzz_head_toward_roll_flip_direction.set(false);
        value.buzz_dodge_turn_throttle.set(1.0);
        value.buzz_dodge_cone_angle.set(FRAC_PI_4);
        value.buzz_dodge_cone_angle_variance_percent.set(0.0);
        value.buzz_dodge_waggle_axis_cone_angle.set(0.0);
        value.buzz_dodge_roll_angle.set(0.0);
        value.buzz_dodge_interval_time.set(2.0);
        value.buzz_dodge_interval_time_variance_percent.set(0.0);
        value.buzz_slide_throttle.set(1.0);
        value.buzz_slide_interval_time.set(2.0);
        value.buzz_slide_interval_time_variance_percent.set(0.4);
        value.buzz_min_distance_to_head_toward.set(400.0);
        value
            .buzz_min_distance_to_head_toward_variance_percent
            .set(1.0);
        value.buzz_max_time_to_head_away.set(4.0);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ICopyFrom<Rc<ShipAiPersonalityBuzzHeadTowardUse>> for ShipAiPersonalityBuzzHeadTowardUse {
    fn copy_from(&self, other: &Rc<ShipAiPersonalityBuzzHeadTowardUse>) {
        self.buzz_max_time_to_head_away
            .set(other.buzz_max_time_to_head_away.get());
        let buzz_head_toward_style_weight = other.buzz_head_toward_style_weight.borrow().clone();
        self.buzz_head_toward_style_weight.borrow_mut()[..Self::STYLE_COUNT as usize]
            .copy_from_slice(&buzz_head_toward_style_weight[..Self::STYLE_COUNT as usize]);
        self.buzz_min_distance_to_head_toward
            .set(other.buzz_min_distance_to_head_toward.get());
        self.buzz_min_distance_to_head_toward_variance_percent.set(
            other
                .buzz_min_distance_to_head_toward_variance_percent
                .get(),
        );
        self.buzz_head_toward_engine_throttle
            .set(other.buzz_head_toward_engine_throttle.get());
        self.buzz_head_toward_turn_throttle
            .set(other.buzz_head_toward_turn_throttle.get());
        self.buzz_head_toward_roll_throttle
            .set(other.buzz_head_toward_roll_throttle.get());
        self.buzz_head_toward_roll_flip_direction
            .set(other.buzz_head_toward_roll_flip_direction.get());
        self.buzz_dodge_direction_weight
            .set(other.buzz_dodge_direction_weight.get());
        self.buzz_dodge_turn_throttle
            .set(other.buzz_dodge_turn_throttle.get());
        self.buzz_dodge_cone_angle
            .set(other.buzz_dodge_cone_angle.get());
        self.buzz_dodge_cone_angle_variance_percent
            .set(other.buzz_dodge_cone_angle_variance_percent.get());
        self.buzz_dodge_waggle_axis_cone_angle
            .set(other.buzz_dodge_waggle_axis_cone_angle.get());
        self.buzz_dodge_roll_angle
            .set(other.buzz_dodge_roll_angle.get());
        self.buzz_dodge_interval_time
            .set(other.buzz_dodge_interval_time.get());
        self.buzz_dodge_interval_time_variance_percent
            .set(other.buzz_dodge_interval_time_variance_percent.get());
        self.buzz_slide_throttle
            .set(other.buzz_slide_throttle.get());
        self.buzz_slide_interval_time
            .set(other.buzz_slide_interval_time.get());
        self.buzz_slide_interval_time_variance_percent
            .set(other.buzz_slide_interval_time_variance_percent.get());
    }
}

#[derive(Default)]
pub struct ShipAiPersonalityBuzzPassByUse {
    pub this: Weak<Self>,
    pub buzz_pass_by_style_weight: RefCell<Vec<f32>>,
    pub buzz_distance_to_pass_by: Cell<f32>,
    pub buzz_pass_by_time: Cell<f32>,
    pub buzz_drop_bomb_on_pass_by: Cell<bool>,
    pub buzz_break_direction_weight: Cell<DirectionWeights>,
    pub buzz_break_turn_throttle: Cell<f32>,
    pub buzz_pass_by_roll_throttle: Cell<f32>,
}

impl ShipAiPersonalityBuzzPassByUse {
    pub const STYLE_COUNT: i32 = 3;
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            buzz_pass_by_style_weight: RefCell::new(vec![
                Default::default();
                Self::STYLE_COUNT as usize
            ]),
            ..Default::default()
        });
        value.buzz_pass_by_style_weight.borrow_mut()[0] = 0.0;
        value.buzz_pass_by_style_weight.borrow_mut()[1] = 0.0;
        value.buzz_pass_by_style_weight.borrow_mut()[2] = 0.0;
        value.buzz_distance_to_pass_by.set(100.0);
        value.buzz_pass_by_time.set(3.0);
        value.buzz_break_turn_throttle.set(1.0);
        value.buzz_pass_by_roll_throttle.set(0.0);
        value.buzz_drop_bomb_on_pass_by.set(false);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ICopyFrom<Rc<ShipAiPersonalityBuzzPassByUse>> for ShipAiPersonalityBuzzPassByUse {
    fn copy_from(&self, other: &Rc<ShipAiPersonalityBuzzPassByUse>) {
        let buzz_pass_by_style_weight = other.buzz_pass_by_style_weight.borrow().clone();
        self.buzz_pass_by_style_weight.borrow_mut()[..Self::STYLE_COUNT as usize]
            .copy_from_slice(&buzz_pass_by_style_weight[..Self::STYLE_COUNT as usize]);
        self.buzz_distance_to_pass_by
            .set(other.buzz_distance_to_pass_by.get());
        self.buzz_pass_by_time.set(other.buzz_pass_by_time.get());
        self.buzz_drop_bomb_on_pass_by
            .set(other.buzz_drop_bomb_on_pass_by.get());
        self.buzz_break_direction_weight
            .set(other.buzz_break_direction_weight.get());
        self.buzz_break_turn_throttle
            .set(other.buzz_break_turn_throttle.get());
        self.buzz_pass_by_roll_throttle
            .set(other.buzz_pass_by_roll_throttle.get());
    }
}

#[derive(Default)]
pub struct ShipAiPersonalityCountermeasureUse {
    pub this: Weak<Self>,
    pub countermeasure_active_time: Cell<f32>,
    pub countermeasure_unactive_time: Cell<f32>,
}

impl ShipAiPersonalityCountermeasureUse {
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Default::default()
        });
        value.countermeasure_active_time.set(1.0);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ICopyFrom<Rc<ShipAiPersonalityCountermeasureUse>> for ShipAiPersonalityCountermeasureUse {
    fn copy_from(&self, other: &Rc<ShipAiPersonalityCountermeasureUse>) {
        self.countermeasure_active_time
            .set(other.countermeasure_active_time.get());
        self.countermeasure_unactive_time
            .set(other.countermeasure_unactive_time.get());
    }
}

#[derive(Default)]
pub struct ShipAiPersonalityDamageReactionSettings {
    pub this: Weak<Self>,
    pub evade_break_damage_trigger_percent: Cell<f32>,
    pub evade_dodge_more_damage_trigger_percent: Cell<f32>,
    pub drop_mines_damage_trigger_percent: Cell<f32>,
    pub drop_mines_damage_trigger_time: Cell<f32>,
    pub engine_kill_face_damage_trigger_percent: Cell<f32>,
    pub engine_kill_face_damage_trigger_time: Cell<f32>,
    pub roll_damage_trigger_percent: Cell<f32>,
    pub roll_damage_trigger_time: Cell<f32>,
    pub afterburner_damage_trigger_percent: Cell<f32>,
    pub afterburner_damage_trigger_time: Cell<f32>,
    pub brake_reverse_damage_trigger_percent: Cell<f32>,
    pub fire_missiles_damage_trigger_percent: Cell<f32>,
    pub fire_missiles_damage_trigger_time: Cell<f32>,
    pub fire_guns_damage_trigger_percent: Cell<f32>,
    pub fire_guns_damage_trigger_time: Cell<f32>,
}

impl ShipAiPersonalityDamageReactionSettings {
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Default::default()
        });
        value.evade_break_damage_trigger_percent.set(1.0);
        value.evade_dodge_more_damage_trigger_percent.set(0.2);
        value.drop_mines_damage_trigger_percent.set(1.0);
        value.drop_mines_damage_trigger_time.set(1.0);
        value.engine_kill_face_damage_trigger_percent.set(1.0);
        value.engine_kill_face_damage_trigger_time.set(2.0);
        value.roll_damage_trigger_percent.set(1.0);
        value.roll_damage_trigger_time.set(1.0);
        value.afterburner_damage_trigger_percent.set(1.0);
        value.afterburner_damage_trigger_time.set(1.5);
        value.brake_reverse_damage_trigger_percent.set(1.0);
        value.fire_missiles_damage_trigger_percent.set(1.0);
        value.fire_missiles_damage_trigger_time.set(0.5);
        value.fire_guns_damage_trigger_percent.set(1.0);
        value.fire_guns_damage_trigger_time.set(1.0);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ICopyFrom<Rc<ShipAiPersonalityDamageReactionSettings>>
    for ShipAiPersonalityDamageReactionSettings
{
    fn copy_from(&self, other: &Rc<ShipAiPersonalityDamageReactionSettings>) {
        self.evade_break_damage_trigger_percent
            .set(other.evade_break_damage_trigger_percent.get());
        self.evade_dodge_more_damage_trigger_percent
            .set(other.evade_dodge_more_damage_trigger_percent.get());
        self.drop_mines_damage_trigger_percent
            .set(other.drop_mines_damage_trigger_percent.get());
        self.drop_mines_damage_trigger_time
            .set(other.drop_mines_damage_trigger_time.get());
        self.engine_kill_face_damage_trigger_percent
            .set(other.engine_kill_face_damage_trigger_percent.get());
        self.engine_kill_face_damage_trigger_time
            .set(other.engine_kill_face_damage_trigger_time.get());
        self.roll_damage_trigger_percent
            .set(other.roll_damage_trigger_percent.get());
        self.roll_damage_trigger_time
            .set(other.roll_damage_trigger_time.get());
        self.afterburner_damage_trigger_percent
            .set(other.afterburner_damage_trigger_percent.get());
        self.afterburner_damage_trigger_time
            .set(other.afterburner_damage_trigger_time.get());
        self.brake_reverse_damage_trigger_percent
            .set(other.brake_reverse_damage_trigger_percent.get());
        self.fire_missiles_damage_trigger_percent
            .set(other.fire_missiles_damage_trigger_percent.get());
        self.fire_missiles_damage_trigger_time
            .set(other.fire_missiles_damage_trigger_time.get());
        self.fire_guns_damage_trigger_percent
            .set(other.fire_guns_damage_trigger_percent.get());
        self.fire_guns_damage_trigger_time
            .set(other.fire_guns_damage_trigger_time.get());
    }
}

#[derive(Default)]
pub struct ShipAiPersonalityEngineKillUse {
    pub this: Weak<Self>,
    pub engine_kill_search_time: Cell<f32>,
    pub engine_kill_face_time: Cell<f32>,
    pub engine_kill_use_afterburner: Cell<bool>,
    pub engine_kill_afterburner_time: Cell<f32>,
    pub engine_kill_max_target_distance: Cell<f32>,
}

impl ShipAiPersonalityEngineKillUse {
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Default::default()
        });
        value.engine_kill_search_time.set(6.0);
        value.engine_kill_face_time.set(3.0);
        value.engine_kill_afterburner_time.set(0.5);
        value.engine_kill_max_target_distance.set(700.0);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ICopyFrom<Rc<ShipAiPersonalityEngineKillUse>> for ShipAiPersonalityEngineKillUse {
    fn copy_from(&self, other: &Rc<ShipAiPersonalityEngineKillUse>) {
        self.engine_kill_search_time
            .set(other.engine_kill_search_time.get());
        self.engine_kill_face_time
            .set(other.engine_kill_face_time.get());
        self.engine_kill_use_afterburner
            .set(other.engine_kill_use_afterburner.get());
        self.engine_kill_afterburner_time
            .set(other.engine_kill_afterburner_time.get());
        self.engine_kill_max_target_distance
            .set(other.engine_kill_max_target_distance.get());
    }
}

#[derive(Default)]
pub struct ShipAiPersonalityEvadeBreakUse {
    pub this: Weak<Self>,
    pub evade_break_time: Cell<f32>,
    pub evade_break_interval_time: Cell<f32>,
    pub evade_break_afterburner_delay: Cell<f32>,
    pub evade_break_afterburner_delay_variance_percent: Cell<f32>,
    pub evade_break_direction_weight: Cell<DirectionWeights>,
    pub evade_break_roll_throttle: Cell<f32>,
    pub evade_break_turn_throttle: Cell<f32>,
    pub evade_break_style_weight: RefCell<Vec<f32>>,
    pub evade_break_attempt_reverse_time: Cell<f32>,
    pub evade_break_reverse_distance: Cell<f32>,
}

impl ShipAiPersonalityEvadeBreakUse {
    pub const STYLE_COUNT: i32 = 3;
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            evade_break_style_weight: RefCell::new(vec![
                Default::default();
                Self::STYLE_COUNT as usize
            ]),
            ..Default::default()
        });
        value.evade_break_time.set(3.0);
        value.evade_break_interval_time.set(100000.0);
        value.evade_break_turn_throttle.set(1.0);
        value.evade_break_attempt_reverse_time.set(4.0);
        value.evade_break_reverse_distance.set(150.0);
        value.evade_break_style_weight.borrow_mut()[0] = 0.0;
        value.evade_break_style_weight.borrow_mut()[1] = 0.0;
        value.evade_break_style_weight.borrow_mut()[2] = 0.0;
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ICopyFrom<Rc<ShipAiPersonalityEvadeBreakUse>> for ShipAiPersonalityEvadeBreakUse {
    fn copy_from(&self, other: &Rc<ShipAiPersonalityEvadeBreakUse>) {
        self.evade_break_time.set(other.evade_break_time.get());
        self.evade_break_interval_time
            .set(other.evade_break_interval_time.get());
        self.evade_break_afterburner_delay
            .set(other.evade_break_afterburner_delay.get());
        self.evade_break_afterburner_delay_variance_percent
            .set(other.evade_break_afterburner_delay_variance_percent.get());
        self.evade_break_direction_weight
            .set(other.evade_break_direction_weight.get());
        self.evade_break_roll_throttle
            .set(other.evade_break_roll_throttle.get());
        self.evade_break_turn_throttle
            .set(other.evade_break_turn_throttle.get());
        let evade_break_style_weight = other.evade_break_style_weight.borrow().clone();
        self.evade_break_style_weight.borrow_mut()[..Self::STYLE_COUNT as usize]
            .copy_from_slice(&evade_break_style_weight[..Self::STYLE_COUNT as usize]);
        self.evade_break_attempt_reverse_time
            .set(other.evade_break_attempt_reverse_time.get());
        self.evade_break_reverse_distance
            .set(other.evade_break_reverse_distance.get());
    }
}

#[derive(Default)]
pub struct ShipAiPersonalityEvadeDodgeUse {
    pub this: Weak<Self>,
    pub evade_activate_range: Cell<f32>,
    pub evade_dodge_style_weight: RefCell<Vec<f32>>,
    pub evade_dodge_cone_angle: Cell<f32>,
    pub evade_dodge_cone_angle_variance_percent: Cell<f32>,
    pub evade_dodge_waggle_axis_cone_angle: Cell<f32>,
    pub evade_dodge_roll_angle: Cell<f32>,
    pub evade_dodge_interval_time: Cell<f32>,
    pub evade_dodge_interval_time_variance_percent: Cell<f32>,
    pub evade_dodge_distance: Cell<f32>,
    pub evade_dodge_time: Cell<f32>,
    pub evade_dodge_slide_throttle: Cell<f32>,
    pub evade_dodge_turn_throttle: Cell<f32>,
    pub evade_dodge_corkscrew_turn_throttle: Cell<f32>,
    pub evade_dodge_corkscrew_roll_throttle: Cell<f32>,
    pub evade_dodge_corkscrew_roll_flip_direction: Cell<bool>,
    pub evade_dodge_direction_weight: Cell<DirectionWeights>,
}

impl ShipAiPersonalityEvadeDodgeUse {
    pub const STYLE_COUNT: i32 = 4;
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            evade_dodge_style_weight: RefCell::new(vec![
                Default::default();
                Self::STYLE_COUNT as usize
            ]),
            ..Default::default()
        });
        value.evade_activate_range.set(500.0);
        value.evade_dodge_style_weight.borrow_mut()[0] = 0.0;
        value.evade_dodge_style_weight.borrow_mut()[1] = 0.0;
        value.evade_dodge_style_weight.borrow_mut()[2] = 0.0;
        value.evade_dodge_style_weight.borrow_mut()[3] = 0.0;
        value.evade_dodge_cone_angle.set(FRAC_PI_4);
        value.evade_dodge_cone_angle_variance_percent.set(0.0);
        value.evade_dodge_waggle_axis_cone_angle.set(0.0);
        value.evade_dodge_roll_angle.set(0.0);
        value.evade_dodge_interval_time.set(1.0);
        value.evade_dodge_interval_time_variance_percent.set(0.0);
        value.evade_dodge_distance.set(100.0);
        value.evade_dodge_time.set(10.0);
        value.evade_dodge_slide_throttle.set(0.6);
        value.evade_dodge_turn_throttle.set(0.6);
        value.evade_dodge_corkscrew_turn_throttle.set(0.15);
        value.evade_dodge_corkscrew_roll_throttle.set(1.0);
        value.evade_dodge_corkscrew_roll_flip_direction.set(false);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ICopyFrom<Rc<ShipAiPersonalityEvadeDodgeUse>> for ShipAiPersonalityEvadeDodgeUse {
    fn copy_from(&self, other: &Rc<ShipAiPersonalityEvadeDodgeUse>) {
        self.evade_activate_range
            .set(other.evade_activate_range.get());
        let evade_dodge_style_weight = other.evade_dodge_style_weight.borrow().clone();
        self.evade_dodge_style_weight.borrow_mut()[..Self::STYLE_COUNT as usize]
            .copy_from_slice(&evade_dodge_style_weight[..Self::STYLE_COUNT as usize]);
        self.evade_dodge_cone_angle
            .set(other.evade_dodge_cone_angle.get());
        self.evade_dodge_cone_angle_variance_percent
            .set(other.evade_dodge_cone_angle_variance_percent.get());
        self.evade_dodge_waggle_axis_cone_angle
            .set(other.evade_dodge_waggle_axis_cone_angle.get());
        self.evade_dodge_roll_angle
            .set(other.evade_dodge_roll_angle.get());
        self.evade_dodge_interval_time
            .set(other.evade_dodge_interval_time.get());
        self.evade_dodge_interval_time_variance_percent
            .set(other.evade_dodge_interval_time_variance_percent.get());
        self.evade_dodge_distance
            .set(other.evade_dodge_distance.get());
        self.evade_dodge_time.set(other.evade_dodge_time.get());
        self.evade_dodge_slide_throttle
            .set(other.evade_dodge_slide_throttle.get());
        self.evade_dodge_turn_throttle
            .set(other.evade_dodge_turn_throttle.get());
        self.evade_dodge_corkscrew_turn_throttle
            .set(other.evade_dodge_corkscrew_turn_throttle.get());
        self.evade_dodge_corkscrew_roll_throttle
            .set(other.evade_dodge_corkscrew_roll_throttle.get());
        self.evade_dodge_corkscrew_roll_flip_direction
            .set(other.evade_dodge_corkscrew_roll_flip_direction.get());
        self.evade_dodge_direction_weight
            .set(other.evade_dodge_direction_weight.get());
    }
}

#[derive(Default)]
pub struct ShipAiPersonalityFormationUse {
    pub this: Weak<Self>,
    pub force_attack_formation_active_time: Cell<f32>,
    pub force_attack_formation_unactive_time: Cell<f32>,
    pub break_formation_damage_trigger_percent: Cell<f32>,
    pub break_formation_damage_trigger_time: Cell<f32>,
    pub break_apart_formation_damage_trigger_percent: Cell<f32>,
    pub break_apart_formation_damage_trigger_time: Cell<f32>,
    pub break_formation_missile_reaction_time: Cell<f32>,
    pub break_apart_formation_missile_reaction_time: Cell<f32>,
    pub break_apart_formation_on_buzz_head_toward: Cell<bool>,
    pub break_formation_on_buzz_head_toward_time: Cell<f32>,
    pub regroup_formation_on_buzz_head_toward: Cell<bool>,
    pub break_apart_formation_on_buzz_pass_by: Cell<bool>,
    pub break_formation_on_buzz_pass_by_time: Cell<f32>,
    pub regroup_formation_on_buzz_pass_by: Cell<bool>,
    pub break_apart_formation_on_evade_dodge: Cell<bool>,
    pub break_formation_on_evade_dodge_time: Cell<f32>,
    pub regroup_formation_on_evade_dodge: Cell<bool>,
    pub break_apart_formation_on_evade_break: Cell<bool>,
    pub break_formation_on_evade_break_time: Cell<f32>,
    pub regroup_formation_on_evade_break: Cell<bool>,
    pub formation_exit_mode: Cell<FormationExitMode>,
    pub formation_exit_top_turn_break_away_throttle: Cell<f32>,
    pub formation_exit_roll_outrun_throttle: Cell<f32>,
    pub formation_exit_max_time: Cell<f32>,
    pub leader_makes_me_tougher: Cell<bool>,
}

impl ShipAiPersonalityFormationUse {
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Default::default()
        });
        value.force_attack_formation_active_time.set(1.0);
        value.break_formation_damage_trigger_percent.set(1.0);
        value.break_formation_damage_trigger_time.set(4.0);
        value.break_apart_formation_damage_trigger_percent.set(1.0);
        value.break_apart_formation_damage_trigger_time.set(4.0);
        value.break_apart_formation_missile_reaction_time.set(4.0);
        value.break_formation_on_buzz_head_toward_time.set(4.0);
        value.break_formation_on_buzz_pass_by_time.set(4.0);
        value.break_formation_on_evade_dodge_time.set(4.0);
        value.break_formation_on_evade_break_time.set(4.0);
        value.formation_exit_mode.set(FormationExitMode::Nothing);
        value.formation_exit_top_turn_break_away_throttle.set(1.0);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ICopyFrom<Rc<ShipAiPersonalityFormationUse>> for ShipAiPersonalityFormationUse {
    fn copy_from(&self, other: &Rc<ShipAiPersonalityFormationUse>) {
        self.force_attack_formation_active_time
            .set(other.force_attack_formation_active_time.get());
        self.force_attack_formation_unactive_time
            .set(other.force_attack_formation_unactive_time.get());
        self.break_formation_damage_trigger_percent
            .set(other.break_formation_damage_trigger_percent.get());
        self.break_formation_damage_trigger_time
            .set(other.break_formation_damage_trigger_time.get());
        self.break_apart_formation_damage_trigger_percent
            .set(other.break_apart_formation_damage_trigger_percent.get());
        self.break_apart_formation_damage_trigger_time
            .set(other.break_apart_formation_damage_trigger_time.get());
        self.break_formation_missile_reaction_time
            .set(other.break_formation_missile_reaction_time.get());
        self.break_apart_formation_missile_reaction_time
            .set(other.break_apart_formation_missile_reaction_time.get());
        self.break_apart_formation_on_buzz_head_toward
            .set(other.break_apart_formation_on_buzz_head_toward.get());
        self.break_formation_on_buzz_head_toward_time
            .set(other.break_formation_on_buzz_head_toward_time.get());
        self.regroup_formation_on_buzz_head_toward
            .set(other.regroup_formation_on_buzz_head_toward.get());
        self.break_apart_formation_on_buzz_pass_by
            .set(other.break_apart_formation_on_buzz_pass_by.get());
        self.break_formation_on_buzz_pass_by_time
            .set(other.break_formation_on_buzz_pass_by_time.get());
        self.regroup_formation_on_buzz_pass_by
            .set(other.regroup_formation_on_buzz_pass_by.get());
        self.break_apart_formation_on_evade_dodge
            .set(other.break_apart_formation_on_evade_dodge.get());
        self.break_formation_on_evade_dodge_time
            .set(other.break_formation_on_evade_dodge_time.get());
        self.regroup_formation_on_evade_dodge
            .set(other.regroup_formation_on_evade_dodge.get());
        self.break_apart_formation_on_evade_break
            .set(other.break_apart_formation_on_evade_break.get());
        self.break_formation_on_evade_break_time
            .set(other.break_formation_on_evade_break_time.get());
        self.regroup_formation_on_evade_break
            .set(other.regroup_formation_on_evade_break.get());
        self.formation_exit_mode
            .set(other.formation_exit_mode.get());
        self.formation_exit_top_turn_break_away_throttle
            .set(other.formation_exit_top_turn_break_away_throttle.get());
        self.formation_exit_roll_outrun_throttle
            .set(other.formation_exit_roll_outrun_throttle.get());
        self.formation_exit_max_time
            .set(other.formation_exit_max_time.get());
        self.leader_makes_me_tougher
            .set(other.leader_makes_me_tougher.get());
    }
}

#[derive(Default)]
pub struct ShipAiPersonalityGunUse {
    pub this: Weak<Self>,
    pub fire_style: Cell<FireStyle>,
    pub gun_fire_interval_time: Cell<f32>,
    pub gun_fire_interval_variance_percent: Cell<f32>,
    pub gun_fire_burst_interval_time: Cell<f32>,
    pub gun_fire_burst_interval_variance_percent: Cell<f32>,
    pub gun_fire_no_burst_interval_time: Cell<f32>,
    pub gun_fire_accuracy_cone_angle: Cell<f32>,
    pub gun_fire_accuracy_power: Cell<f32>,
    pub gun_fire_accuracy_power_npc: Cell<f32>,
    pub gun_range_threshold: Cell<f32>,
    pub gun_range_threshold_variance_percent: Cell<f32>,
    pub gun_target_point_switch_time: Cell<f32>,
    pub auto_turret_interval_time: Cell<f32>,
    pub auto_turret_burst_interval_time: Cell<f32>,
    pub auto_turret_no_burst_interval_time: Cell<f32>,
    pub auto_turret_burst_interval_variance_percent: Cell<f32>,
}

impl ShipAiPersonalityGunUse {
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Default::default()
        });
        value.gun_fire_interval_variance_percent.set(0.5);
        value.gun_fire_burst_interval_time.set(1.5);
        value.gun_fire_burst_interval_variance_percent.set(0.1);
        value.gun_fire_no_burst_interval_time.set(0.1);
        value.gun_fire_accuracy_power.set(1.0);
        value.gun_fire_accuracy_power_npc.set(6.0);
        value.gun_range_threshold.set(1.0);
        value.gun_range_threshold_variance_percent.set(0.2);
        value.gun_target_point_switch_time.set(1.5);
        value.auto_turret_burst_interval_time.set(1.0);
        value.auto_turret_burst_interval_variance_percent.set(0.1);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ICopyFrom<Rc<ShipAiPersonalityGunUse>> for ShipAiPersonalityGunUse {
    fn copy_from(&self, other: &Rc<ShipAiPersonalityGunUse>) {
        self.fire_style.set(other.fire_style.get());
        self.gun_fire_interval_time
            .set(other.gun_fire_interval_time.get());
        self.gun_fire_interval_variance_percent
            .set(other.gun_fire_interval_variance_percent.get());
        self.gun_fire_burst_interval_time
            .set(other.gun_fire_burst_interval_time.get());
        self.gun_fire_burst_interval_variance_percent
            .set(other.gun_fire_burst_interval_variance_percent.get());
        self.gun_fire_no_burst_interval_time
            .set(other.gun_fire_no_burst_interval_time.get());
        self.gun_fire_accuracy_cone_angle
            .set(other.gun_fire_accuracy_cone_angle.get());
        self.gun_fire_accuracy_power
            .set(other.gun_fire_accuracy_power.get());
        self.gun_fire_accuracy_power_npc
            .set(other.gun_fire_accuracy_power_npc.get());
        self.gun_range_threshold
            .set(other.gun_range_threshold.get());
        self.gun_range_threshold_variance_percent
            .set(other.gun_range_threshold_variance_percent.get());
        self.gun_target_point_switch_time
            .set(other.gun_target_point_switch_time.get());
        self.auto_turret_interval_time
            .set(other.auto_turret_interval_time.get());
        self.auto_turret_burst_interval_time
            .set(other.auto_turret_burst_interval_time.get());
        self.auto_turret_no_burst_interval_time
            .set(other.auto_turret_no_burst_interval_time.get());
        self.auto_turret_burst_interval_variance_percent
            .set(other.auto_turret_burst_interval_variance_percent.get());
    }
}

#[derive(Default)]
pub struct ShipAiPersonalityJobSettings {
    pub this: Weak<Self>,
    pub range_threshold: Cell<i32>,
    pub scene_toughness_threshold: Cell<ShipAiPersonalityToughnessType>,
    pub combat_drift_distance: Cell<f32>,
    pub attack_orders: RefCell<Vec<ShipAiPersonalityJobSettingsAttackOrder>>,
    pub attack_subtarget_order: RefCell<Vec<AttackSubtarget>>,
    pub wait_for_leader_target: Cell<bool>,
    pub maximum_leader_target_distance: Cell<f32>,
    pub field_targeting: Cell<FieldTargeting>,
    pub loot_preference: Cell<LootPreference>,
    pub loot_flee_threshold: Cell<ShipAiPersonalityToughnessType>,
    pub wanted_cargo_count: Cell<i32>,
    pub wanted_cargo: RefCell<Vec<ArchetypeId>>,
    pub flee_scene_threat_style: Cell<ShipAiPersonalityToughnessType>,
    pub flee_when_hull_damaged_percent: Cell<f32>,
    pub flee_when_leader_flees_style: Cell<bool>,
    pub flee_no_weapons_style: Cell<bool>,
    pub allow_player_targeting: Cell<bool>,
    pub scan_chance: Cell<f32>,
    pub force_attack_formation: Cell<bool>,
    pub force_attack_formation_used: Cell<bool>,
}

impl ShipAiPersonalityJobSettings {
    pub const ATTACK_ORDER_CAPACITY: i32 = 13;
    pub const SUBTARGET_CAPACITY: i32 = 8;
    pub const WANTED_CARGO_CAPACITY: i32 = 16;
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            attack_orders: RefCell::new(vec![
                Default::default();
                Self::ATTACK_ORDER_CAPACITY as usize
            ]),
            attack_subtarget_order: RefCell::new(vec![
                Default::default();
                Self::SUBTARGET_CAPACITY as usize
            ]),
            wanted_cargo: RefCell::new(vec![
                Default::default();
                Self::WANTED_CARGO_CAPACITY as usize
            ]),
            ..Default::default()
        });
        value
            .flee_scene_threat_style
            .set(ShipAiPersonalityToughnessType::Hard);
        value.flee_when_leader_flees_style.set(true);
        value.flee_no_weapons_style.set(true);
        value.maximum_leader_target_distance.set(5000.0);
        value.combat_drift_distance.set(10000.0);
        value
            .scene_toughness_threshold
            .set(ShipAiPersonalityToughnessType::Equal);
        value
            .scan_chance
            .set(ShipAiPersonality::SCAN_CHANCE_DEFAULT);
        value.attack_orders.borrow_mut()[0].r#type = AttackTarget::Anything;
        value.attack_orders.borrow_mut()[0].distance = 5000.0;
        value.attack_orders.borrow_mut()[0].weapons = AttackWeapons::all();
        value.attack_orders.borrow_mut()[1].r#type = AttackTarget::End;
        value.attack_subtarget_order.borrow_mut()[0] = AttackSubtarget::Anything;
        value.attack_subtarget_order.borrow_mut()[1] = AttackSubtarget::End;
        value.field_targeting.set(FieldTargeting::Always);
        value.allow_player_targeting.set(true);
        value.loot_preference.set(LootPreference::none());
        value
            .loot_flee_threshold
            .set(ShipAiPersonalityToughnessType::Equal);
        value.wanted_cargo_count.set(0);
        value.force_attack_formation.set(false);
        value.force_attack_formation_used.set(false);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<ShipAiPersonalityJobSettings>) {
        self.range_threshold.set(other.range_threshold.get());
        self.scene_toughness_threshold
            .set(other.scene_toughness_threshold.get());
        self.combat_drift_distance
            .set(other.combat_drift_distance.get());
        let attack_orders = other.attack_orders.borrow().clone();
        self.attack_orders.borrow_mut()[..Self::ATTACK_ORDER_CAPACITY as usize]
            .copy_from_slice(&attack_orders[..Self::ATTACK_ORDER_CAPACITY as usize]);
        let attack_subtarget_order = other.attack_subtarget_order.borrow().clone();
        self.attack_subtarget_order.borrow_mut()[..Self::SUBTARGET_CAPACITY as usize]
            .copy_from_slice(&attack_subtarget_order[..Self::SUBTARGET_CAPACITY as usize]);
        self.wait_for_leader_target
            .set(other.wait_for_leader_target.get());
        self.maximum_leader_target_distance
            .set(other.maximum_leader_target_distance.get());
        self.field_targeting.set(other.field_targeting.get());
        self.loot_preference.set(other.loot_preference.get());
        self.loot_flee_threshold
            .set(other.loot_flee_threshold.get());
        self.wanted_cargo_count.set(other.wanted_cargo_count.get());
        let wanted_cargo = other.wanted_cargo.borrow().clone();
        self.wanted_cargo.borrow_mut()[..Self::WANTED_CARGO_CAPACITY as usize]
            .copy_from_slice(&wanted_cargo[..Self::WANTED_CARGO_CAPACITY as usize]);
        self.flee_scene_threat_style
            .set(other.flee_scene_threat_style.get());
        self.flee_when_hull_damaged_percent
            .set(other.flee_when_hull_damaged_percent.get());
        self.flee_when_leader_flees_style
            .set(other.flee_when_leader_flees_style.get());
        self.flee_no_weapons_style
            .set(other.flee_no_weapons_style.get());
        self.allow_player_targeting
            .set(other.allow_player_targeting.get());
        self.scan_chance.set(other.scan_chance.get());
        self.force_attack_formation
            .set(other.force_attack_formation.get());
        self.force_attack_formation_used
            .set(other.force_attack_formation_used.get());
    }
}

#[derive(Clone, Copy, Default)]
pub struct ShipAiPersonalityJobSettingsAttackOrder {
    pub r#type: AttackTarget,
    pub distance: f32,
    pub weapons: AttackWeapons,
}

#[derive(Default)]
pub struct ShipAiPersonalityMineUse {
    pub this: Weak<Self>,
    pub mine_launch_cone_angle: Cell<f32>,
    pub mine_launch_range: Cell<f32>,
}

impl ShipAiPersonalityMineUse {
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Default::default()
        });
        value.mine_launch_cone_angle.set(FRAC_PI_8);
        value.mine_launch_range.set(400.0);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ICopyFrom<Rc<ShipAiPersonalityMineUse>> for ShipAiPersonalityMineUse {
    fn copy_from(&self, other: &Rc<ShipAiPersonalityMineUse>) {
        self.mine_launch_cone_angle
            .set(other.mine_launch_cone_angle.get());
        self.mine_launch_range.set(other.mine_launch_range.get());
    }
}

#[derive(Default)]
pub struct ShipAiPersonalityMissileReactionSettings {
    pub this: Weak<Self>,
    pub evade_break_missile_reaction_time: Cell<f32>,
    pub evade_slide_missile_reaction_time: Cell<f32>,
    pub evade_afterburn_missile_reaction_time: Cell<f32>,
    pub evade_missile_distance: Cell<f32>,
}

impl ShipAiPersonalityMissileReactionSettings {
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Default::default()
        });
        value.evade_missile_distance.set(250.0);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ICopyFrom<Rc<ShipAiPersonalityMissileReactionSettings>>
    for ShipAiPersonalityMissileReactionSettings
{
    fn copy_from(&self, other: &Rc<ShipAiPersonalityMissileReactionSettings>) {
        self.evade_break_missile_reaction_time
            .set(other.evade_break_missile_reaction_time.get());
        self.evade_slide_missile_reaction_time
            .set(other.evade_slide_missile_reaction_time.get());
        self.evade_afterburn_missile_reaction_time
            .set(other.evade_afterburn_missile_reaction_time.get());
        self.evade_missile_distance
            .set(other.evade_missile_distance.get());
    }
}

#[derive(Default)]
pub struct ShipAiPersonalityMissileUse {
    pub this: Weak<Self>,
    pub missile_launch_range: Cell<f32>,
    pub missile_launch_interval_time: Cell<f32>,
    pub missile_launch_interval_variance_percent: Cell<f32>,
    pub missile_launch_cone_angle: Cell<f32>,
    pub anti_cruise_missile_min_distance: Cell<f32>,
    pub anti_cruise_missile_max_distance: Cell<f32>,
    pub anti_cruise_missile_pre_fire_delay: Cell<f32>,
    pub anti_cruise_missile_interval_time: Cell<f32>,
}

impl ShipAiPersonalityMissileUse {
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Default::default()
        });
        value.missile_launch_interval_time.set(5.0);
        value.missile_launch_interval_variance_percent.set(0.4);
        value.missile_launch_cone_angle.set(FRAC_PI_8);
        value.missile_launch_range.set(-1.0);
        value.anti_cruise_missile_min_distance.set(300.0);
        value.anti_cruise_missile_max_distance.set(2500.0);
        value.anti_cruise_missile_pre_fire_delay.set(2.0);
        value.anti_cruise_missile_interval_time.set(5.0);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ICopyFrom<Rc<ShipAiPersonalityMissileUse>> for ShipAiPersonalityMissileUse {
    fn copy_from(&self, other: &Rc<ShipAiPersonalityMissileUse>) {
        self.missile_launch_range
            .set(other.missile_launch_range.get());
        self.missile_launch_interval_time
            .set(other.missile_launch_interval_time.get());
        self.missile_launch_interval_variance_percent
            .set(other.missile_launch_interval_variance_percent.get());
        self.missile_launch_cone_angle
            .set(other.missile_launch_cone_angle.get());
        self.anti_cruise_missile_min_distance
            .set(other.anti_cruise_missile_min_distance.get());
        self.anti_cruise_missile_max_distance
            .set(other.anti_cruise_missile_max_distance.get());
        self.anti_cruise_missile_pre_fire_delay
            .set(other.anti_cruise_missile_pre_fire_delay.get());
        self.anti_cruise_missile_interval_time
            .set(other.anti_cruise_missile_interval_time.get());
    }
}

#[derive(Default)]
pub struct ShipAiPersonalityRepairUse {
    pub this: Weak<Self>,
    pub use_shield_repair_pre_delay: Cell<f32>,
    pub use_shield_repair_at_damage_percent: Cell<f32>,
    pub use_shield_repair_post_delay: Cell<f32>,
    pub use_hull_repair_pre_delay: Cell<f32>,
    pub use_hull_repair_at_damage_percent: Cell<f32>,
    pub use_hull_repair_post_delay: Cell<f32>,
}

impl ShipAiPersonalityRepairUse {
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Default::default()
        });
        value.use_shield_repair_pre_delay.set(2.0);
        value.use_shield_repair_at_damage_percent.set(0.5);
        value.use_shield_repair_post_delay.set(3.0);
        value.use_hull_repair_pre_delay.set(1.0);
        value.use_hull_repair_post_delay.set(1.0);
        value.use_hull_repair_at_damage_percent.set(0.5);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ICopyFrom<Rc<ShipAiPersonalityRepairUse>> for ShipAiPersonalityRepairUse {
    fn copy_from(&self, other: &Rc<ShipAiPersonalityRepairUse>) {
        self.use_shield_repair_pre_delay
            .set(other.use_shield_repair_pre_delay.get());
        self.use_shield_repair_at_damage_percent
            .set(other.use_shield_repair_at_damage_percent.get());
        self.use_shield_repair_post_delay
            .set(other.use_shield_repair_post_delay.get());
        self.use_hull_repair_pre_delay
            .set(other.use_hull_repair_pre_delay.get());
        self.use_hull_repair_at_damage_percent
            .set(other.use_hull_repair_at_damage_percent.get());
        self.use_hull_repair_post_delay
            .set(other.use_hull_repair_post_delay.get());
    }
}

#[derive(Default)]
pub struct ShipAiPersonalityStrafeUse {
    pub this: Weak<Self>,
    pub strafe_run_away_distance: Cell<f32>,
    pub strafe_attack_throttle: Cell<f32>,
    pub strafe_turn_throttle: Cell<f32>,
}

impl ShipAiPersonalityStrafeUse {
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Default::default()
        });
        value.strafe_run_away_distance.set(300.0);
        value.strafe_attack_throttle.set(1.0);
        value.strafe_turn_throttle.set(1.0);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ICopyFrom<Rc<ShipAiPersonalityStrafeUse>> for ShipAiPersonalityStrafeUse {
    fn copy_from(&self, other: &Rc<ShipAiPersonalityStrafeUse>) {
        self.strafe_run_away_distance
            .set(other.strafe_run_away_distance.get());
        self.strafe_attack_throttle
            .set(other.strafe_attack_throttle.get());
        self.strafe_turn_throttle
            .set(other.strafe_turn_throttle.get());
    }
}

#[derive(Default)]
pub struct ShipAiPersonalityTrailUse {
    pub this: Weak<Self>,
    pub trail_lock_cone_angle: Cell<f32>,
    pub trail_break_time: Cell<f32>,
    pub trail_min_no_lock_time: Cell<f32>,
    pub trail_break_roll_throttle: Cell<f32>,
    pub trail_break_afterburner: Cell<bool>,
    pub trail_max_turn_throttle: Cell<f32>,
    pub trail_distance: Cell<f32>,
}

impl ShipAiPersonalityTrailUse {
    pub fn new() -> Rc<Self> {
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Default::default()
        });
        value.trail_lock_cone_angle.set(FRAC_PI_6);
        value.trail_break_time.set(2.5);
        value.trail_min_no_lock_time.set(4.0);
        value.trail_max_turn_throttle.set(1.0);
        value.trail_distance.set(150.0);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ICopyFrom<Rc<ShipAiPersonalityTrailUse>> for ShipAiPersonalityTrailUse {
    fn copy_from(&self, other: &Rc<ShipAiPersonalityTrailUse>) {
        self.trail_lock_cone_angle
            .set(other.trail_lock_cone_angle.get());
        self.trail_break_time.set(other.trail_break_time.get());
        self.trail_min_no_lock_time
            .set(other.trail_min_no_lock_time.get());
        self.trail_break_roll_throttle
            .set(other.trail_break_roll_throttle.get());
        self.trail_break_afterburner
            .set(other.trail_break_afterburner.get());
        self.trail_max_turn_throttle
            .set(other.trail_max_turn_throttle.get());
        self.trail_distance.set(other.trail_distance.get());
    }
}
