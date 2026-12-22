use crate::common::BaseId;
use crate::common::BaseWatcher;
use crate::common::BehaviorEvent;
use crate::common::CatmullRomSplineSegment;
use crate::common::ClientId;
use crate::common::DockCancelReason;
use crate::common::EvaluateResult;
use crate::common::GameMode;
use crate::common::IRequestCallback;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::OrientationMatrices;
use crate::common::ReadOnlySpaceObject;
use crate::common::Ship;
use crate::common::SpaceObject;
use crate::common::StrafeDirection;
use crate::common::SubObjectIds;
use crate::common::TerminalType;
use crate::common::Watcher;
use crate::common::ai::AfterburnerIdea;
use crate::common::ai::ArrivalStyle;
use crate::common::ai::BaseIdea;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::BehaviorType;
use crate::common::ai::DockStep;
use crate::common::ai::FaceIdea;
use crate::common::ai::FollowerOrder;
use crate::common::ai::GotoBehavior;
use crate::common::ai::IdeaStatus;
use crate::common::ai::MoveEngine;
use crate::common::ai::MoveIdea;
use crate::common::ai::ObjectGoneEvent;
use crate::common::ai::PaceKeeper;
use crate::common::ai::PilotState;
use crate::common::ai::SpeedLimit;
use crate::common::ai::SplineMoveIdea;
use crate::common::ai::TradelaneEvent;
use crate::common::ai::TurnHelper;
use crate::common::ai::behavior_activate;
use crate::common::ai::behavior_deactivate;
use crate::common::ai::behavior_destruct;
use crate::common::ai::behavior_update_afterburner;
use crate::common::ai::behavior_update_slide_strafe_burst;
use crate::game_random::GameRandom;
use crate::server::DockHostResponse;
use crate::server::GotoType;
use crate::server::ShipAiDockDirective;
use crate::server::ShipAiGotoDirective;
use crate::server::ShipAiOperation;
use crate::server::space::ShipRequest;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

pub struct DockBehavior {
    pub this: Weak<Self>,
    pub base: BehaviorBase,
    pub r#move: Rc<MoveIdea>,
    pub face: Rc<FaceIdea>,
    pub spline: Rc<SplineMoveIdea>,
    pub afterburner: Rc<AfterburnerIdea>,
    pub goto: RefCell<Option<Rc<dyn GotoBehavior>>>,
    pub directive: Rc<ShipAiDockDirective>,
    pub dock_state: Cell<DockStep>,
    pub target: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub dock_target_type: Cell<ObjectType>,
    pub port_from_directive: Cell<bool>,
    pub approach_distance: Cell<f32>,
    pub retry_timer: Cell<f32>,
    pub straight_in: Cell<bool>,
    pub path: Rc<CatmullRomSplineSegment>,
    pub next_ring: RefCell<Option<Rc<dyn SpaceObject>>>,
    pub dock_direction: Cell<Vector>,
    pub docked: Cell<bool>,
    pub left_lane: Cell<bool>,
    pub requested: Cell<bool>,
    pub ring_disabled: Cell<bool>,
    pub entry_point: Rc<DockBehaviorWaypoint>,
    pub approach_point: Rc<DockBehaviorWaypoint>,
    pub dock_position: Cell<Vector>,
    pub port_radius: Cell<f32>,
    pub dock_orientation: Cell<Matrix3>,
    pub mount_offset: Vector,
    pub dock_index: Cell<i32>,
    pub terminal: Cell<TerminalType>,
    pub formation_offset: Cell<Vector>,
    pub pace: Rc<PaceKeeper>,
    pub max_speed: Cell<f32>,
}

