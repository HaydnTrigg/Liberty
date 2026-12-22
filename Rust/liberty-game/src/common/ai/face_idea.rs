use crate::common::BaseWatcher;
use crate::common::SpaceObject;
use crate::common::Watcher;
use crate::common::ai::BaseIdea;
use crate::common::ai::BaseIdeaBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::FaceMode;
use crate::common::ai::IdeaStatus;
use crate::common::ai::PilotState;
use crate::common::ai::SteeringMode;
use crate::common::ai::TurnHelper;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct FaceIdea {
    pub this: Weak<Self>,
    pub base: BaseIdeaBase,
    pub target: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub position: Cell<Vector>,
    pub direction: Cell<Vector>,
    pub orientation: Cell<Matrix3>,
    pub turn_throttle: Cell<Vector>,
    pub tolerance: Cell<f32>,
    pub max_throttle: Cell<f32>,
    pub ease_angle: f32,
    pub face_mode: Cell<FaceMode>,
    pub remaining_angle: Cell<f32>,
    pub has_up_direction: Cell<bool>,
    pub up_direction: Cell<Vector>,
}

impl FaceIdea {
    pub const TURN_TIME_LIMIT: f32 = 1000.0;
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        pilot: &Rc<PilotState>,
        manager: &Rc<BehaviorManager>,
    ) -> Rc<Self> {
        let target = Watcher::new(None);
        target.set_t(None);
        let speed = TurnHelper::get_turn_speed(Some(owner), 1.0, 0.0);
        let ease_angle = TurnHelper::get_angular_distance_traveled(
            Some(owner),
            0.0,
            0.0,
            speed,
            FaceIdea::TURN_TIME_LIMIT,
        );
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BaseIdeaBase::new(owner.clone(), pilot.clone(), manager.clone()),
            target,
            position: Cell::new(Vector::default()),
            direction: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            orientation: Cell::new(Matrix3::default()),
            turn_throttle: Cell::new(Vector::default()),
            tolerance: Cell::new(MathConstants::PI / 32.0),
            max_throttle: Cell::new(1.0),
            ease_angle,
            face_mode: Cell::new(FaceMode::None),
            remaining_angle: Cell::new(MathConstants::PI),
            has_up_direction: Cell::new(false),
            up_direction: Cell::new(Vector::default()),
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
    pub fn face_object(&self, target: Option<&Rc<dyn SpaceObject>>) {
        if let Some(target) = target {
            self.face_mode.set(FaceMode::Object);
            self.target.set_t(Some(target));
        } else {
            self.face_mode.set(FaceMode::None);
            self.target.set_t(None);
        }
    }
    pub fn face_position(&self, position: Vector) {
        self.face_mode.set(FaceMode::Point);
        self.position.set(position);
    }
    pub fn face_direction(&self, direction: Vector) {
        self.face_mode.set(FaceMode::Direction);
        self.direction.set(direction);
    }
    pub fn face_orientation(&self, orientation: Matrix3) {
        self.face_mode.set(FaceMode::Orientation);
        self.orientation.set(orientation);
    }
    pub fn turn(&self, turn_throttle: Vector) {
        self.face_mode.set(FaceMode::Turn);
        self.turn_throttle.set(turn_throttle);
    }
    pub fn set_speed_limit(&self, speed: f32) {
        self.max_throttle
            .set(TurnHelper::get_projected_turn_throttle(
                Some(&self.base.owner()),
                speed,
            ));
    }
    pub fn set_up_direction(&self, up_direction: Vector) {
        if up_direction.x == 0.0 && up_direction.y == 0.0 && up_direction.z == 0.0 {
            self.has_up_direction.set(false);
        } else {
            self.has_up_direction.set(true);
            self.up_direction.set(up_direction);
        }
    }
    pub fn set_throttle(&self, throttle: f32) {
        self.max_throttle.set(throttle);
    }
    fn orientation_toward(&self, toward: Vector) -> Matrix3 {
        let pilot = &self.base.pilot;
        if pilot.thrust().get_level_status() {
            TurnHelper::get_level_orientation(
                pilot.own_ship.get_orientation(),
                toward,
                self.base.manager().get_ship_up_direction(),
            )
        } else {
            TurnHelper::get_orientation_orientation_direction_up_direction(
                pilot.own_ship.get_orientation(),
                toward,
                None,
            )
        }
    }
}

