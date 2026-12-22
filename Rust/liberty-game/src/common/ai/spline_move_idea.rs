use crate::common::CatmullRomSplineSegment;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::SpaceObject;
use crate::common::ai::ArrivalStyle;
use crate::common::ai::BaseIdea;
use crate::common::ai::BaseIdeaBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::FaceIdea;
use crate::common::ai::IdeaStatus;
use crate::common::ai::MoveEngine;
use crate::common::ai::MoveIdea;
use crate::common::ai::PilotState;
use crate::common::ai::SpeedLimit;
use crate::common::ai::TurnHelper;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SplineMoveIdea {
    pub this: Weak<Self>,
    pub base: BaseIdeaBase,
    pub r#move: Rc<MoveIdea>,
    pub face: Rc<FaceIdea>,
    pub spline: RefCell<Option<Rc<CatmullRomSplineSegment>>>,
    pub cruise_engine: Cell<bool>,
    pub throttle: Cell<f32>,
    pub end_arrival_style: Cell<ArrivalStyle>,
    pub top_speed: Cell<f32>,
    pub stop_distance: Cell<f32>,
    pub spline_length: Cell<f32>,
    pub search_step: f32,
    pub arrive_distance: f32,
    pub spline_parameter: Cell<f32>,
}

impl SplineMoveIdea {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        pilot: &Rc<PilotState>,
        manager: &Rc<BehaviorManager>,
    ) -> Rc<Self> {
        let r#move = MoveIdea::new(owner, pilot, manager);
        let face = FaceIdea::new(owner, pilot, manager);
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BaseIdeaBase::new(owner.clone(), pilot.clone(), manager.clone()),
            r#move,
            face,
            spline: RefCell::new(None),
            cruise_engine: Cell::new(false),
            throttle: Cell::new(1.0),
            end_arrival_style: Cell::new(ArrivalStyle::Brake),
            top_speed: Cell::new(0.0),
            stop_distance: Cell::new(0.0),
            spline_length: Cell::new(0.0),
            search_step: 10.0,
            arrive_distance: 50.0,
            spline_parameter: Cell::new(0.0),
        });
        this.set_target_object(ObjectId::none());
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.face.delete();
        self.r#move.delete();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn start(&self, spline: Rc<CatmullRomSplineSegment>) {
        self.r#move.arrive_distance.set(self.arrive_distance);
        *self.spline.borrow_mut() = Some(spline.clone());
        self.r#move.arrival_style.set(ArrivalStyle::KeepMoving);
        self.r#move.engine_kill_on_turn.set(false);
        let owner = self.base.owner();
        self.top_speed.set(TurnHelper::get_speed(
            Some(&owner),
            1.0,
            MotionEstimateThrustEquipType::Normal,
        ));
        self.stop_distance.set(TurnHelper::get_stop_distance(
            Some(&owner),
            self.top_speed.get(),
        ));
        self.spline_length.set(spline.get_spline_length());
    }
    pub fn get_remaining_turn_angle(&self) -> f32 {
        self.face.remaining_angle.get()
    }
    pub fn set_cruise_engine(&self, cruise_engine: bool) {
        self.cruise_engine.set(cruise_engine);
        self.r#move.set_engine_mode(if cruise_engine {
            MoveEngine::Cruise
        } else {
            MoveEngine::Main
        });
    }
    pub fn set_throttle(&self, throttle: f32) {
        self.throttle.set(throttle);
    }
    pub fn set_speed_limit(&self, speed: f32) {
        self.throttle.set(TurnHelper::get_projected_throttle(
            Some(&self.base.owner()),
            speed,
            MotionEstimateThrustEquipType::Normal,
        ));
    }
}

