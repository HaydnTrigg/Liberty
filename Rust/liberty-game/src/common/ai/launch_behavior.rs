use crate::common::BaseWatcher;
use crate::common::Csys;
use crate::common::EvaluateResult;
use crate::common::ObjectResult;
use crate::common::SpaceObject;
use crate::common::SystemId;
use crate::common::TerminalType;
use crate::common::ThrottleType;
use crate::common::Watcher;
use crate::common::ai::ArrivalStyle;
use crate::common::ai::BaseIdea;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::BehaviorType;
use crate::common::ai::FaceIdea;
use crate::common::ai::IdeaStatus;
use crate::common::ai::LaunchStep;
use crate::common::ai::MoveEngine;
use crate::common::ai::MoveIdea;
use crate::common::ai::PilotState;
use crate::common::ai::TurnHelper;
use crate::common::ai::behavior_activate;
use crate::common::ai::behavior_deactivate;
use crate::common::ai::behavior_destruct;
use crate::server::ShipAiLaunchDirective;
use crate::server::ShipAiOperation;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LaunchBehavior {
    pub this: Weak<Self>,
    pub base: BehaviorBase,
    pub r#move: Rc<MoveIdea>,
    pub face: Rc<FaceIdea>,
    pub launch_state: Cell<LaunchStep>,
    pub launch_object: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub system_id: Cell<SystemId>,
    pub port: Cell<i32>,
    pub aligned: Cell<bool>,
    pub wait_time: f32,
    pub wait_timer: Cell<f32>,
    pub elapsed_time: Cell<f32>,
    pub max_time: f32,
    pub mount_offset: Cell<Vector>,
    pub outer: Rc<Csys>,
    pub middle: Rc<Csys>,
    pub inner: Rc<Csys>,
    pub first_leg_speed_limit: f32,
    pub half_throttle_out: Cell<bool>,
    pub turn_around: Cell<bool>,
}

impl LaunchBehavior {
    const GIVE_UP_PORT: i32 = -2;
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        let launch_object = Watcher::new(None);
        let outer = Csys::new();
        let middle = Csys::new();
        let inner = Csys::new();
        let base = BehaviorBase::new(owner.clone(), manager.clone(), pilot.clone());
        let r#move = MoveIdea::new(owner, pilot, manager);
        r#move.set_engine_mode(MoveEngine::Main);
        let face = FaceIdea::new(owner, pilot, manager);
        let max_time = if pilot.own_ship.is_player() {
            15.0
        } else {
            60.0
        };
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            r#move,
            face,
            launch_state: Cell::new(LaunchStep::default()),
            launch_object,
            system_id: Cell::new(SystemId::default()),
            port: Cell::new(0),
            aligned: Cell::new(false),
            wait_time: 3.5,
            wait_timer: Cell::new(0.0),
            elapsed_time: Cell::new(0.0),
            max_time,
            mount_offset: Cell::new(Vector::default()),
            outer,
            middle,
            inner,
            first_leg_speed_limit: 15.0,
            half_throttle_out: Cell::new(false),
            turn_around: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn follow_port(&self) -> bool {
        let port = self.port.get();
        if port >= 0 {
            self.read_dock_path();
            self.launch_state.set(LaunchStep::FirstLeg);
        } else if port == -1 {
            self.launch_state.set(LaunchStep::ReadPath);
        } else if port == Self::GIVE_UP_PORT {
            self.deactivate();
            return false;
        }
        true
    }
    pub fn read_dock_path(&self) {
        let Some(launch_object) = self.launch_object.get() else {
            return;
        };

        let mut r#type = TerminalType::None;
        let mut first = Transform::identity();
        let mut second = Transform::identity();
        let mut third = Transform::identity();
        let mut radius = 0.0f32;
        launch_object.get_dock_hardpoints(
            self.port.get(),
            &mut r#type,
            &mut first,
            &mut second,
            &mut third,
            &mut radius,
        );
        self.inner.position.set(first.translation);
        self.inner.orientation.set(first.orientation);
        self.middle.position.set(second.translation);
        self.middle.orientation.set(second.orientation);
        self.outer.position.set(third.translation);
        self.outer.orientation.set(third.orientation);

        let first_leg =
            TurnHelper::normalized(self.middle.position.get() - self.inner.position.get());
        let second_leg =
            TurnHelper::normalized(self.outer.position.get() - self.middle.position.get());
        let straight = TurnHelper::clamped_dot(first_leg, second_leg);
        let facing = TurnHelper::clamped_dot(self.middle.orientation.get().get_k(), first_leg);
        let sum = TurnHelper::normalized(
            self.inner.orientation.get().get_k()
                + self.middle.orientation.get().get_k()
                + self.outer.orientation.get().get_k(),
        );
        let along = TurnHelper::clamped_dot(first_leg, sum);
        self.aligned
            .set(straight as f64 > 0.999 && facing as f64 > 0.99 && along as f64 > 0.9999);

        match r#type {
            TerminalType::Berth
            | TerminalType::Ring
            | TerminalType::Jump
            | TerminalType::Airlock => {
                if r#type == TerminalType::Berth {
                    self.half_throttle_out.set(true);
                }
                for frame in [&self.inner, &self.middle, &self.outer] {
                    let mut orientation = frame.orientation.get();
                    orientation.y_rotate_right(MathConstants::PI);
                    frame.orientation.set(orientation);
                }
            }
            TerminalType::Unnamed
            | TerminalType::MoorSmall
            | TerminalType::MoorMedium
            | TerminalType::MoorLarge => {
                self.aligned.set(false);
                self.turn_around.set(true);
            }
            TerminalType::None => {}
        }
    }
}

