use crate::common::BaseWatcher;
use crate::common::BehaviorEvent;
use crate::common::BehaviorStateGraph;
use crate::common::DirectiveInfo;
use crate::common::DirectiveInfoKind;
use crate::common::DockCancelReason;
use crate::common::EquippedObject;
use crate::common::EquippedObjectBase;
use crate::common::EvaluateResult;
use crate::common::GameMode;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::Ship;
use crate::common::SpaceObject;
use crate::common::SpaceObjectDatabase;
use crate::common::StrafeDirection;
use crate::common::ThrottleType;
use crate::common::Watcher;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::BehaviorType;
use crate::common::ai::BehaviorTypes;
use crate::common::ai::CombatState;
use crate::common::ai::DamageEvent;
use crate::common::ai::DockBehavior;
use crate::common::ai::DockingPortKind;
use crate::common::ai::DyingEvent;
use crate::common::ai::FleeDestinationType;
use crate::common::ai::FollowerEventType;
use crate::common::ai::FollowerOrder;
use crate::common::ai::Formation;
use crate::common::ai::FormationEvent;
use crate::common::ai::GotoBehavior;
use crate::common::ai::GotoBehaviorBase;
use crate::common::ai::ManeuverEvent;
use crate::common::ai::MissileEvent;
use crate::common::ai::NpcCreationType;
use crate::common::ai::ObjectGoneEvent;
use crate::common::ai::PathfindManager;
use crate::common::ai::PilotState;
use crate::common::ai::Surroundings;
use crate::common::ai::TradelaneEvent;
use crate::common::ai::TurnHelper;
use crate::game_random::GameRandom;
use crate::server::ShipAiDirectivePriority;
use crate::server::ShipAiIContentCallback;
use crate::server::ShipAiIContentCallbackFleeReason;
use crate::server::ShipAiIContentCallbackLeadProgressType;
use crate::server::ShipAiIContentCallbackTetherStatusType;
use crate::server::ShipAiIDirectiveCallback;
use crate::server::ShipAiOperation;
use crate::server::ShipAiOperationResult;
use crate::server::ShipAiPersonality;
use crate::server::ShipAiScanResponse;
use crate::server::StateGraphs;
use indexmap::IndexSet;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_platform::Log;
use std::any::Any;
use std::cell::Cell;
use std::cell::OnceCell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

pub struct BehaviorManager {
    pub this: Weak<Self>,
    pub state_graph: RefCell<Option<Rc<BehaviorStateGraph>>>,
    pub pilot: Rc<PilotState>,
    pub pathfind_manager: Rc<PathfindManager>,
    pub candidates: RefCell<Vec<BehaviorManagerCandidate>>,
    pub disabled_maneuvers: RefCell<IndexSet<BehaviorType>>,
    pub maneuvers_locked: Cell<bool>,
    pub current_behavior: Cell<BehaviorType>,
    pub directive: Rc<DirectiveInfo>,
    pub time_since_evaluation: Cell<f32>,
    pub time_since_update: Cell<f32>,
    pub update_now: Cell<bool>,
    pub time_since_target_choice: Cell<f32>,
    pub time_since_scan: Cell<f32>,
    pub target_period: f32,
    pub target_in_sights: Cell<ObjectId>,
    pub database: RefCell<Option<Rc<dyn SpaceObjectDatabase>>>,
    pub owner: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub scanning: Cell<bool>,
    pub level_camera: Cell<bool>,
    pub directive_callbacks: RefCell<Vec<Option<Rc<dyn ShipAiIDirectiveCallback>>>>,
    pub content_callback: RefCell<Option<Rc<dyn ShipAiIContentCallback>>>,
    pub creation_type: Cell<NpcCreationType>,
    pub result_behavior: Cell<BehaviorType>,
    pub default_behavior: BehaviorType,
    pub direction: Cell<Vector>,
    pub ship_up: Cell<Vector>,
    pub camera_up: Cell<Vector>,
    pub user_turning_input: Cell<bool>,
    pub camera_mode: Cell<BehaviorManagerCameraView>,
    pub events: RefCell<Vec<Rc<BehaviorManagerFollowerEvent>>>,
    pub turn_sensitivity: Cell<f32>,
    pub port: Cell<BehaviorManagerDockingPort>,
    pub stopped: Cell<bool>,
    behaviors: OnceCell<Vec<Rc<dyn Behavior>>>,
    pub targeting: Cell<bool>,
}