impl DockBehavior {
    pub const DEFAULT_SPEED_LIMIT: f32 = 1000.0;
    pub const ENTRY_DISTANCE: f32 = 64.0;
    pub const TARGET_SPEED_LIMIT_SQUARED: f32 = 0.3;
    pub const CORRIDOR_APPROACH_DISTANCE: f32 = 200.0;
    pub const PLAYER_DOCK_RANGE_SQUARED: f32 = 100000000.0;
    pub const ENTRY_HEIGHT_WANDER: f32 = 128.0;
    pub const SPLINE_TANGENT_IN: f32 = 0.5;
    pub const SPLINE_TANGENT_OUT: f32 = 2.5;
    pub const GOTO_RANGE: f32 = 1000.0;
    pub const DOCK_SPEED: f32 = 18.0;
    pub const ENTER_ARRIVE_DISTANCE: f32 = 10.0;
    pub const APPROACH_ARRIVE_DISTANCE: f32 = 15.0;
    pub const DOCK_ARRIVE_DISTANCE: f32 = 25.0;
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        let directive = ShipAiDockDirective::new();
        let target = Watcher::new(None);
        let path = CatmullRomSplineSegment::new();
        let entry_point = DockBehaviorWaypoint::new();
        let approach_point = DockBehaviorWaypoint::new();
        let pace = PaceKeeper::new();
        let base = BehaviorBase::new(owner.clone(), manager.clone(), pilot.clone());
        let r#move = MoveIdea::new(owner, pilot, manager);
        r#move.set_engine_mode(MoveEngine::Main);
        let afterburner = AfterburnerIdea::new(owner, pilot, manager);
        let face = FaceIdea::new(owner, pilot, manager);
        let spline = SplineMoveIdea::new(owner, pilot, manager);
        base.directed.set(false);
        let mut mount = Vector::default();
        let mount_offset = if owner.get_hardpoint(Some("hpmount"), &mut mount) == ObjectResult::Ok {
            let orientation = pilot.own_ship.get_orientation();
            let relative = mount - pilot.own_ship.get_center();
            Matrix3::transpose_multiply(orientation, relative)
        } else {
            Vector::new(0.0, 0.0, 0.0)
        };
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            r#move,
            face,
            spline,
            afterburner,
            goto: RefCell::new(None),
            directive,
            dock_state: Cell::new(DockStep::Inactive),
            target,
            dock_target_type: Cell::new(ObjectType::None),
            port_from_directive: Cell::new(false),
            approach_distance: Cell::new(0.0),
            retry_timer: Cell::new(0.0),
            straight_in: Cell::new(false),
            path,
            next_ring: RefCell::new(None),
            dock_direction: Cell::new(Vector::default()),
            docked: Cell::new(false),
            left_lane: Cell::new(false),
            requested: Cell::new(false),
            ring_disabled: Cell::new(false),
            entry_point,
            approach_point,
            dock_position: Cell::new(Vector::default()),
            port_radius: Cell::new(0.0),
            dock_orientation: Cell::new(Matrix3::default()),
            mount_offset,
            dock_index: Cell::new(0),
            terminal: Cell::new(TerminalType::None),
            formation_offset: Cell::new(Vector::default()),
            pace,
            max_speed: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn targets_gate_or_lane(&self) -> bool {
        let r#type = self.dock_target_type.get();
        r#type == ObjectType::JumpGate || r#type == ObjectType::TradelaneRing
    }
    fn required_target(&self) -> Rc<dyn SpaceObject> {
        self.target
            .get()
            .unwrap_or_else(|| panic!("The dock target is gone."))
    }
    fn required_goto(&self) -> Rc<dyn GotoBehavior> {
        self.goto
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The dock behavior is not flying to its target."))
    }
    pub fn get_directive(&self, copy: &Rc<ShipAiDockDirective>) -> bool {
        BehaviorBase::copy_directive(copy, &self.directive);
        self.directed()
    }
    pub fn can_dock_with(&self, candidate: &Rc<dyn SpaceObject>) -> bool {
        let mut r#type = ObjectType::None;
        candidate.query_object_type(&mut r#type);
        if r#type.is_dockable() {
            if r#type == ObjectType::JumpHole
                || r#type == ObjectType::TradelaneRing
                || r#type == ObjectType::JumpGate
            {
                return true;
            }
            if !(r#type == ObjectType::DockingRing || r#type == ObjectType::Station) {
                return false;
            }
            return candidate.has_dock_hardpoints();
        }
        if r#type == ObjectType::Moon || r#type == ObjectType::Planet {
            let mut base_id = BaseId::none();
            candidate.get_base(&mut base_id);
            if base_id != BaseId::none()
                && self
                    .base
                    .pilot
                    .surroundings
                    .get_dock_parent(Some(candidate))
                    .is_some()
            {
                return true;
            }
        }
        false
    }
    pub fn get_target_id(&self) -> ObjectId {
        if let Some(target) = self.target.get() {
            target.get_id()
        } else {
            ObjectId::none()
        }
    }
    pub fn release_port(&self) {
        self.terminal.set(TerminalType::None);
        self.port_from_directive.set(false);
        let id = self.get_target_id();
        self.base.owner().request_cancel(ShipRequest::Dock, id);
    }
    pub fn set_dock_state(&self, new_state: DockStep) {
        let pilot = &self.base.pilot;
        if new_state != DockStep::Goto && self.dock_state.get() == DockStep::Goto {
            let goto = self.required_goto();
            goto.deactivate();
            goto.finish();
            *self.goto.borrow_mut() = None;
            pilot.thrust().engage_cruise(false);
            self.afterburner.stop();
        }
        self.max_speed.set(Self::DEFAULT_SPEED_LIMIT);
        self.dock_state.set(new_state);

        match new_state {
            DockStep::Goto => {
                let goto = self.base.manager().goto();
                *self.goto.borrow_mut() = Some(goto.clone());
                Self::direct_approach(&self.rc());
                goto.activate();
                goto.goto_behavior_base().wait_for_facing.set(false);
            }
            DockStep::EntryPoint => {
                self.set_avoidance(true);
                if self.targets_gate_or_lane() {
                    let target = self.required_target();
                    let from_approach =
                        pilot.own_ship.get_center() - self.approach_point.position.get();
                    let mut side =
                        target.get_orientation().get_i() * TurnHelper::get_radius(&target) * 2.0
                            / 3.0;
                    if Vector::dot(from_approach, side) <= 0.0 {
                        side = -side;
                    }
                    side += target.get_orientation().get_j()
                        * GameRandom::next_single_minimum_limit(
                            -Self::ENTRY_HEIGHT_WANDER,
                            Self::ENTRY_HEIGHT_WANDER,
                        );
                    self.entry_point.position.set(
                        self.dock_direction.get()
                            * (Self::ENTRY_DISTANCE - Self::CORRIDOR_APPROACH_DISTANCE)
                            + self.approach_point.position.get()
                            + side,
                    );
                    if self.dock_target_type.get() == ObjectType::TradelaneRing {
                        self.approach_distance
                            .set(TurnHelper::get_radius(&target) * 0.5);
                    } else if self.dock_target_type.get() == ObjectType::JumpGate {
                        self.approach_distance
                            .set(TurnHelper::get_radius(&target) * (1.0 / 3.0));
                    }
                }
                self.r#move.set_engine_mode(MoveEngine::Main);
                self.r#move.arrive_distance.set(Self::ENTRY_DISTANCE);
                self.r#move
                    .set_target_position(self.entry_point.position.get());
                self.face.face_position(self.entry_point.position.get());
                self.r#move.arrival_style.set(ArrivalStyle::Brake);
            }
            DockStep::AwaitingAnswer => {
                self.r#move.arrival_style.set(ArrivalStyle::Brake);
                self.r#move.stop();
                self.face.stop();
            }
            DockStep::EntryHardpoint => {
                if self.targets_gate_or_lane() {
                    self.face.tolerance.set(MathConstants::PI / 8.0);
                    self.face.face_position(self.approach_point.position.get());
                    self.r#move
                        .set_target_position(self.approach_point.position.get());
                    self.r#move.arrive_distance.set(10.0);
                    self.r#move.arrival_style.set(ArrivalStyle::KeepMoving);
                    self.max_speed.set(10.0);
                } else if self.dock_target_type.get() != ObjectType::JumpHole {
                    self.face
                        .face_orientation(self.entry_point.orientation.get());
                    self.r#move
                        .set_target_position(self.entry_point.position.get());
                    self.r#move.arrive_distance.set(Self::ENTER_ARRIVE_DISTANCE);
                    self.r#move.set_engine_mode(MoveEngine::Nudge);
                    self.max_speed.set(Self::DOCK_SPEED);
                    self.r#move.set_approach(self.mount_offset);
                }
            }
            DockStep::Approach => {
                self.set_avoidance(false);
                self.r#move.arrival_style.set(ArrivalStyle::KeepMoving);
                self.r#move.set_approach(self.mount_offset);
                if self.straight_in.get() {
                    self.face.face_position(self.dock_position.get());
                    self.r#move.set_engine_mode(MoveEngine::Main);
                    self.r#move.set_target_position(self.dock_position.get());
                    self.r#move.arrive_distance.set(Self::DOCK_ARRIVE_DISTANCE);
                } else {
                    self.face
                        .face_orientation(self.approach_point.orientation.get());
                    self.r#move
                        .set_target_position(self.approach_point.position.get());
                    self.r#move
                        .arrive_distance
                        .set(Self::APPROACH_ARRIVE_DISTANCE);
                    self.r#move.set_engine_mode(MoveEngine::Nudge);
                    self.max_speed.set(Self::DOCK_SPEED);
                }
            }
            DockStep::Spline => {
                self.start_spline();
                self.set_avoidance(false);
                self.spline.end_arrival_style.set(ArrivalStyle::KeepMoving);
            }
            DockStep::Docking => {
                self.set_avoidance(false);
                self.r#move.set_target_position(self.dock_position.get());
                self.r#move.set_approach(self.mount_offset);
                self.r#move
                    .arrive_distance
                    .set((self.port_radius.get() as f64 * 0.6) as f32);
                if self.targets_gate_or_lane() {
                    self.face.face_direction(self.dock_direction.get());
                    self.r#move.arrival_style.set(ArrivalStyle::KeepMoving);
                } else if self.dock_target_type.get() == ObjectType::JumpHole {
                    self.r#move.set_engine_mode(MoveEngine::Main);
                    self.r#move.engine_kill_on_turn.set(false);
                    self.r#move.set_thrust_angle(MathConstants::PI / 9.0);
                    self.r#move.arrival_style.set(ArrivalStyle::KeepMoving);
                    self.face.face_position(self.dock_position.get());
                } else {
                    self.base.manager().lock_maneuvers(true);
                    self.r#move.arrival_style.set(ArrivalStyle::Brake);
                    if self.straight_in.get() {
                        self.face.face_position(self.dock_position.get());
                        self.r#move.set_engine_mode(MoveEngine::Main);
                    } else {
                        self.face.face_orientation(self.dock_orientation.get());
                        self.r#move.set_engine_mode(MoveEngine::Nudge);
                        self.max_speed.set(Self::DOCK_SPEED);
                        if self.dock_target_type.get() != ObjectType::DockingRing {
                            pilot.weapons.enable_shield(false);
                        }
                    }
                }
            }
            DockStep::Retry => {
                self.retry_timer.set(0.0);
            }
            DockStep::Failed | DockStep::Done => {
                self.set_finished(true);
                self.deactivate();
                self.set_directed(false);
                self.base.manager().set_behavior_result(BehaviorType::Dock);
            }
            DockStep::Inactive | DockStep::Request | DockStep::InLane => {}
        }
    }
    pub fn in_corridor(&self) -> bool {
        let center = self.base.pilot.own_ship.get_center();
        let along = Vector::dot(
            center - self.approach_point.position.get(),
            self.dock_direction.get(),
        );
        if along.partial_cmp(&0.0).is_none_or(Ordering::is_ge) {
            return false;
        }
        if along > Self::CORRIDOR_APPROACH_DISTANCE {
            return Self::in_cylinder(
                self.base.pilot.own_ship.get_center(),
                self.approach_point.position.get(),
                -self.dock_direction.get(),
                Self::GOTO_RANGE,
                self.approach_distance.get(),
            );
        }
        true
    }
    pub fn is_target_reachable(&self) -> bool {
        let range = (Self::GOTO_RANGE as f64 * 1.05) as f32;
        let own_ship = &self.base.pilot.own_ship;
        match self.dock_state.get() {
            DockStep::Spline => {
                if !self.requested.get() && !self.port_from_directive.get() {
                    return false;
                }
                TurnHelper::is_reachable(own_ship, &self.required_target(), range)
            }
            DockStep::Request | DockStep::EntryHardpoint => {
                if self.targets_gate_or_lane() && !self.in_corridor() {
                    return false;
                }
                TurnHelper::is_reachable(own_ship, &self.required_target(), range)
            }
            DockStep::EntryPoint => {
                TurnHelper::is_reachable(own_ship, &self.required_target(), range)
            }
            _ => true,
        }
    }
    pub fn update_speed(&self) {
        let pilot = &self.base.pilot;
        let mut speed = self.max_speed.get();
        let mut distance = Self::DEFAULT_SPEED_LIMIT;
        let limit = SpeedLimit::new();
        if pilot.formation.get_speed_limit(&limit) {
            speed = if limit.speed.get() < speed {
                limit.speed.get()
            } else {
                speed
            };
            distance = if limit.turn_speed.get() < distance {
                limit.turn_speed.get()
            } else {
                distance
            };
        }
        if self.pace.paced_object.get().is_some() {
            let pace_speed = self.pace.get_speed(
                Some(&self.base.owner()),
                pilot,
                MotionEstimateThrustEquipType::Normal,
                1.0,
            );
            speed = if pace_speed < speed {
                pace_speed
            } else {
                speed
            };
        }
        self.r#move.set_speed_limit(speed);
        self.face.set_speed_limit(distance);
        self.spline.set_speed_limit(speed);
    }
    pub fn update_docking(&self) -> BehaviorStatus {
        let owner = self.base.owner();
        let delta_time = self.base.delta_time.get();
        let mut status = BehaviorStatus::Running;
        self.update_speed();
        if self.dock_state.get() == DockStep::Goto {
            let goto = self.required_goto();
            goto.behavior_base().delta_time.set(delta_time);
            if goto.update() == BehaviorStatus::Finished {
                self.set_dock_state(if self.targets_gate_or_lane() {
                    DockStep::EntryPoint
                } else {
                    DockStep::Request
                });
            }
        } else if (self.dock_state.get() == DockStep::Done
            || Self::is_alive(&self.required_target()))
            && (self.pace.paced_object.get().is_none() || self.pace.zone.get().near)
        {
            if !self.is_target_reachable() {
                self.deactivate();
                self.activate();
            } else {
                match self.dock_state.get() {
                    DockStep::EntryPoint => {
                        if self.next_ring.borrow().is_none()
                            && !owner.is_player()
                            && self.dock_target_type.get() == ObjectType::TradelaneRing
                        {
                            self.set_dock_state(DockStep::Done);
                        } else {
                            let mut ready = self.targets_gate_or_lane() && self.in_corridor();
                            if !ready {
                                self.face.update(delta_time);
                                ready = self.r#move.update(delta_time) == IdeaStatus::Done;
                            }
                            if ready {
                                let r#type = self.dock_target_type.get();
                                self.set_dock_state(
                                    if r#type == ObjectType::JumpHole
                                        || r#type == ObjectType::JumpGate
                                        || r#type == ObjectType::TradelaneRing
                                    {
                                        DockStep::Request
                                    } else {
                                        DockStep::EntryHardpoint
                                    },
                                );
                            }
                        }
                    }
                    DockStep::Request => {
                        let mut request_type = ShipRequest::Dock;
                        let mut ring_id = ObjectId::none();
                        if self.dock_target_type.get() == ObjectType::TradelaneRing {
                            self.dock_position.set(self.approach_point.position.get());
                            ring_id = self
                                .next_ring
                                .borrow()
                                .clone()
                                .unwrap_or_else(|| panic!("The trade lane has no next ring."))
                                .get_id();
                            request_type = ShipRequest::Lane;
                        }
                        if !self.port_from_directive.get() {
                            self.set_dock_state(DockStep::AwaitingAnswer);
                            self.requested.set(true);
                            let callback: Rc<dyn IRequestCallback> = self.rc();
                            owner.request_event(
                                request_type,
                                self.required_target().get_id(),
                                ring_id,
                                false,
                                Some(callback),
                            );
                        } else {
                            self.set_dock_state(DockStep::EntryHardpoint);
                        }
                    }
                    DockStep::EntryHardpoint => {
                        if self.dock_target_type.get() != ObjectType::JumpHole {
                            let moved = self.r#move.update(delta_time);
                            let faced = self.face.update(delta_time);
                            if self.targets_gate_or_lane() && faced == IdeaStatus::Done {
                                self.set_dock_state(DockStep::Spline);
                            } else if moved == IdeaStatus::Done {
                                self.set_dock_state(if self.straight_in.get() {
                                    DockStep::Docking
                                } else {
                                    DockStep::Approach
                                });
                            }
                        } else {
                            self.set_dock_state(DockStep::Docking);
                        }
                    }
                    DockStep::Spline => {
                        if self.spline.update(delta_time) == IdeaStatus::Done {
                            self.spline.stop();
                            self.set_dock_state(DockStep::Docking);
                        } else if self.spline.get_remaining_turn_angle() >= MathConstants::PI / 16.0
                        {
                            self.start_spline();
                        }
                    }
                    DockStep::Approach => {
                        self.face.update(delta_time);
                        if self.r#move.update(delta_time) == IdeaStatus::Done {
                            self.set_dock_state(DockStep::Docking);
                        }
                        status = BehaviorStatus::Committed;
                    }
                    DockStep::InLane => {
                        status = BehaviorStatus::Committed;
                    }
                    DockStep::Docking => {
                        status = BehaviorStatus::Committed;
                        self.face.update(delta_time);
                        let moved = self.r#move.update(delta_time);
                        if self.dock_target_type.get() == ObjectType::TradelaneRing {
                            if moved == IdeaStatus::Done
                                || TurnHelper::is_clear(
                                    self.dock_direction.get() * -25.0 + self.dock_position.get(),
                                    Some(&owner),
                                    0.0,
                                )
                            {
                                self.r#move.stop();
                                self.face.stop();
                                owner.set_target(None, SubObjectIds::NONE, ClientId::local());
                                let entrance = self
                                    .target
                                    .get()
                                    .map(|target| target as Rc<dyn ReadOnlySpaceObject>);
                                let exit = self
                                    .next_ring
                                    .borrow()
                                    .clone()
                                    .map(|ring| ring as Rc<dyn ReadOnlySpaceObject>);
                                if owner.go_tradelane(entrance.as_ref(), exit.as_ref(), false)
                                    == ObjectResult::Ok
                                {
                                    self.base.manager().notify_followers(
                                        Some(&owner),
                                        FollowerOrder::Regroup,
                                        0.0,
                                    );
                                    self.r#move.arrival_style.set(ArrivalStyle::KeepMoving);
                                    self.set_dock_state(DockStep::InLane);
                                    self.docked.set(true);
                                    self.requested.set(true);
                                } else {
                                    self.set_dock_state(DockStep::Failed);
                                }
                            }
                        } else if moved == IdeaStatus::Done {
                            let terminal = self.terminal.get();
                            if terminal == TerminalType::MoorSmall
                                || terminal == TerminalType::MoorMedium
                                || terminal == TerminalType::MoorLarge
                            {
                                self.r#move.stop();
                                self.face.stop();
                                owner.set_target(None, SubObjectIds::NONE, ClientId::local());
                                self.set_dock_state(DockStep::Done);
                            } else {
                                self.set_dock_state(DockStep::Retry);
                            }
                        }
                    }
                    DockStep::Retry => {
                        self.retry_timer.set(self.retry_timer.get() + delta_time);
                        let delay = if !GameMode::is_single_player() && owner.is_player() {
                            10.0
                        } else {
                            3.0
                        };
                        if delay < self.retry_timer.get() {
                            self.deactivate();
                            self.activate();
                        }
                    }
                    DockStep::Done | DockStep::Failed => {
                        status = BehaviorStatus::Finished;
                    }
                    DockStep::Inactive | DockStep::Goto | DockStep::AwaitingAnswer => {}
                }
            }
        } else {
            self.r#move.arrival_style.set(ArrivalStyle::Brake);
            self.r#move.stop();
            self.face.stop();
            status = BehaviorStatus::Running;
        }
        self.base.result.set(status);
        status
    }
    pub fn set_formation_offset(&self, offset: Vector) {
        self.formation_offset.set(offset);
    }
    pub fn get_dock_points(&self) {
        if self.dock_index.get() < -1 || self.target.get().is_none() {
            return;
        }

        let mut dock_hardpoint = Transform::identity();
        let mut approach_hardpoint = Transform::identity();
        let mut enter_hardpoint = Transform::identity();
        let mut terminal = self.terminal.get();
        let mut port_radius = self.port_radius.get();
        self.required_target().get_dock_hardpoints(
            self.dock_index.get(),
            &mut terminal,
            &mut dock_hardpoint,
            &mut approach_hardpoint,
            &mut enter_hardpoint,
            &mut port_radius,
        );
        self.terminal.set(terminal);
        self.port_radius.set(port_radius);
        self.dock_position.set(dock_hardpoint.translation);
        self.dock_orientation.set(dock_hardpoint.orientation);
        self.approach_point
            .position
            .set(approach_hardpoint.translation);
        self.approach_point
            .orientation
            .set(approach_hardpoint.orientation);
        self.entry_point.position.set(enter_hardpoint.translation);
        self.entry_point
            .orientation
            .set(enter_hardpoint.orientation);
        self.straight_in.set(false);
        let r#type = self.dock_target_type.get();
        if !(r#type == ObjectType::Capital || r#type == ObjectType::Station) {
            let inbound = self.approach_point.position.get() - self.entry_point.position.get();
            let outbound = self.dock_position.get() - self.approach_point.position.get();
            let outbound_direction = TurnHelper::normalized(outbound);
            let inbound_direction = TurnHelper::normalized(inbound);
            if (f64::acos(TurnHelper::clamped_dot(inbound_direction, outbound_direction) as f64)
                as f32)
                < MathConstants::PI / 32.0
            {
                let back = -(self.dock_orientation.get().get_k()
                    + self.approach_point.orientation.get().get_k()
                    + self.entry_point.orientation.get().get_k());
                if TurnHelper::clamped_dot(outbound, back) > 0.9999 {
                    self.straight_in.set(true);
                }
            }
        }
        if r#type == ObjectType::JumpGate {
            self.dock_direction.set(TurnHelper::normalized(
                self.dock_position.get() - self.approach_point.position.get(),
            ));
        }
    }
    pub fn start_spline(&self) {
        let pilot = &self.base.pilot;
        let mut offset = Vector::new(0.0, 0.0, 0.0);
        if pilot.formation.get_leader().is_none() {
            self.base.owner().get_formation_offset(&mut offset);
            offset = pilot.own_ship.get_orientation() * offset;
        }
        {
            let mut points = self.path.points.borrow_mut();
            points[1] = pilot.own_ship.get_center() + offset;
            points[2] = self.approach_point.position.get() + self.formation_offset.get() + offset;
            let start_tangent = (points[2] - points[1]).magnitude() * Self::SPLINE_TANGENT_IN;
            let end_tangent = (points[2] - points[1]).magnitude() * Self::SPLINE_TANGENT_OUT;
            points[0] = -pilot.own_ship.get_heading() * start_tangent + points[1] + offset;
            points[3] = self.dock_direction.get() * end_tangent + points[2] + offset;
        }
        self.spline.start(self.path.clone());
    }
    pub fn is_alive(game_object: &Rc<dyn SpaceObject>) -> bool {
        let mut hit_points = 1.0f32;
        game_object.get_status(&mut hit_points);
        hit_points > 0.0
    }
    pub fn in_cylinder(
        point: Vector,
        origin: Vector,
        axis: Vector,
        length: f32,
        radius: f32,
    ) -> bool {
        let relative = point - origin;
        let along = Vector::dot(axis, relative);
        length >= along && (relative - axis * along).magnitude_squared() <= radius * radius
    }
    pub fn direct_approach(dock: &Rc<DockBehavior>) {
        let goto_directive = ShipAiGotoDirective::new();
        goto_directive.range.set(DockBehavior::GOTO_RANGE);
        goto_directive.keep_moving.set(true);
        goto_directive.pace_object.set(dock.pace.get_object_id());
        goto_directive
            .pace_near_distance
            .set(dock.pace.get_near_distance(false));
        goto_directive
            .pace_far_distance
            .set(dock.pace.get_far_distance(false));
        if dock.targets_gate_or_lane() {
            goto_directive.goto_type.set(GotoType::Position);
            goto_directive
                .position
                .set(dock.approach_point.position.get());
        } else {
            goto_directive.goto_type.set(GotoType::Object);
            goto_directive.target.set(dock.required_target().get_id());
        }
        let operation: Rc<dyn ShipAiOperation> = goto_directive;
        dock.required_goto().set_directive(&operation);
    }
}