impl Behavior for LaunchBehavior {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        let mut status = if self.directed() {
            EvaluateResult::Required
        } else {
            EvaluateResult::Refused
        };
        let result = self.base.result.get();
        if result == BehaviorStatus::Finished || result == BehaviorStatus::Failed {
            status = EvaluateResult::Refused;
        }
        status
    }
    fn update(&self) -> BehaviorStatus {
        let pilot = &self.base.pilot;
        let manager = self.base.manager();
        let delta_time = self.base.delta_time.get();
        let set_result = |status: BehaviorStatus| {
            self.base.result.set(status);
            status
        };
        let Some(launch_object) = self.launch_object.get() else {
            return set_result(BehaviorStatus::Failed);
        };
        if self.system_id.get() != manager.required_database().required_system().get_id() {
            return set_result(BehaviorStatus::Finished);
        }
        if self.elapsed_time.get() > self.max_time {
            return set_result(BehaviorStatus::Failed);
        }

        self.elapsed_time.set(self.elapsed_time.get() + delta_time);
        match self.launch_state.get() {
            LaunchStep::Wait => {
                if self.wait_timer.get() > self.wait_time {
                    self.launch_state.set(LaunchStep::ReadPath);
                }
                self.wait_timer.set(self.wait_timer.get() + delta_time);
            }
            LaunchStep::ReadPath => {
                let mut first = Transform::identity();
                let mut second = Transform::identity();
                let mut third = Transform::identity();
                let mut r#type = TerminalType::None;
                let mut radius = 0.0f32;
                launch_object.get_dock_hardpoints(
                    self.port.get(),
                    &mut r#type,
                    &mut first,
                    &mut second,
                    &mut third,
                    &mut radius,
                );
                self.inner.position.set(first.translation);
                self.inner.orientation.set(first.orientation);
                self.middle.position.set(second.translation);
                self.middle.orientation.set(second.orientation);
                self.outer.position.set(third.translation);
                self.outer.orientation.set(third.orientation);

                let mut mount_position = Vector::default();
                let mut mount_orientation = Matrix3::default();
                if self.base.owner().get_hardpoint_orientation(
                    Some("hpmount"),
                    &mut mount_position,
                    &mut mount_orientation,
                ) == ObjectResult::Ok
                {
                    self.mount_offset.set(Matrix3::transpose_multiply(
                        pilot.own_ship.get_orientation(),
                        mount_position - pilot.own_ship.get_center(),
                    ));
                    self.r#move.set_approach(self.mount_offset.get());
                }
                self.launch_state.set(LaunchStep::FollowPort);
                if !self.follow_port() {
                    return set_result(BehaviorStatus::Failed);
                }
            }
            LaunchStep::FollowPort => {
                if !self.follow_port() {
                    return set_result(BehaviorStatus::Failed);
                }
            }
            LaunchStep::FirstLeg => {
                if self.aligned.get() {
                    self.r#move.arrive_distance.set(25.0);
                    self.r#move.set_engine_mode(MoveEngine::Main);
                    self.launch_state.set(LaunchStep::SecondLeg);
                } else {
                    self.face.face_orientation(self.middle.orientation.get());
                    self.face.update(delta_time);
                    self.r#move.set_target_position(self.middle.position.get());
                    self.r#move.arrive_distance.set(5.0);
                    self.r#move.set_engine_mode(MoveEngine::Nudge);
                    self.r#move.set_speed_limit(self.first_leg_speed_limit);
                    self.r#move.arrival_style.set(ArrivalStyle::KeepMoving);
                    if self.r#move.update(delta_time) == IdeaStatus::Done {
                        self.r#move.arrive_distance.set(15.0);
                        self.launch_state.set(LaunchStep::SecondLeg);
                    }
                }
            }
            LaunchStep::SecondLeg => {
                self.face.face_orientation(self.outer.orientation.get());
                self.face.update(delta_time);
                self.r#move.set_target_position(self.outer.position.get());
                self.r#move.arrival_style.set(ArrivalStyle::KeepMoving);
                let result = self.r#move.update(delta_time);
                let second_leg = self.outer.position.get() - self.middle.position.get();
                let past_outer = pilot.own_ship.get_center() - self.outer.position.get();
                if result == IdeaStatus::Done || Vector::dot(past_outer, second_leg) > 0.0 {
                    self.r#move.stop();
                    pilot.weapons.enable_shield(true);
                    if self.half_throttle_out.get() {
                        pilot.thrust().set_throttle(0.5, ThrottleType::Engine);
                    }
                    if self.turn_around.get() {
                        let mut orientation = self.outer.orientation.get();
                        orientation.y_rotate_right(MathConstants::PI);
                        self.outer.orientation.set(orientation);
                        self.launch_state.set(LaunchStep::TurnAround);
                    } else {
                        self.set_finished(true);
                        self.set_directed(false);
                        return set_result(BehaviorStatus::Finished);
                    }
                }
            }
            LaunchStep::TurnAround => {
                self.face.tolerance.set(MathConstants::PI / 8.0);
                self.face.face_orientation(self.outer.orientation.get());
                if self.face.update(delta_time) == IdeaStatus::Done {
                    self.set_finished(true);
                    self.set_directed(false);
                    return set_result(BehaviorStatus::Finished);
                }
            }
            LaunchStep::None => {}
        }
        set_result(BehaviorStatus::Committed)
    }
    fn set_directive(&self, directive: &Rc<dyn ShipAiOperation>) -> bool {
        let launch = (directive.clone() as Rc<dyn Any>)
            .downcast::<ShipAiLaunchDirective>()
            .unwrap_or_else(|_| panic!("Unable to cast the directive to ShipAi.LaunchDirective."));
        self.launch_object.set_t(
            self.base
                .pilot
                .surroundings
                .find(launch.target.get())
                .as_ref(),
        );
        self.port.set(launch.index.get());
        if self.launch_object.get().is_some() {
            self.set_directed(true);
            self.base.result.set(BehaviorStatus::Running);
            return true;
        }
        self.set_directed(false);
        false
    }
    fn destruct(&self) {
        self.launch_object.delete();
        self.face.delete();
        self.r#move.delete();
        behavior_destruct(self);
    }
    fn activate(&self) {
        behavior_activate(self);
        self.system_id.set(
            self.base
                .manager()
                .required_database()
                .required_system()
                .get_id(),
        );
        self.base.pilot.weapons.enable_shield(false);
        self.launch_state.set(LaunchStep::Wait);
        self.aligned.set(false);
        self.wait_timer.set(0.0);
        self.elapsed_time.set(0.0);
        self.set_avoidance(false);
    }
    fn deactivate(&self) {
        self.r#move.stop();
        self.face.stop();
        behavior_deactivate(self);
        self.base.pilot.weapons.enable_shield(true);
        self.set_avoidance(true);
        self.set_finished(true);
        self.set_directed(false);
        self.base
            .manager()
            .set_behavior_result(BehaviorType::Launch);
    }
}