impl BaseIdea for SplineMoveIdea {
    fn base_idea_base(&self) -> &BaseIdeaBase {
        &self.base
    }
    fn base_idea_rc(&self) -> Rc<dyn BaseIdea> {
        self.rc()
    }
    fn update(&self, delta_time: f32) -> IdeaStatus {
        let Some(spline) = self.spline.borrow().clone() else {
            return IdeaStatus::Failed;
        };
        let pilot = &self.base.pilot;
        let owner = self.base.owner();

        let limit = SpeedLimit::new();
        if pilot.formation.get_speed_limit(&limit) {
            self.r#move.set_throttle(limit.throttle.get());
        }

        let position = pilot.own_ship.get_center();
        let current_parameter = spline.find_fraction_near_point(
            position,
            self.spline_parameter.get(),
            self.search_step / self.spline_length.get(),
        );
        self.spline_parameter.set(current_parameter);
        let velocity = owner.get_velocity();
        let direction = if velocity.magnitude() < 1.0 {
            pilot.own_ship.get_heading()
        } else {
            TurnHelper::normalized(velocity)
        };
        let look_ahead = direction * self.stop_distance.get() + position;
        let look_ahead_parameter = spline.find_fraction_near_point(
            look_ahead,
            current_parameter,
            self.search_step / self.spline_length.get(),
        );

        let mut throttle = 1.0f32;
        let next_point;
        if !self.cruise_engine.get() {
            next_point = spline.calculate_spline_vector(
                (pilot.own_ship.get_radius() + 50.0) / self.spline_length.get()
                    + look_ahead_parameter,
            );
            let to_next = next_point - look_ahead;
            let mut bend_factor;
            if to_next.magnitude() < 0.9999 {
                bend_factor = 1.0;
            } else {
                bend_factor = TurnHelper::clamped_dot(TurnHelper::normalized(to_next), direction);
                if bend_factor < 0.1 {
                    bend_factor = 0.1;
                }
            }
            let speed =
                TurnHelper::get_coast_speed(Some(&owner), bend_factor * self.stop_distance.get());
            throttle = TurnHelper::get_projected_throttle(
                Some(&owner),
                speed,
                MotionEstimateThrustEquipType::Normal,
            );
        } else {
            next_point = spline.calculate_spline_vector(
                (pilot.own_ship.get_radius() + 200.0) / self.spline_length.get()
                    + look_ahead_parameter,
            );
            self.r#move.set_engine_mode(MoveEngine::Cruise);
        }
        if throttle >= limit.throttle.get() {
            throttle = limit.throttle.get();
        }
        if throttle > self.throttle.get() {
            throttle = self.throttle.get();
        }
        self.r#move.set_throttle(throttle);
        self.r#move.set_thrust_angle(MathConstants::PI);
        let point2 = spline.points.borrow()[2];
        self.r#move.set_target_position(point2);
        self.r#move
            .base
            .manager()
            .pathfind_manager
            .obstacle_types
            .set(ObjectTypeSet::create(&[
                ObjectType::Satellite,
                ObjectType::MissionSatellite,
                ObjectType::Fighter,
                ObjectType::Freighter,
                ObjectType::Loot,
                ObjectType::Asteroid,
            ]));
        let move_result = self.r#move.update(delta_time);
        if (look_ahead_parameter as f64) < 1.0 {
            self.face.face_position(next_point);
        } else {
            let points = spline.points.borrow().clone();
            self.face.face_direction(points[3] - points[2]);
        }
        self.face.update(delta_time);
        if move_result == IdeaStatus::Done || current_parameter as f64 > 1.0 {
            let points = spline.points.borrow().clone();
            let exit_direction = TurnHelper::normalized(points[3] - points[2]);
            let back_distance = -self.arrive_distance - 1.0;
            if TurnHelper::is_clear(
                Vector::new(
                    exit_direction.x * back_distance,
                    exit_direction.y * back_distance,
                    exit_direction.z * back_distance,
                ) + points[2],
                Some(&owner),
                0.0,
            ) {
                self.r#move.arrival_style.set(self.end_arrival_style.get());
                self.stop();
                return IdeaStatus::Done;
            }
        }
        IdeaStatus::Running
    }
    fn stop(&self) {
        self.set_target_object(ObjectId::none());
        self.r#move.stop();
        self.face.stop();
        self.base
            .pilot
            .thrust()
            .set_nudge_vector(Vector::new(0.0, 0.0, 0.0));
        self.spline_parameter.set(0.0);
    }
}