impl BehaviorManager {
    pub const LEVEL_MARGIN: f32 = 0.1;
    pub const EVALUATE_INTERVAL: f32 = 3.0;
    pub const UPDATE_INTERVAL: f32 = 0.2;
    pub const TARGET_INTERVAL: f32 = 1.0;
    pub const SCANNER_INTERVAL: f32 = 2.0;
    pub const SIGHTS_RANGE: f32 = 600.0;
    pub const DIRECTIVE_CALLBACK_COUNT: i32 = 5;
    pub fn new(ship: &Rc<dyn SpaceObject>) -> Rc<Self> {
        let directive = DirectiveInfo::new();
        let manager = Rc::new_cyclic(|this: &Weak<Self>| {
            let owner = Watcher::new(None);
            owner.copy_from(Some(ship));
            let pathfind_manager = PathfindManager::new(this.clone(), ship);
            let pilot = PilotState::new(ship, this.clone());
            Self {
                this: this.clone(),
                state_graph: RefCell::new(None),
                pilot,
                pathfind_manager,
                candidates: RefCell::new(vec![
                    BehaviorManagerCandidate::default();
                    BehaviorTypes::COUNT as usize
                ]),
                disabled_maneuvers: RefCell::new(IndexSet::new()),
                maneuvers_locked: Cell::new(false),
                current_behavior: Cell::new(BehaviorType::None),
                directive,
                time_since_evaluation: Cell::new(0.0),
                time_since_update: Cell::new(0.0),
                update_now: Cell::new(false),
                time_since_target_choice: Cell::new(0.0),
                time_since_scan: Cell::new(0.0),
                target_period: Self::TARGET_INTERVAL,
                target_in_sights: Cell::new(ObjectId::none()),
                database: RefCell::new(None),
                owner,
                scanning: Cell::new(true),
                level_camera: Cell::new(false),
                directive_callbacks: RefCell::new(vec![
                    None;
                    Self::DIRECTIVE_CALLBACK_COUNT as usize
                ]),
                content_callback: RefCell::new(None),
                creation_type: Cell::new(NpcCreationType::default()),
                result_behavior: Cell::new(BehaviorType::None),
                default_behavior: if ship.is_player() {
                    BehaviorType::FreeFlight
                } else {
                    BehaviorType::Idle
                },
                direction: Cell::new(Vector::default()),
                ship_up: Cell::new(Vector::default()),
                camera_up: Cell::new(Vector::default()),
                user_turning_input: Cell::new(false),
                camera_mode: Cell::new(BehaviorManagerCameraView::FirstPerson),
                events: RefCell::new(Vec::new()),
                turn_sensitivity: Cell::new(0.0),
                port: Cell::new(BehaviorManagerDockingPort::new()),
                stopped: Cell::new(false),
                behaviors: OnceCell::new(),
                targeting: Cell::new(true),
            }
        });
        let state = manager.pilot.clone();
        state.initialize();
        let mut behaviors: Vec<Rc<dyn Behavior>> =
            Vec::with_capacity(BehaviorTypes::COUNT as usize);
        for behavior_index in 0..BehaviorTypes::COUNT {
            behaviors.push(BehaviorTypes::create_behavior(
                BehaviorType(behavior_index),
                ship,
                &manager,
                &state,
            ));
        }
        if manager.behaviors.set(behaviors).is_err() {
            panic!("The behaviors are already created.");
        }
        manager.current_behavior.set(BehaviorType::Null);
        manager
            .time_since_evaluation
            .set(Self::random_phase(Self::EVALUATE_INTERVAL));
        manager
            .time_since_update
            .set(Self::random_phase(Self::UPDATE_INTERVAL));
        manager
            .time_since_target_choice
            .set(Self::random_phase(1.0));
        manager
            .time_since_scan
            .set(Self::random_phase(Self::SCANNER_INTERVAL));
        manager.level_camera.set(true);
        manager.direction.set(Vector::new(0.0, 0.0, 0.0));
        manager.ship_up.set(Vector::new(0.0, 1.0, 0.0));
        manager.camera_up.set(Vector::new(0.0, 1.0, 0.0));
        manager.user_turning_input.set(false);
        manager.maneuvers_locked.set(false);
        manager.target_in_sights.set(ObjectId::none());
        manager.turn_sensitivity.set(0.75);
        manager.creation_type.set(NpcCreationType::Other);
        manager
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn targeting(&self) -> bool {
        self.targeting.get()
    }
    pub fn set_targeting(&self, value: bool) {
        self.targeting.set(value);
    }
    pub fn required_owner(&self) -> Rc<dyn SpaceObject> {
        self.owner
            .get()
            .expect("The behavior manager's ship is gone.")
    }
    pub fn required_database(&self) -> Rc<dyn SpaceObjectDatabase> {
        self.database
            .borrow()
            .clone()
            .expect("The behavior manager has no object database.")
    }
    fn behaviors(&self) -> &[Rc<dyn Behavior>] {
        self.behaviors
            .get()
            .expect("The behaviors are not created yet.")
    }
    pub fn get(&self, r#type: BehaviorType) -> Rc<dyn Behavior> {
        self.behaviors()[r#type.0 as usize].clone()
    }
    pub fn dock(&self) -> Rc<DockBehavior> {
        (self.get(BehaviorType::Dock) as Rc<dyn Any>)
            .downcast::<DockBehavior>()
            .unwrap_or_else(|_| panic!("Unable to cast the behavior to DockBehavior."))
    }
    pub fn goto(&self) -> Rc<dyn GotoBehavior> {
        (self.get(BehaviorType::Goto) as Rc<dyn Any>)
            .downcast::<GotoBehaviorBase>()
            .unwrap_or_else(|_| panic!("Unable to cast the behavior to GotoBehavior."))
    }
    pub fn destruct(&self) {
        self.current_behavior.set(BehaviorType::None);
        self.pathfind_manager.delete();
        self.pilot.delete();
        for behavior in self.behaviors() {
            behavior.delete();
        }

        let events = self.events.borrow().clone();
        for follower_event in &events {
            follower_event.delete();
        }
        self.owner.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn connect(&self, objects: Option<Rc<dyn SpaceObjectDatabase>>) {
        *self.database.borrow_mut() = objects.clone();
        if objects.is_some() && self.pilot.ship.get().is_some() {
            self.pilot.surroundings.invalidate();
        }
        self.pathfind_manager.connect(objects.as_ref());
    }
    pub fn set_state_graph(&self, id: i32, reset: bool) {
        let mut id = id;
        if let Some(state_graph) = self.state_graph.borrow().as_ref()
            && state_graph.id.get() == id
            && !reset
        {
            return;
        }
        if self.required_owner().is_player() {
            id = 0;
            self.targeting.set(false);
        }
        let mut r#type = ObjectType::None;
        self.required_owner().query_object_type(&mut r#type);
        if r#type.is_solar() {
            self.targeting.set(false);
        }
        let graph = StateGraphs::find_state_graph(id);
        let same = match (graph.as_ref(), self.state_graph.borrow().as_ref()) {
            (Some(graph), Some(current)) => Rc::ptr_eq(graph, current),
            (None, None) => true,
            _ => false,
        };
        if same {
            return;
        }
        *self.state_graph.borrow_mut() = graph.clone();
        if graph.is_none() {
            Log::warning("BehaviorManager: state graph not found in database!");
            return;
        }
        let no_directive = DirectiveInfo::new();
        no_directive.kind.set(DirectiveInfoKind::None);
        self.set_current_directive(&no_directive, None);
    }
    pub fn set_behavior_result(&self, behavior: BehaviorType) {
        self.result_behavior.set(behavior);
    }
    pub fn pace_event(
        &self,
        ship_id: ObjectId,
        object_id: ObjectId,
        tether_status: ShipAiIContentCallbackTetherStatusType,
        position: Vector,
    ) {
        let content_callback = self.content_callback.borrow().clone();
        if self.pilot.targets.mode.get() != CombatState::Attacking
            && (self.current_behavior.get() == BehaviorType::Goto
                || self.current_behavior.get() == BehaviorType::Dock)
            && let Some(content_callback) = content_callback
        {
            content_callback.tether_object_event(ship_id, object_id, tether_status, position);
        }
    }
    pub fn lead_object_event(
        &self,
        object_id: ObjectId,
        progress: ShipAiIContentCallbackLeadProgressType,
        distance: f32,
        position: Vector,
    ) {
        let content_callback = self.content_callback.borrow().clone();
        if self.pilot.targets.mode.get() != CombatState::Attacking
            && self.current_behavior.get() == BehaviorType::Guide
            && let Some(content_callback) = content_callback
        {
            content_callback.lead_object_event(object_id, progress, distance, position);
        }
    }
    pub fn request_flee_destination(
        &self,
        reason: ShipAiIContentCallbackFleeReason,
        r#type: &mut FleeDestinationType,
        position: &mut Vector,
        object_id: &mut ObjectId,
        range: &mut f32,
    ) -> bool {
        let content_callback = self.content_callback.borrow().clone();
        if let Some(content_callback) = content_callback {
            return content_callback
                .request_flee_destination(reason, r#type, position, object_id, range);
        }
        false
    }
    pub fn get_scan_response(&self) -> ShipAiScanResponse {
        self.pilot.targets.get_scan_response()
    }
    pub fn check_directive_result(&self) {
        let result_behavior = self.result_behavior.get();
        if result_behavior != BehaviorType::None
            && (result_behavior == self.current_behavior.get()
                || result_behavior == BehaviorType::Launch)
        {
            self.directive.kind.set(DirectiveInfoKind::None);
            self.set_behavior(self.default_behavior, true, None);
            for callback_index in 0..Self::DIRECTIVE_CALLBACK_COUNT as usize {
                let callback = self.directive_callbacks.borrow()[callback_index].clone();
                if let Some(callback) = callback {
                    callback.directive_event();
                }
            }
        }
        self.result_behavior.set(BehaviorType::None);
    }
    pub fn update(&self, delta_time: f32) {
        if self.stopped.get() || self.owner.get().is_none() {
            return;
        }

        let scan_list_lock = BehaviorManagerScanListLock::new(self.pilot.surroundings.clone());
        self.update_locked(delta_time);
        scan_list_lock.dispose();
    }
    fn update_locked(&self, delta_time: f32) {
        self.update_events(delta_time);
        if self.state_graph.borrow().is_none() {
            return;
        }

        self.time_since_scan
            .set(self.time_since_scan.get() + delta_time);
        if self.time_since_scan.get() >= Self::SCANNER_INTERVAL {
            self.time_since_scan
                .set(self.time_since_scan.get() % Self::SCANNER_INTERVAL);
            self.pilot.surroundings.invalidate();
        }
        self.pilot.update(delta_time);
        self.pilot.formation.update_leader();
        let player = self.pilot.own_ship.is_player();

        if self.targeting.get() {
            self.time_since_target_choice
                .set(self.time_since_target_choice.get() + delta_time);
            if self.time_since_target_choice.get() > self.target_period {
                self.time_since_target_choice
                    .set(self.time_since_target_choice.get() % self.target_period);
                self.pilot.targets.choose_target();
            }
            let target = self.pilot.targets.get_target();
            if let Some(target) = target {
                self.pilot.weapons.update_weapons(Some(&target));
                let content_callback = self.content_callback.borrow().clone();
                if content_callback.is_some()
                    && !self.pilot.own_ship.is_player()
                    && TurnHelper::is_facing(&self.pilot.own_ship, Some(&target), -0.7)
                    && TurnHelper::is_reachable(&self.pilot.own_ship, &target, Self::SIGHTS_RANGE)
                {
                    if self.target_in_sights.get() != target.get_id() {
                        self.target_in_sights.set(target.get_id());
                        if let Some(content_callback) = content_callback {
                            content_callback.ship_in_sights_event(self.target_in_sights.get());
                        }
                    }
                } else {
                    self.target_in_sights.set(ObjectId::none());
                }
            }
        }
        if !player {
            self.pilot.weapons.update_turrets(delta_time);
            self.pilot.weapons.fire_turrets();
        }
        self.pathfind_manager.update(delta_time);
        if self.required_owner().is_player() && self.direction.get().magnitude_squared() != 0.0 {
            self.update_current_behavior_direction(self.direction.get());
        }

        let content_callback = self.content_callback.borrow().clone();
        if let Some(content_callback) = content_callback {
            let scanning = self.pilot.targets.mode.get() == CombatState::NoTarget
                && self.current_behavior.get() == BehaviorType::Goto
                && !(self.directive.kind.get() != DirectiveInfoKind::None
                    && self.directive.fire_weapons.get() != ShipAiDirectivePriority::MayFight);
            if scanning != self.scanning.get() {
                self.scanning.set(scanning);
                content_callback.scan_state_change(scanning);
            }
        }

        let mut choose = false;
        let mut evaluate = false;
        self.time_since_evaluation
            .set(self.time_since_evaluation.get() + delta_time);
        self.time_since_update
            .set(self.time_since_update.get() + delta_time);
        if self.time_since_evaluation.get() >= Self::EVALUATE_INTERVAL {
            self.time_since_evaluation
                .set(self.time_since_evaluation.get() % Self::EVALUATE_INTERVAL);
            choose = true;
            evaluate = true;
        }
        let directed = self.directive.kind.get() != DirectiveInfoKind::None
            && self.directive.fire_weapons.get() == ShipAiDirectivePriority::HoldFire;
        let idle = self.current_behavior.get() == BehaviorType::Idle;
        if idle {
            self.time_since_evaluation.set(0.0);
            choose = true;
            evaluate = true;
        }
        if self.current_behavior.get() == BehaviorType::None {
            return;
        }

        let mut behavior = self.get(self.current_behavior.get());
        if evaluate {
            let status = behavior.evaluate();
            if !idle && directed {
                choose = false;
            }
            if status == EvaluateResult::Done {
                self.set_behavior_result(self.current_behavior.get());
                self.check_directive_result();
                return;
            }
        }

        let result = behavior.behavior_base().result.get();
        if result == BehaviorStatus::Finished || result == BehaviorStatus::Failed {
            choose = true;
        }
        if result == BehaviorStatus::Committed {
            choose = false;
        }
        if !directed {
            if self.pilot.surroundings.engine_kill_face_active()
                && self.current_behavior.get() != BehaviorType::Face
            {
                choose = true;
            }
            if self.pilot.surroundings.is_missile_near()
                && self.current_behavior.get() != BehaviorType::Evade
            {
                choose = true;
            }
        }

        if self.required_owner().is_player() {
            if result == BehaviorStatus::Finished || result == BehaviorStatus::Failed {
                self.set_behavior(self.default_behavior, true, None);
            }
            self.update_port(|port| port.reset());
            choose = false;
            if self.current_behavior.get() != BehaviorType::None
                && self.current_behavior.get() != BehaviorType::FreeFlight
            {
                let current = self.get(self.current_behavior.get());
                let steerable = current.allow_steering();
                self.update_port(|port| port.steerable = steerable);
                if result == BehaviorStatus::Committed || self.maneuvers_locked.get() {
                    self.update_port(|port| port.valid = true);
                }
                self.update_port(|port| port.kind = DockingPortKind::None);
                let mut dock_target: Option<Rc<dyn SpaceObject>> = None;
                let mut follower = false;
                if self.current_behavior.get() == BehaviorType::Dock {
                    dock_target = current.get_dock_target();
                } else if self.current_behavior.get() == BehaviorType::Formation {
                    follower = true;
                    let leader = self.pilot.formation.get_formation_leader();
                    if let Some(leader) = leader {
                        if GameMode::is_single_player() {
                            let ship =
                                Ship::cast_game_object_2(leader.get_common_object().as_ref());
                            if let Some(ship) = ship {
                                let leader_manager = ship.get_behavior_interface();
                                if let Some(leader_manager) = leader_manager
                                    && leader_manager.current_behavior.get() == BehaviorType::Dock
                                {
                                    dock_target = leader_manager.dock().get_dock_target();
                                }
                            }
                        } else if leader.get_behavior_id() == BehaviorType::Dock {
                            leader.get_target(&mut dock_target);
                        }
                    }
                }
                if let Some(dock_target) = dock_target {
                    let mut r#type = ObjectType::None;
                    dock_target.query_object_type(&mut r#type);
                    if !follower
                        || (dock_target.get_position() - self.required_owner().get_position())
                            .magnitude_squared()
                            < 1000000.0
                    {
                        let kind = if r#type == ObjectType::TradelaneRing {
                            DockingPortKind::TradeLaneRing
                        } else {
                            DockingPortKind::Dock
                        };
                        self.update_port(|port| port.kind = kind);
                    }
                }
            }
        }

        if self.maneuvers_locked.get() {
            choose = false;
        } else if choose {
            let mut count = 0usize;
            let mut forced = false;
            for behavior_index in 0..BehaviorTypes::COUNT {
                let state_graph = self
                    .state_graph
                    .borrow()
                    .clone()
                    .expect("The behavior manager has no state graph.");
                let mut weight = state_graph.weights.borrow()
                    [self.current_behavior.get().0 as usize][behavior_index as usize];
                if self.directive.kind.get() == DirectiveInfoKind::Behavior
                    && self.directive.behavior.get() == BehaviorType(behavior_index)
                {
                    weight = 0.001;
                }
                if weight == 0.0 {
                    continue;
                }
                match self.behaviors()[behavior_index as usize].evaluate() {
                    EvaluateResult::Required => {
                        weight = 1.0;
                    }
                    EvaluateResult::Refused
                    | EvaluateResult::Unavailable
                    | EvaluateResult::Done => {
                        weight = 0.0;
                    }
                    _ => {}
                }
                if weight > 0.0 {
                    {
                        let mut candidates = self.candidates.borrow_mut();
                        candidates[count].weight = weight;
                        candidates[count].behavior = BehaviorType(behavior_index);
                    }
                    if weight == 1.0 {
                        forced = true;
                    }
                    count += 1;
                }
            }

            if count == 0 {
                if self.directive.kind.get() == DirectiveInfoKind::Behavior {
                    self.set_behavior_result(self.directive.behavior.get());
                    self.directive.kind.set(DirectiveInfoKind::None);
                }
                if self.current_behavior.get() != self.default_behavior {
                    self.set_behavior(self.default_behavior, false, None);
                }
            } else {
                let mut choice = BehaviorType::None;
                if !forced {
                    let mut candidates = self.candidates.borrow_mut();
                    let mut total = 0.0f32;
                    for candidate in candidates.iter_mut().take(count) {
                        let candidate_weight = candidate.weight;
                        candidate.weight += total;
                        total += candidate_weight;
                    }
                    let pick = GameRandom::next_single() * (total - 0.00001) + 0.00001;
                    let mut picked_index = 0usize;
                    while picked_index < count - 1
                        && candidates[picked_index]
                            .weight
                            .partial_cmp(&pick)
                            .is_none_or(Ordering::is_le)
                    {
                        picked_index += 1;
                    }
                    choice = candidates[picked_index].behavior;
                } else {
                    let candidates = self.candidates.borrow();
                    for candidate in candidates.iter().take(count) {
                        if candidate.weight == 1.0 {
                            choice = candidate.behavior;
                        }
                    }
                }
                self.set_behavior(choice, false, None);
            }
        }

        behavior = self.get(self.current_behavior.get());
        if self.time_since_update.get() >= Self::UPDATE_INTERVAL || self.update_now.get() || choose
        {
            behavior
                .behavior_base()
                .delta_time
                .set(self.time_since_update.get());
            behavior.update();
            self.time_since_update.set(0.0);
            self.update_now.set(false);
        }
        behavior.frame_update();
        self.check_directive_result();
    }
    fn update_port(&self, change: impl FnOnce(&mut BehaviorManagerDockingPort)) {
        let mut port = self.port.get();
        change(&mut port);
        self.port.set(port);
    }
    pub fn set_behavior(
        &self,
        behavior: BehaviorType,
        force: bool,
        operation: Option<&Rc<dyn ShipAiOperation>>,
    ) -> bool {
        let mut next_behavior = behavior;
        if self.pilot.own_ship.is_player() {
            if self.disabled_maneuvers.borrow().contains(&behavior) || self.maneuvers_locked.get() {
                return false;
            }

            if behavior == BehaviorType::Idle {
                next_behavior = self.default_behavior;
                let thrust = self.pilot.thrust();
                thrust.set_throttle(0.0, ThrottleType::Cruise);
                thrust.set_throttle(0.0, ThrottleType::Engine);
                thrust.set_axis_throttle(Vector::new(0.0, 0.0, 0.0));
                thrust.set_nudge_vector(Vector::new(0.0, 0.0, 0.0));
                thrust.set_strafe_direction(StrafeDirection::None);
                thrust.engage_afterburner(false);
            }
        }
        if self.current_behavior.get() == next_behavior && !force {
            return true;
        }

        let old = if self.current_behavior.get() != BehaviorType::None {
            Some(self.get(self.current_behavior.get()))
        } else {
            None
        };
        let next = if next_behavior != BehaviorType::None {
            Some(self.get(next_behavior))
        } else {
            None
        };
        let mut result = true;
        if let Some(old) = old {
            old.deactivate();
        }
        if let Some(next) = next {
            if let Some(operation) = operation {
                result = next.set_directive(operation);
            }
            next.activate();
        }
        self.current_behavior.set(next_behavior);
        let equipped_object = EquippedObjectBase::cast_game_object(
            self.required_owner().get_common_object().as_ref(),
        );
        if let Some(equipped_object) = equipped_object {
            equipped_object
                .equipped_object_base()
                .own_behavior
                .set(next_behavior);
        }
        result
    }
    pub fn level_ship_up(&self, force: bool) {
        if !self.level_camera.get() {
            return;
        }
        let orientation = self.required_owner().get_orientation();
        if force
            && Vector::dot(orientation.get_k(), Vector::new(0.0, 1.0, 0.0)).abs()
                < TurnHelper::LEVEL_COSINE
        {
            self.level_camera.set(false);
            if self.pilot.thrust().get_level_status() {
                self.ship_up.set(Vector::new(0.0, 1.0, 0.0));
            }
            self.level_camera.set(true);
        }
    }
    pub fn update_current_behavior_direction(&self, direction: Vector) {
        let mut turn_input = direction;
        turn_input.x = turn_input.x.clamp(-1.0, 1.0);
        turn_input.y = turn_input.y.clamp(-1.0, 1.0);
        let no_input = turn_input.magnitude_squared() == 0.0;
        self.user_turning_input.set(!no_input);

        if self.current_behavior.get() != BehaviorType::None {
            let behavior = self.get(self.current_behavior.get());
            self.update_now.set(true);
            if self.camera_mode.get() == BehaviorManagerCameraView::ThirdPerson
                && self.level_camera.get()
            {
                let orientation = self.required_owner().get_orientation();
                let mut level = Matrix3::identity();
                self.level_ship_up(no_input);
                if !no_input {
                    self.ship_up.set(self.camera_up.get());
                }
                let up_direction = self.ship_up.get();
                if TurnHelper::try_build_level_orientation(
                    -orientation.get_k(),
                    &mut level,
                    TurnHelper::LEVEL_COSINE + Self::LEVEL_MARGIN,
                    Some(up_direction),
                ) {
                    let mut right = Matrix3::transpose_multiply(orientation, level.get_i());
                    let mut top = Matrix3::transpose_multiply(orientation, level.get_j());
                    right.x *= turn_input.x;
                    right.y *= -turn_input.x;
                    top.x *= -turn_input.y;
                    top.y *= turn_input.y;
                    let mut turn = right + top;
                    turn.z = turn_input.z;
                    behavior.update_direction(turn);
                } else {
                    behavior.update_direction(Vector::new(0.0, 0.0, 0.0));
                }
            } else {
                behavior.update_direction(turn_input);
            }
        }
        self.direction.set(turn_input);
    }
    pub fn reset_current_behavior_direction(&self) {
        self.update_now.set(true);
        if self.current_behavior.get() != BehaviorType::None {
            self.get(self.current_behavior.get())
                .update_direction(Vector::new(0.0, 0.0, 0.0));
        }
        self.direction.set(Vector::default());
    }
    pub fn update_current_behavior_throttle(&self, throttle: f32) {
        if self.current_behavior.get() != BehaviorType::None {
            self.update_now.set(true);
            self.get(self.current_behavior.get())
                .update_throttle(throttle);
        }
    }
    pub fn update_current_behavior_engage_engine(&self, engage: bool) {
        if self.current_behavior.get() != BehaviorType::None {
            self.get(self.current_behavior.get())
                .update_engage_engine(engage);
        }
    }
    pub fn update_current_behavior_cruise(&self, cruise: bool) {
        if self.current_behavior.get() != BehaviorType::None {
            if self.pathfind_manager.is_clear() {
                self.update_now.set(true);
                self.get(self.current_behavior.get()).update_cruise(cruise);
            } else {
                self.required_owner()
                    .request_dock_cancel(DockCancelReason::CruiseBlocked);
            }
        }
    }
    pub fn update_current_behavior_afterburner(&self, engage: bool) {
        if self.current_behavior.get() != BehaviorType::None {
            self.update_now.set(true);
            self.get(self.current_behavior.get())
                .update_afterburner(engage);
        }
    }
    pub fn update_current_behavior_slide_strafe_burst(&self, direction: StrafeDirection) {
        if self.current_behavior.get() != BehaviorType::None {
            self.update_now.set(true);
            self.get(self.current_behavior.get())
                .update_slide_strafe_burst(direction);
        }
    }
    pub fn update_current_behavior_brake_reverse(&self, brake: bool) {
        if self.current_behavior.get() != BehaviorType::None {
            self.update_now.set(true);
            self.get(self.current_behavior.get())
                .update_brake_reverse(brake);
        }
    }
    pub fn update_current_behavior_auto_level(&self, auto_level: bool) {
        self.pilot.thrust().set_auto_level(auto_level);
        self.update_current_behavior_direction(Vector::new(0.0, 0.0, 0.0));
    }
    pub fn update_current_behavior_auto_avoidance(&self, auto_avoidance: bool) {
        self.pilot.thrust().set_auto_avoidance(auto_avoidance);
    }
    pub fn update_level_camera(&self, level: bool) {
        self.level_camera.set(level);
    }
    pub fn set_current_directive(
        &self,
        new_directive: &Rc<DirectiveInfo>,
        operation: Option<&Rc<dyn ShipAiOperation>>,
    ) -> bool {
        let mut result = true;
        self.directive.copy_from(new_directive);
        if new_directive.kind.get() == DirectiveInfoKind::None {
            self.directive.behavior.set(BehaviorType::Null);
            if self.current_behavior.get() != BehaviorType::None {
                self.get(self.current_behavior.get()).clear_directed();
            }
            self.set_behavior(self.default_behavior, false, None);
            self.pilot.formation.set_follow_leader(None);
            return result;
        }
        if self.directive.fire_weapons.get() == ShipAiDirectivePriority::MayFight
            && new_directive.kind.get() == DirectiveInfoKind::Behavior
        {
            self.set_behavior(new_directive.behavior.get(), false, operation);
            return result;
        }
        for behavior in self.behaviors() {
            behavior.clear_directed();
        }
        if new_directive.kind.get() == DirectiveInfoKind::Behavior {
            result = self.set_behavior(self.directive.behavior.get(), true, operation);
        } else {
            self.set_behavior(self.default_behavior, false, None);
        }
        result
    }
    pub fn get_current_directive(&self) -> Rc<DirectiveInfo> {
        self.directive.clone()
    }
    pub fn set_directive_priority(
        &self,
        priority: ShipAiDirectivePriority,
    ) -> ShipAiOperationResult {
        if self.directive.kind.get() != DirectiveInfoKind::None {
            self.directive.fire_weapons.set(priority);
            return ShipAiOperationResult::Accepted;
        }
        ShipAiOperationResult::NoDirective
    }
    pub fn set_directive_callback(&self, callback: Option<&Rc<dyn ShipAiIDirectiveCallback>>) {
        let mut callbacks = self.directive_callbacks.borrow_mut();
        for slot in callbacks
            .iter_mut()
            .take(Self::DIRECTIVE_CALLBACK_COUNT as usize)
        {
            if slot.is_none() || same_callback(slot.as_ref(), callback) {
                *slot = callback.cloned();
                return;
            }
        }
    }
    pub fn set_content_callback(&self, callback: Option<Rc<dyn ShipAiIContentCallback>>) {
        *self.content_callback.borrow_mut() = callback.clone();
        if let Some(callback) = callback {
            self.creation_type.set(callback.get_creation_type());
        }
    }
    pub fn remove_directive_callback(&self, callback: Option<&Rc<dyn ShipAiIDirectiveCallback>>) {
        let mut callbacks = self.directive_callbacks.borrow_mut();
        for slot in callbacks
            .iter_mut()
            .take(Self::DIRECTIVE_CALLBACK_COUNT as usize)
        {
            if same_callback(slot.as_ref(), callback) {
                *slot = None;
            }
        }
    }
    pub fn external_player_evaluate(&self, behavior: BehaviorType) -> EvaluateResult {
        if (!self.maneuvers_locked.get() || behavior == self.current_behavior.get())
            && !self.disabled_maneuvers.borrow().contains(&behavior)
        {
            return self.get(behavior).evaluate_for_player();
        }
        EvaluateResult::Refused
    }
    pub fn receive(&self, message: &Rc<dyn BehaviorEvent>) {
        if self.current_behavior.get() == BehaviorType::None {
            return;
        }

        let any = message.clone() as Rc<dyn Any>;
        if let Ok(gone) = any.clone().downcast::<ObjectGoneEvent>() {
            self.pilot.weapons.clear_gun_targets();
            let ship = Ship::cast_game_object_2(self.required_owner().get_common_object().as_ref());
            if let Some(ship) = ship {
                let mut id = gone.ship.get();
                ship.leaving_system_update(&mut id);
            }
            if gone.ship.get() == self.pilot.own_ship.get_id() {
                self.pilot.formation.leader_gone.set(false);
            }
            self.pilot.object_destroyed(gone.ship.get());
            for behavior in self.behaviors() {
                behavior.object_destroyed(gone.ship.get());
            }
            if gone.gate_type.get().is_gate() {
                let mut leader: Option<Rc<dyn SpaceObject>> = None;
                self.required_owner().get_formation_leader(&mut leader);
                if let Some(leader) = leader
                    && leader.get_id() == gone.ship.get()
                    && leader.get_id() != self.required_owner().get_id()
                {
                    self.pilot
                        .formation
                        .leader_gone
                        .set(gone.gate.get() != ObjectId::none());
                }
                self.get(self.current_behavior.get()).notify(message);
            }
            let gate_type = gone.gate_type.get();
            if (gate_type == ObjectType::JumpGate || gate_type == ObjectType::JumpHole)
                && self.pilot.own_ship.is_player()
                && self.current_behavior.get() == BehaviorType::Formation
                && gone.ship.get() == self.pilot.own_ship.get_id()
            {
                self.set_behavior(self.default_behavior, true, None);
            }
        } else if let Ok(maneuver) = any.clone().downcast::<ManeuverEvent>() {
            if self.directive.kind.get() == DirectiveInfoKind::Maneuver
                && maneuver.maneuver == self.directive.behavior.get()
            {
                let behavior = self.directive.behavior.get();
                self.directive.kind.set(DirectiveInfoKind::None);
                self.directive.behavior.set(BehaviorType::None);
                self.set_behavior_result(behavior);
            }
        } else if let Ok(lane_event) = any.clone().downcast::<TradelaneEvent>() {
            let leader = self.pilot.formation.get_formation_leader();
            if let Some(leader) = leader
                && leader.get_id() == lane_event.ship.get()
            {
                self.pilot.formation.set_formation_info(
                    lane_event.enter.get(),
                    lane_event.entry_ring.get(),
                    lane_event.next_ring.get(),
                    lane_event.instant.get(),
                );
            }
            self.get(self.current_behavior.get()).notify(message);
        } else if let Ok(formation_event) = any.clone().downcast::<FormationEvent>() {
            let leader = self.pilot.formation.get_formation_leader();
            if let Some(leader) = leader {
                let dock_host_type = formation_event.dock_host_type.get();
                if leader.get_id() == formation_event.leader.get()
                    && (dock_host_type == ObjectType::DockingRing
                        || dock_host_type == ObjectType::Station)
                {
                    self.pilot
                        .formation
                        .leader_docking
                        .set(formation_event.docking.get());
                }
            }
        } else if let Ok(damage) = any.clone().downcast::<DamageEvent>() {
            self.pilot.surroundings.on_damage(&damage);
        } else if let Ok(missile) = any.clone().downcast::<MissileEvent>() {
            self.pilot.surroundings.add_missile(&missile);
        } else if let Ok(dying) = any.downcast::<DyingEvent>() {
            if dying.ship == self.pilot.own_ship.get_id() {
                self.set_behavior(self.default_behavior, false, None);
                self.stopped.set(true);
            } else {
                self.pilot.formation.set_leader_dying();
            }
        }
    }
    pub fn get_camera_level_status(&self) -> bool {
        self.camera_mode.get() == BehaviorManagerCameraView::ThirdPerson && self.level_camera.get()
    }
    pub fn submit_camera_up(&self, camera_up: Vector) {
        self.camera_up.set(camera_up);
    }
    pub fn set_ship_up_direction(&self, ship_up: Vector) {
        self.ship_up.set(ship_up);
    }
    pub fn get_ship_up_direction(&self) -> Vector {
        self.ship_up.get()
    }
    pub fn get_user_turning_input_state(&self) -> bool {
        self.user_turning_input.get()
    }
    pub fn set_personality(&self, personality: &Rc<ShipAiPersonality>) {
        self.pilot.personality.copy_from(personality);
        self.pilot.update_personality();
    }
    pub fn get_personality(&self, personality: &Rc<ShipAiPersonality>) {
        personality.copy_from(&self.pilot.personality);
    }
    pub fn update_events(&self, delta_time: f32) {
        let mut index = 0usize;
        while index < self.events.borrow().len() {
            let follower_event = self.events.borrow()[index].clone();
            follower_event
                .delay
                .set(follower_event.delay.get() - delta_time);
            if follower_event.delay.get() <= 0.0 {
                match follower_event.r#type.get() {
                    FollowerEventType::AllFollowers => {
                        self.notify_followers(
                            follower_event.leader.get().as_ref(),
                            follower_event.event.get(),
                            0.0,
                        );
                    }
                    FollowerEventType::OneFollower => {
                        self.notify_follower(
                            follower_event.follower.get().as_ref(),
                            follower_event.event.get(),
                            0.0,
                        );
                    }
                }
                follower_event.delete();
                self.events.borrow_mut().remove(index);
            } else {
                index += 1;
            }
        }
    }
    pub fn notify_followers(
        &self,
        leader: Option<&Rc<dyn SpaceObject>>,
        event: FollowerOrder,
        delay: f32,
    ) {
        if delay > 0.0 {
            let delayed_event = BehaviorManagerFollowerEvent::new();
            delayed_event.r#type.set(FollowerEventType::AllFollowers);
            delayed_event.leader.copy_from(leader);
            delayed_event.follower.copy_from(None);
            delayed_event.event.set(event);
            delayed_event.delay.set(delay);
            self.events.borrow_mut().push(delayed_event);
        } else if let Some(leader) = leader {
            let mut followers: Vec<Option<Rc<dyn SpaceObject>>> =
                vec![None; Formation::LISTED_FOLLOWERS as usize];
            let count =
                leader.get_formation_followers(&mut followers, Formation::LISTED_FOLLOWERS as u32);
            for follower in followers.iter().take(count.max(0) as usize).flatten() {
                self.notify_follower(Some(follower), event, 0.0);
            }
        }
    }
    pub fn notify_follower(
        &self,
        follower: Option<&Rc<dyn SpaceObject>>,
        event: FollowerOrder,
        delay: f32,
    ) {
        if delay > 0.0 {
            let delayed_event = BehaviorManagerFollowerEvent::new();
            delayed_event.r#type.set(FollowerEventType::OneFollower);
            delayed_event.leader.copy_from(self.owner.get().as_ref());
            delayed_event.follower.copy_from(follower);
            delayed_event.event.set(event);
            delayed_event.delay.set(delay);
            self.events.borrow_mut().push(delayed_event);
            return;
        }
        let Some(follower) = follower else {
            return;
        };

        let Some(equipped_object) =
            EquippedObjectBase::cast_game_object(follower.get_common_object().as_ref())
        else {
            return;
        };
        let Some(follower_manager) = equipped_object.get_behavior_interface() else {
            return;
        };

        match event {
            FollowerOrder::Regroup | FollowerOrder::EndForceAttack => {
                if event == FollowerOrder::Regroup
                    && follower_manager.current_behavior.get() == BehaviorType::Formation
                {
                    follower_manager.get(BehaviorType::Formation).update();
                }
                follower_manager.pilot.formation.force_attack.set(false);
            }
            FollowerOrder::ForceAttack => {
                follower_manager.pilot.formation.force_attack.set(true);
            }
            FollowerOrder::RelayEndForceAttack => {
                follower_manager.notify_followers(
                    follower_manager.owner.get().as_ref(),
                    FollowerOrder::EndForceAttack,
                    0.0,
                );
            }
        }
    }
    pub fn get_closest_trailing_ship(&self) -> f32 {
        self.pilot.surroundings.get_closest_trailing_ship()
    }
    pub fn enable_maneuver(&self, maneuver: BehaviorType, enable: bool) {
        if maneuver == BehaviorType::None {
            return;
        }
        if enable {
            self.disabled_maneuvers.borrow_mut().shift_remove(&maneuver);
        } else {
            self.disabled_maneuvers.borrow_mut().insert(maneuver);
        }
    }
    pub fn set_turn_sensitivity(&self, sensitivity: f32) {
        self.turn_sensitivity.set(1.0 - sensitivity.clamp(0.0, 0.9));
    }
    pub fn get_docking_port(
        &self,
        port_object: &mut Option<Rc<dyn SpaceObject>>,
        port_index: &mut i32,
    ) -> bool {
        let port = self.port.get();
        if self.current_behavior.get() == BehaviorType::Dock
            && port.valid
            && port.kind == DockingPortKind::Dock
        {
            let dock = self.dock();
            *port_object = dock.target.get();
            *port_index = dock.dock_index.get();
            return true;
        }
        false
    }
    pub fn lock_maneuvers(&self, locked: bool) {
        self.maneuvers_locked.set(locked);
    }
    pub fn random_phase(interval: f32) -> f32 {
        GameRandom::next_single() * interval
    }
    pub fn require(game_object: &Rc<dyn SpaceObject>) -> Rc<BehaviorManager> {
        Self::get_or_create(Some(game_object)).expect("The object takes no behavior manager.")
    }
    pub fn get_or_create(game_object: Option<&Rc<dyn SpaceObject>>) -> Option<Rc<BehaviorManager>> {
        let game_object = game_object?;
        let equipped_object =
            EquippedObjectBase::cast_game_object(game_object.get_common_object().as_ref())?;
        let mut manager = equipped_object.get_behavior_interface();
        if manager.is_none() {
            manager = equipped_object.create_behavior_interface(game_object, 0);
        }
        manager
    }
}

fn same_callback(
    slot: Option<&Rc<dyn ShipAiIDirectiveCallback>>,
    callback: Option<&Rc<dyn ShipAiIDirectiveCallback>>,
) -> bool {
    match (slot, callback) {
        (Some(slot), Some(callback)) => std::ptr::addr_eq(Rc::as_ptr(slot), Rc::as_ptr(callback)),
        (None, None) => true,
        _ => false,
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum BehaviorManagerCameraView {
    #[default]
    FirstPerson = 0,
    ThirdPerson = 1,
}

pub struct BehaviorManagerFollowerEvent {
    pub this: Weak<Self>,
    pub r#type: Cell<FollowerEventType>,
    pub leader: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub follower: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub event: Cell<FollowerOrder>,
    pub delay: Cell<f32>,
}

impl BehaviorManagerFollowerEvent {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            r#type: Cell::new(FollowerEventType::default()),
            leader: Watcher::new(None),
            follower: Watcher::new(None),
            event: Cell::new(FollowerOrder::default()),
            delay: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.follower.delete();
        self.leader.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
}

#[derive(Clone, Copy, Default)]
pub struct BehaviorManagerDockingPort {
    pub steerable: bool,
    pub valid: bool,
    pub kind: DockingPortKind,
}

impl BehaviorManagerDockingPort {
    pub fn new() -> Self {
        Self {
            steerable: true,
            valid: false,
            kind: DockingPortKind::None,
        }
    }
    pub fn reset(&mut self) {
        self.steerable = true;
        self.valid = false;
        self.kind = DockingPortKind::None;
    }
}

#[derive(Clone, Copy, Default)]
pub struct BehaviorManagerCandidate {
    pub weight: f32,
    pub behavior: BehaviorType,
}

pub struct BehaviorManagerScanListLock {
    pub this: Weak<Self>,
    surroundings: Rc<Surroundings>,
}

impl BehaviorManagerScanListLock {
    pub fn new(surroundings: Rc<Surroundings>) -> Rc<Self> {
        surroundings.scan_list_held.set(true);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            surroundings,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.surroundings.scan_list_held.set(false);
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn dispose(&self) {
        self.delete();
    }
}
