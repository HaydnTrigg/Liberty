use crate::common::BaseWatcher;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::ObjectId;
use crate::common::SpaceObject;
use crate::common::ThrottleType;
use crate::common::Watcher;
use crate::common::ai::ArrivalStyle;
use crate::common::ai::BaseIdea;
use crate::common::ai::BaseIdeaBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::IdeaStatus;
use crate::common::ai::MoveEngine;
use crate::common::ai::MoveTargetType;
use crate::common::ai::PilotState;
use crate::common::ai::SteeringKind;
use crate::common::ai::SteeringMode;
use crate::common::ai::TurnHelper;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MoveIdea {
    pub this: Weak<Self>,
    pub base: BaseIdeaBase,
    pub target: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub position: Cell<Vector>,
    pub direction: Cell<Vector>,
    pub engine_mode: Cell<MoveEngine>,
    pub thrust_angle: Cell<f32>,
    pub arrive_distance: Cell<f32>,
    pub throttle: Cell<f32>,
    pub arrival_style: Cell<ArrivalStyle>,
    pub target_type: Cell<MoveTargetType>,
    pub approach: Cell<Vector>,
    pub engine_kill_on_turn: Cell<bool>,
    pub max_speed: f32,
    pub max_turn_speed: f32,
}

impl MoveIdea {
    pub const CRUISE_STOP_TIME: f32 = 3.0;
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        pilot: &Rc<PilotState>,
        manager: &Rc<BehaviorManager>,
    ) -> Rc<Self> {
        let target = Watcher::new(None);
        target.set_t(None);
        let max_turn_speed = owner.get_angular_speed_xy(0.0, 1.0);
        let max_speed = owner.get_speed(1.0, MotionEstimateThrustEquipType::Normal);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BaseIdeaBase::new(owner.clone(), pilot.clone(), manager.clone()),
            target,
            position: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            direction: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            engine_mode: Cell::new(MoveEngine::Main),
            thrust_angle: Cell::new(MathConstants::PI),
            arrive_distance: Cell::new(200.0),
            throttle: Cell::new(1.0),
            arrival_style: Cell::new(ArrivalStyle::Brake),
            target_type: Cell::new(MoveTargetType::None),
            approach: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            engine_kill_on_turn: Cell::new(true),
            max_speed,
            max_turn_speed,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.target.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    fn required_target(&self) -> Rc<dyn SpaceObject> {
        self.target.get().expect("The move has no target.")
    }
    pub fn set_target(&self, target: Option<&Rc<dyn SpaceObject>>) {
        let pathfind = self.base.manager().pathfind_manager.clone();
        if let Some(target) = target {
            self.target_type.set(MoveTargetType::Object);
            self.target.set_t(Some(target));
            self.set_target_object(target.get_id());
            pathfind.goal_position.set(target.get_position());
        } else {
            self.target_type.set(MoveTargetType::None);
            self.target.set_t(None);
            self.set_target_object(ObjectId::none());
            pathfind.goal_position.set(Vector::new(0.0, 0.0, 0.0));
        }
    }
    pub fn set_target_position(&self, position: Vector) {
        self.target_type.set(MoveTargetType::Point);
        self.position.set(position);
        self.base
            .manager()
            .pathfind_manager
            .goal_position
            .set(self.position.get());
    }
    pub fn set_direction(&self, direction: Vector) {
        self.target_type.set(MoveTargetType::Direction);
        let mut direction = direction;
        direction.normalize();
        self.direction.set(direction);
    }
    pub fn set_direction_orientation(&self, orientation: Matrix3) {
        self.set_direction(-orientation.get_k());
    }
    pub fn set_engine_mode(&self, engine_mode: MoveEngine) {
        let current = self.engine_mode.get();
        if current != engine_mode {
            if current == MoveEngine::Cruise {
                self.base
                    .pilot
                    .thrust()
                    .set_throttle(0.0, ThrottleType::Cruise);
            } else if current == MoveEngine::Main && engine_mode != MoveEngine::Cruise {
                self.base
                    .pilot
                    .thrust()
                    .set_throttle(0.0, ThrottleType::Engine);
            } else if current == MoveEngine::Nudge {
                self.base
                    .pilot
                    .thrust()
                    .set_nudge_vector(Vector::new(0.0, 0.0, 0.0));
            }
        }
        self.engine_mode.set(engine_mode);
    }
    pub fn set_speed_limit(&self, speed: f32) {
        let mut thrust_type = MotionEstimateThrustEquipType::Normal;
        if self.engine_mode.get() == MoveEngine::Nudge {
            thrust_type = MotionEstimateThrustEquipType::Nudge;
        } else if self.engine_mode.get() == MoveEngine::Cruise {
            thrust_type = MotionEstimateThrustEquipType::Cruise;
        }
        self.throttle.set(TurnHelper::get_projected_throttle(
            Some(&self.base.owner()),
            speed,
            thrust_type,
        ));
    }
    pub fn set_approach(&self, offset: Vector) {
        self.approach.set(offset);
    }
    pub fn set_thrust_angle(&self, angle: f32) {
        self.thrust_angle.set(angle);
    }
    pub fn set_throttle(&self, throttle: f32) {
        self.throttle.set(throttle);
    }
}