impl BaseIdea for FaceIdea {
    fn base_idea_base(&self) -> &BaseIdeaBase {
        &self.base
    }
    fn base_idea_rc(&self) -> Rc<dyn BaseIdea> {
        self.rc()
    }
    fn update(&self, _delta_time: f32) -> IdeaStatus {
        let pilot = &self.base.pilot;
        let manager = self.base.manager();
        let avoid = manager.pathfind_manager.steering_goal.clone();
        let mut throttle;
        let mut target_orientation;
        match self.face_mode.get() {
            FaceMode::None => {
                return IdeaStatus::Failed;
            }
            FaceMode::Object => {
                if self.target.get().is_none() {
                    return IdeaStatus::Blocked;
                }
                let to_target = TurnHelper::get_center(self.target.get().as_ref())
                    - pilot.own_ship.get_center();
                target_orientation = self.orientation_toward(to_target);
            }
            FaceMode::Point => {
                let to_position = self.position.get() - pilot.own_ship.get_center();
                target_orientation = self.orientation_toward(to_position);
            }
            FaceMode::Direction => {
                target_orientation = self.orientation_toward(self.direction.get());
            }
            FaceMode::Orientation => {
                target_orientation = self.orientation.get();
            }
            FaceMode::Turn => {
                target_orientation = pilot.own_ship.get_orientation();
                let turn_throttle = self.turn_throttle.get();
                if pilot.own_ship.is_player()
                    && !(manager.get_camera_level_status() && pilot.thrust().get_level_status())
                {
                    throttle = TurnHelper::rotate(
                        pilot.own_ship.get_orientation(),
                        turn_throttle.x,
                        turn_throttle.y,
                        turn_throttle.z,
                    );
                } else {
                    throttle = turn_throttle;
                    TurnHelper::add_roll(
                        &pilot.own_ship,
                        manager.get_ship_up_direction(),
                        &mut target_orientation,
                        &mut throttle,
                        false,
                    );
                }
                pilot.thrust().set_axis_throttle(throttle);
                return IdeaStatus::Running;
            }
        }

        if avoid.mode.get() == SteeringMode::Point {
            let to_avoid_point = avoid.point.get() - pilot.own_ship.get_center();
            target_orientation = self.orientation_toward(to_avoid_point);
        }
        if pilot.own_ship.is_player() {
            manager.level_ship_up(true);
        }
        let (angular_throttle, remaining_angle) =
            TurnHelper::get_angular_throttle(pilot.own_ship.get_orientation(), target_orientation);
        throttle = angular_throttle;
        self.remaining_angle.set(remaining_angle);
        if (pilot.own_ship.is_player()
            && manager.get_camera_level_status()
            && pilot.thrust().get_level_status())
            || !pilot.own_ship.is_player()
        {
            TurnHelper::add_roll(
                &pilot.own_ship,
                manager.get_ship_up_direction(),
                &mut target_orientation,
                &mut throttle,
                true,
            );
        }

        let owner = self.base.owner();
        match self.target.get() {
            Some(target) if TurnHelper::get_current_speed(Some(&target)) as f64 > 1.0 => {
                let center = pilot.own_ship.get_center();
                let target_direction =
                    TurnHelper::normalized(TurnHelper::get_center(Some(&target)) - center);
                let ahead = TurnHelper::normalized(
                    TurnHelper::get_center(Some(&target)) + target.get_velocity() - center,
                );
                let target_angular_speed =
                    (TurnHelper::clamped_dot(target_direction, ahead) as f64).acos() as f32;
                throttle = TurnHelper::get_turn_throttle(
                    Some(&owner),
                    throttle,
                    target_orientation,
                    target_angular_speed,
                    0.35,
                    true,
                );
            }
            _ => {
                throttle = TurnHelper::get_turn_throttle(
                    Some(&owner),
                    throttle,
                    target_orientation,
                    0.0,
                    self.ease_angle,
                    true,
                );
            }
        }
        let throttle_squared = Vector::dot(throttle, throttle);
        let max_throttle = self.max_throttle.get();
        if throttle_squared > max_throttle * max_throttle {
            throttle *= 1.0 / (throttle_squared as f64).sqrt() as f32;
            throttle = max_throttle * throttle;
        }
        if self.has_up_direction.get() {
            let up_direction = self.up_direction.get();
            throttle += TurnHelper::rotate(
                pilot.own_ship.get_orientation(),
                up_direction.x,
                up_direction.y,
                up_direction.z,
            );
        }
        self.has_up_direction.set(false);
        pilot.thrust().set_axis_throttle(throttle);
        if self.remaining_angle.get() < self.tolerance.get() {
            IdeaStatus::Done
        } else {
            IdeaStatus::Running
        }
    }
    fn stop(&self) {
        self.base
            .pilot
            .thrust()
            .set_axis_throttle(Vector::new(0.0, 0.0, 0.0));
    }
}