impl Behavior for DockBehavior {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        if self.directed() {
            EvaluateResult::Allowed
        } else {
            EvaluateResult::Refused
        }
    }
    fn update(&self) -> BehaviorStatus {
        if self.finished() {
            self.base.result.set(BehaviorStatus::Finished);
            return BehaviorStatus::Finished;
        }
        if self.target.get().is_none() {
            self.base.result.set(BehaviorStatus::Failed);
            return BehaviorStatus::Failed;
        }

        let owner = self.base.owner();
        if owner.is_player() && self.dock_target_type.get() == ObjectType::TradelaneRing {
            if !Self::is_alive(&self.required_target()) {
                if !self.ring_disabled.get() {
                    self.ring_disabled.set(true);
                    owner.request_dock_cancel(DockCancelReason::LaneDisrupted);
                }
            } else {
                self.ring_disabled.set(false);
            }
        }
        if self.required_target().get_velocity().magnitude_squared()
            > Self::TARGET_SPEED_LIMIT_SQUARED
        {
            self.face.stop();
            self.r#move.arrival_style.set(ArrivalStyle::Brake);
            self.r#move.stop();
            self.base.result.set(BehaviorStatus::Running);
            return BehaviorStatus::Running;
        }
        self.pace
            .update(&self.base.pilot, self.required_target().get_position());
        self.pace.report_pace_events(
            &self.base.pilot,
            &self.base.manager(),
            self.required_target().get_position(),
        );
        self.update_docking()
    }
    fn set_directive(&self, directive: &Rc<dyn ShipAiOperation>) -> bool {
        let pilot = &self.base.pilot;
        let dock_directive = (directive.clone() as Rc<dyn Any>)
            .downcast::<ShipAiDockDirective>()
            .unwrap_or_else(|_| panic!("Unable to cast the directive to ShipAi.DockDirective."));
        BehaviorBase::copy_directive(&self.directive, &dock_directive);
        self.dock_state.set(DockStep::Inactive);
        self.dock_target_type.set(ObjectType::None);
        self.target.set_t(
            pilot
                .surroundings
                .find(self.directive.target.get())
                .as_ref(),
        );
        if self.target.get().is_some() {
            if let Some(parent) = pilot
                .surroundings
                .get_dock_parent(self.target.get().as_ref())
            {
                self.target.set_t(Some(&parent));
            }
            self.dock_target_type
                .set(TurnHelper::get_object_type(self.target.get().as_ref()));
            *self.next_ring.borrow_mut() =
                pilot.surroundings.find(self.directive.direction_ring.get());
            self.port_from_directive.set(self.directive.use_index.get());
            self.port_radius.set(-1.0);
            if self.port_from_directive.get() {
                self.dock_index.set(self.directive.index.get());
                self.get_dock_points();
            } else {
                self.terminal.set(TerminalType::None);
            }
            self.pace.initialize(
                pilot,
                pilot
                    .surroundings
                    .find(self.directive.pace_object.get())
                    .as_ref(),
                self.directive.pace_near_distance.get(),
                self.directive.pace_far_distance.get(),
                self.directive.pace_speed_ratio.get(),
            );
            self.set_finished(false);
            self.set_directed(true);
        } else {
            self.set_finished(true);
            self.set_directed(false);
        }
        true
    }
    fn allow_steering(&self) -> bool {
        let state = self.dock_state.get();
        !(state == DockStep::EntryHardpoint
            || state == DockStep::Approach
            || state == DockStep::Spline
            || state == DockStep::InLane)
    }
    fn update_direction(&self, direction: Vector) {
        let goto = self.goto.borrow().clone();
        if let Some(goto) = goto {
            if direction.magnitude_squared() == 0.0 {
                Self::direct_approach(&self.rc());
            } else {
                goto.update_direction(direction);
            }
        }
    }
    fn update_throttle(&self, throttle: f32) {
        let goto = self.goto.borrow().clone();
        if let Some(goto) = goto {
            goto.update_throttle(throttle);
        }
    }
    fn update_cruise(&self, cruise: bool) {
        let goto = self.goto.borrow().clone();
        if let Some(goto) = goto {
            goto.update_cruise(cruise);
        }
    }
    fn object_destroyed(&self, id: ObjectId) {
        if let Some(target) = self.target.get()
            && target.get_id() == id
        {
            self.target.set_t(None);
        }
        if let Some(pace_object) = self.pace.paced_object.get()
            && pace_object.get_id() == id
        {
            self.pace.paced_object.set_t(None);
        }
    }
    fn notify(&self, event: &Rc<dyn BehaviorEvent>) {
        let event = event.clone() as Rc<dyn Any>;
        if let Some(lane_event) = event.downcast_ref::<TradelaneEvent>() {
            if !lane_event.enter.get()
                && self.base.owner().get_id() == lane_event.ship.get()
                && let Some(target) = self.target.get()
                && target.get_id() == lane_event.entry_ring.get()
            {
                self.left_lane.set(true);
                self.set_dock_state(DockStep::Done);
            }
        } else if let Some(gone) = event.downcast_ref::<ObjectGoneEvent>()
            && gone.ship.get() == self.base.pilot.own_ship.get_id()
        {
            self.set_dock_state(DockStep::Done);
        }
    }
    fn get_dock_target(&self) -> Option<Rc<dyn SpaceObject>> {
        self.target.get()
    }
    fn destruct(&self) {
        self.pace.delete();
        self.target.delete();
        self.spline.delete();
        self.face.delete();
        self.r#move.delete();
        behavior_destruct(self);
    }
    fn activate(&self) {
        self.left_lane.set(false);
        self.requested.set(false);
        self.ring_disabled.set(false);
        *self.goto.borrow_mut() = None;
        behavior_activate(self);
        if self.target.get().is_none() {
            self.set_dock_state(DockStep::Failed);
            return;
        }

        let owner = self.base.owner();
        self.dock_index.set(-1);
        self.straight_in.set(false);
        self.set_avoidance(true);
        if self.dock_target_type.get() == ObjectType::TradelaneRing {
            let mut start = self
                .next_ring
                .borrow()
                .clone()
                .map(|ring| ring as Rc<dyn ReadOnlySpaceObject>);
            let mut approach_position = self.approach_point.position.get();
            let mut dock_direction = self.dock_direction.get();
            let lane = self
                .target
                .get()
                .map(|target| target as Rc<dyn ReadOnlySpaceObject>);
            owner.get_lane_start(
                lane.as_ref(),
                &mut start,
                &mut approach_position,
                &mut dock_direction,
            );
            self.approach_point.position.set(approach_position);
            self.dock_direction.set(dock_direction);
            *self.next_ring.borrow_mut() = start.map(|start| {
                start
                    .as_space_object()
                    .unwrap_or_else(|| panic!("Unable to cast the lane start to SpaceObject."))
            });
            self.approach_point
                .orientation
                .set(OrientationMatrices::look_y_up(self.dock_direction.get()));
            self.r#move
                .set_target_object(self.required_target().get_id());
        } else if self.dock_target_type.get() == ObjectType::JumpGate {
            self.dock_index.set(0);
            self.get_dock_points();
        }

        if owner.is_player()
            && (self.required_target().get_position() - owner.get_position())
                .magnitude_squared()
                .partial_cmp(&Self::PLAYER_DOCK_RANGE_SQUARED)
                .is_none_or(Ordering::is_ge)
        {
            owner.request_dock_cancel(DockCancelReason::TooFar);
            self.set_dock_state(DockStep::Failed);
        } else {
            self.set_dock_state(DockStep::Goto);
        }
        self.r#move.set_approach(Vector::new(0.0, 0.0, 0.0));
        self.r#move.set_thrust_angle(MathConstants::PI);
        self.max_speed.set(Self::DEFAULT_SPEED_LIMIT);
    }
    fn deactivate(&self) {
        if self.dock_state.get() != DockStep::Inactive {
            let pilot = &self.base.pilot;
            let owner = self.base.owner();
            self.base.manager().lock_maneuvers(false);
            let goto = self.goto.borrow().clone();
            if let Some(goto) = goto {
                goto.deactivate();
                goto.finish();
                *self.goto.borrow_mut() = None;
            }
            if self.dock_target_type.get() == ObjectType::TradelaneRing {
                self.r#move.arrival_style.set(ArrivalStyle::KeepMoving);
                if self.docked.get() && !self.left_lane.get() {
                    let owner_object: &dyn ReadOnlySpaceObject = &*owner;
                    owner_object
                        .require_common_object::<Ship>()
                        .request_exit_tradelane();
                }
                if self.requested.get() {
                    let id = self.get_target_id();
                    owner.request_cancel(ShipRequest::Lane, id);
                }
            } else {
                self.r#move.arrival_style.set(
                    if pilot.own_ship.is_player() && self.dock_state.get() == DockStep::Goto {
                        ArrivalStyle::KeepMoving
                    } else {
                        ArrivalStyle::Brake
                    },
                );
                if !self.finished() {
                    self.release_port();
                }
            }
            self.requested.set(false);
            self.docked.set(false);
            self.afterburner.stop();
            self.face.stop();
            self.r#move.stop();
            self.set_avoidance(true);
            pilot.weapons.enable_shield(true);
            behavior_deactivate(self);
            self.dock_state.set(DockStep::Inactive);
        } else if self.port_from_directive.get() {
            self.release_port();
        }
    }
    fn update_afterburner(&self, engaged: bool) {
        if self.goto.borrow().is_some() {
            behavior_update_afterburner(self, engaged);
        }
    }
    fn evaluate_for_player(&self) -> EvaluateResult {
        if self.docked.get() {
            return EvaluateResult::Allowed;
        }

        let mut current_target: Option<Rc<dyn SpaceObject>> = None;
        self.base.owner().get_target(&mut current_target);
        if let Some(current_target) = current_target
            && self.can_dock_with(&current_target)
            && Self::is_alive(&current_target)
            && current_target.get_velocity().magnitude_squared() < Self::TARGET_SPEED_LIMIT_SQUARED
        {
            return EvaluateResult::Allowed;
        }
        EvaluateResult::Refused
    }
    fn update_slide_strafe_burst(&self, direction: StrafeDirection) {
        if self.goto.borrow().is_some() {
            behavior_update_slide_strafe_burst(self, direction);
        }
    }
}