impl BaseIdea for MoveIdea {
    fn base_idea_base(&self) -> &BaseIdeaBase {
        &self.base
    }
    fn base_idea_rc(&self) -> Rc<dyn BaseIdea> {
        self.rc()
    }
    fn update(&self, _delta_time: f32) -> IdeaStatus {
        let pilot = &self.base.pilot;
        let owner = self.base.owner();
        let mut result = IdeaStatus::Running;
        let mut distance_squared = 1.7014117e38f32;
        let center = pilot.own_ship.get_center();
        let approach_position = pilot.own_ship.get_orientation() * self.approach.get() + center;
        match self.target_type.get() {
            MoveTargetType::Object => {
                let distance = TurnHelper::get_distance(&pilot.own_ship, &self.required_target());
                distance_squared = distance * distance;
            }
            MoveTargetType::Point => {
                distance_squared = (approach_position - self.position.get()).magnitude_squared();
            }
            _ => {}
        }
        if distance_squared < self.arrive_distance.get() * self.arrive_distance.get() {
            self.stop();
            return IdeaStatus::Done;
        }

        let avoid = self.base.manager().pathfind_manager.steering_goal.clone();
        let mut destination = Vector::new(0.0, 0.0, 0.0);
        let avoiding = avoid.mode.get() == SteeringMode::Point;
        if avoiding {
            destination = avoid.point.get();
        } else {
            match self.target_type.get() {
                MoveTargetType::Object => {
                    destination = TurnHelper::get_center(self.target.get().as_ref());
                }
                MoveTargetType::Point => {
                    destination = self.position.get();
                }
                MoveTargetType::Direction => {
                    destination = self.direction.get() * 10000.0 + approach_position;
                }
                _ => {}
            }
        }

        let cruise_stop_distance_squared = ((MoveIdea::CRUISE_STOP_TIME as f64 * 300.0)
            * (MoveIdea::CRUISE_STOP_TIME as f64 * 300.0))
            as f32;
        if self.engine_mode.get() == MoveEngine::Cruise
            && self.arrival_style.get() != ArrivalStyle::KeepMoving
            && distance_squared < cruise_stop_distance_squared
        {
            self.engine_mode.set(MoveEngine::Main);
        }

        let mut stop_distance = 0.0f32;
        match self.arrival_style.get() {
            ArrivalStyle::Brake => {
                stop_distance =
                    TurnHelper::get_stop_distance(Some(&owner), pilot.own_ship.get_speed());
            }
            ArrivalStyle::Coast => {
                stop_distance = TurnHelper::get_distance_traveled(
                    Some(&owner),
                    -1.0,
                    pilot.own_ship.get_speed(),
                    0.0,
                    if self.engine_mode.get() == MoveEngine::Nudge {
                        MotionEstimateThrustEquipType::Nudge
                    } else {
                        MotionEstimateThrustEquipType::Normal
                    },
                );
            }
            _ => {}
        }
        stop_distance *= 0.8;

        let mut engine_mode_this_frame = self.engine_mode.get();
        if avoiding && (avoid.kind.get() == SteeringKind::ProbeRays || avoid.throttle.get() < 1.0) {
            engine_mode_this_frame = MoveEngine::Main;
        }
        let range = stop_distance + self.arrive_distance.get();
        let close = distance_squared < range * range;

        let thrust = pilot.thrust();
        match engine_mode_this_frame {
            MoveEngine::Main => {
                if close && pilot.own_ship.get_speed() > 0.1 {
                    if self.arrival_style.get() == ArrivalStyle::Brake {
                        thrust.set_throttle(0.0, ThrottleType::Engine);
                        thrust.set_engine(true);
                    }
                } else if TurnHelper::get_angle_game_object_position(Some(&owner), destination)
                    < self.thrust_angle.get()
                {
                    let mut throttle = self.throttle.get();
                    if avoid.mode.get() != SteeringMode::None {
                        if avoid.throttle.get() < throttle {
                            throttle = avoid.throttle.get();
                        }
                    } else {
                        let approach_throttle = TurnHelper::get_approach_throttle(
                            &owner,
                            destination,
                            self.max_turn_speed,
                            self.max_speed,
                        );
                        if approach_throttle < throttle {
                            throttle = approach_throttle;
                        }
                    }
                    if !thrust.set_throttle(throttle, ThrottleType::Engine) {
                        result = IdeaStatus::Blocked;
                    }
                } else {
                    thrust.set_throttle(0.0, ThrottleType::Engine);
                    thrust.set_engine(!self.engine_kill_on_turn.get());
                }
            }
            MoveEngine::Nudge => {
                if close && pilot.own_ship.get_speed() as f64 > 0.1 {
                    thrust.set_nudge_vector(Vector::new(0.0, 0.0, 0.0));
                } else {
                    thrust.set_nudge_vector(
                        TurnHelper::normalized(destination - approach_position)
                            * self.throttle.get(),
                    );
                }
            }
            MoveEngine::Cruise => {
                if close && pilot.own_ship.get_speed() as f64 > 0.1 {
                    thrust.engage_cruise(false);
                    if self.arrival_style.get() == ArrivalStyle::Brake {
                        thrust.set_throttle(0.0, ThrottleType::Cruise);
                    }
                } else if TurnHelper::get_angle_game_object_position(Some(&owner), destination)
                    < self.thrust_angle.get()
                {
                    thrust.set_throttle(self.throttle.get(), ThrottleType::Cruise);
                } else {
                    thrust.engage_cruise(false);
                }
            }
        }
        result
    }
    fn stop(&self) {
        let thrust = self.base.pilot.thrust();
        thrust.set_nudge_vector(Vector::new(0.0, 0.0, 0.0));
        if self.engine_mode.get() != MoveEngine::Nudge
            && self.arrival_style.get() >= ArrivalStyle::Brake
            && self.arrival_style.get() <= ArrivalStyle::Coast
        {
            thrust.set_throttle(0.0, ThrottleType::Engine);
            thrust.set_throttle(0.0, ThrottleType::Cruise);
        }
        self.set_target_object(ObjectId::none());
        self.base
            .manager()
            .pathfind_manager
            .goal_position
            .set(Vector::new(0.0, 0.0, 0.0));
    }
}