impl IRequestCallback for DockBehavior {
    fn dock_response(&self, r#type: ShipRequest, response: DockHostResponse, port: i32) -> bool {
        let mut keep = false;
        if r#type == ShipRequest::Dock {
            if response != DockHostResponse::DockInUse {
                self.dock_index.set(port);
                if self.target.get().is_some() && port != -1 {
                    self.get_dock_points();
                    let target_type = self.dock_target_type.get();
                    self.set_dock_state(
                        if target_type == ObjectType::JumpHole
                            || target_type == ObjectType::JumpGate
                        {
                            DockStep::EntryHardpoint
                        } else {
                            DockStep::EntryPoint
                        },
                    );
                } else {
                    self.set_dock_state(DockStep::Failed);
                    self.requested.set(false);
                }
            } else {
                keep = true;
            }
        } else if r#type == ShipRequest::Lane {
            if response == DockHostResponse::ProceedDock {
                if port != -1 {
                    self.port_radius.set(16.0);
                    self.set_dock_state(DockStep::EntryHardpoint);
                } else {
                    self.set_dock_state(DockStep::Failed);
                    self.requested.set(false);
                }
            } else if response == DockHostResponse::AccessDenied {
                self.set_dock_state(DockStep::Failed);
                self.requested.set(false);
            }
        }
        keep
    }
}

#[derive(Default)]
pub struct DockBehaviorWaypoint {
    pub this: Weak<Self>,
    pub position: Cell<Vector>,
    pub orientation: Cell<Matrix3>,
}

impl DockBehaviorWaypoint {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            position: Cell::new(Default::default()),
            orientation: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
