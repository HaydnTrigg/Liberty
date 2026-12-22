use crate::common::BaseWatcher;
use crate::common::MotionEstimateThrustEquipType;
use crate::common::SpaceObject;
use crate::common::ThrottleType;
use crate::common::Watcher;
use crate::common::ai::BaseIdea;
use crate::common::ai::BaseIdeaBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::IdeaStatus;
use crate::common::ai::PilotState;
use crate::common::ai::SteeringMode;
use crate::common::ai::TurnHelper;
use liberty_engine::mathematics::FastMath;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MatchThrottleIdea {
    pub this: Weak<Self>,
    pub base: BaseIdeaBase,
    pub target: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub offset: Cell<Vector>,
    pub follow_distance: Cell<f32>,
    pub correction_scale: Cell<f32>,
    pub throttle_correction: Cell<f32>,
    pub thrust_angle: Cell<f32>,
    pub match_cruise: Cell<bool>,
    pub keep_throttle: Cell<bool>,
    pub match_nudge: Cell<bool>,
    pub use_afterburner: Cell<bool>,
    pub cruise_to_catch_up: bool,
    pub catching_up: Cell<bool>,
    pub overshoot_distance: f32,
    pub overshoot_correction: f32,
    pub cruise_correction_scale: f32,
    pub engine_correction_scale: f32,
    pub correction_dead_zone: f32,
    pub catch_up_distance: Cell<f32>,
}

impl MatchThrottleIdea {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        pilot: &Rc<PilotState>,
        manager: &Rc<BehaviorManager>,
    ) -> Rc<Self> {
        let target = Watcher::new(None);
        target.set_t(None);
        let cruise_speed =
            TurnHelper::get_speed(Some(owner), 1.0, MotionEstimateThrustEquipType::Cruise);
        let cruise_correction_scale = TurnHelper::get_time_to_accelerate(
            Some(owner),
            0.0,
            cruise_speed,
            0.0,
            MotionEstimateThrustEquipType::Cruise,
        ) + 300.0;
        let speed = TurnHelper::get_speed(Some(owner), 1.0, MotionEstimateThrustEquipType::Normal);
        let engine_correction_scale = TurnHelper::get_time_to_accelerate(
            Some(owner),
            0.0,
            speed,
            0.0,
            MotionEstimateThrustEquipType::Normal,
        ) + 50.0;
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BaseIdeaBase::new(owner.clone(), pilot.clone(), manager.clone()),
            target,
            offset: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            follow_distance: Cell::new(0.0),
            correction_scale: Cell::new(0.0),
            throttle_correction: Cell::new(0.0),
            thrust_angle: Cell::new(MathConstants::PI / 4.0),
            match_cruise: Cell::new(true),
            keep_throttle: Cell::new(false),
            match_nudge: Cell::new(false),
            use_afterburner: Cell::new(false),
            cruise_to_catch_up: true,
            catching_up: Cell::new(false),
            overshoot_distance: -200.0,
            overshoot_correction: -0.5,
            cruise_correction_scale,
            engine_correction_scale,
            correction_dead_zone: 5.0,
            catch_up_distance: Cell::new(500.0),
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
    pub fn set_target(&self, target: &Rc<dyn SpaceObject>, offset: Vector) {
        self.target.set_t(Some(target));
        self.offset.set(offset);
        self.follow_distance.set(0.0);
        self.base
            .manager()
            .pathfind_manager
            .goal_position
            .set(target.get_position());
    }
    pub fn set_target_distance(&self, target: &Rc<dyn SpaceObject>, distance: f32) {
        self.target.set_t(Some(target));
        self.offset.set(Vector::new(0.0, 0.0, 0.0));
        self.follow_distance.set(distance);
        self.base
            .manager()
            .pathfind_manager
            .goal_position
            .set(target.get_position());
    }
    pub fn set_thrust_angle(&self, angle: f32) {
        self.thrust_angle.set(angle);
    }
}

impl BaseIdea for MatchThrottleIdea {
    fn base_idea_base(&self) -> &BaseIdeaBase {
        &self.base
    }
    fn base_idea_rc(&self) -> Rc<dyn BaseIdea> {
        self.rc()
    }
    fn update(&self, _delta_time: f32) -> IdeaStatus {
        self.catching_up.set(false);
        let Some(target) = self.target.get() else {
            return IdeaStatus::Failed;
        };
        let pilot = &self.base.pilot;
        let owner = self.base.owner();
        let thrust = pilot.thrust();

        let from_target = pilot.own_ship.get_center() - target.get_position();
        let distance_squared = from_target.magnitude_squared();
        let distance_to_target = FastMath::inverse_square_root(distance_squared) * distance_squared;
        let mut cruising = false;
        let mut charging = false;
        if self.match_cruise.get() {
            target.is_cruise_active_charging(&mut cruising, &mut charging);
        }
        let speed = target.get_velocity().magnitude();
        let own_speed = owner.get_velocity().magnitude();
        let throttle = TurnHelper::get_projected_throttle(
            Some(&owner),
            speed,
            if cruising && !charging {
                MotionEstimateThrustEquipType::Cruise
            } else {
                MotionEstimateThrustEquipType::Normal
            },
        );

        let mut to_goal;
        if self.follow_distance.get() > 0.0 {
            let target_center = TurnHelper::get_center(Some(&target));
            let mut range = self.follow_distance.get();
            if (distance_to_target as f64) < range as f64 * 0.95 {
                to_goal = Vector::new(0.0, 0.0, 0.0);
            } else {
                range += pilot.own_ship.get_radius() + TurnHelper::get_radius(&target);
                to_goal =
                    TurnHelper::normalized(pilot.own_ship.get_center() - target_center) * range;
                to_goal += target_center;
                to_goal -= pilot.own_ship.get_center();
            }
            self.offset.set(target_center);
        } else {
            to_goal = self.offset.get() - pilot.own_ship.get_center();
        }

        let heading = TurnHelper::get_heading(Some(&target));
        let mut corrected_throttle;
        let mut thrust_type;
        if Vector::dot(heading, pilot.own_ship.get_heading()) > 0.0
            || self.follow_distance.get() > 0.0
        {
            let dot = TurnHelper::clamped_dot(heading, TurnHelper::normalized(to_goal));
            let closing = dot * to_goal.magnitude();
            let equip_type;
            if cruising {
                equip_type = MotionEstimateThrustEquipType::Cruise;
                self.correction_scale.set(self.cruise_correction_scale);
            } else {
                equip_type = MotionEstimateThrustEquipType::Normal;
                self.correction_scale.set(self.engine_correction_scale);
            }
            self.throttle_correction.set(0.0);
            if (closing as f64).abs() > self.correction_dead_zone as f64 {
                self.throttle_correction
                    .set(closing / self.correction_scale.get());
                if speed as f64 > 0.01 && own_speed > speed && closing > 0.0 {
                    let time = TurnHelper::get_time_to_accelerate(
                        Some(&owner),
                        0.0,
                        own_speed,
                        speed,
                        equip_type,
                    );
                    self.correction_scale.set(TurnHelper::get_distance_traveled(
                        Some(&owner),
                        0.0,
                        own_speed,
                        time,
                        equip_type,
                    ));
                    if closing <= self.correction_scale.get()
                        && self.correction_scale.get() as f64 > 0.01
                    {
                        self.throttle_correction.set(0.0);
                    }
                }
                if closing < self.overshoot_distance {
                    self.throttle_correction.set(self.overshoot_correction);
                }
            }
            corrected_throttle = throttle + self.throttle_correction.get();
            if corrected_throttle < 0.0 {
                corrected_throttle = 0.0;
            }
        } else {
            corrected_throttle = 1.0;
        }

        if cruising {
            thrust_type = ThrottleType::Cruise;
            if throttle > 0.8 && corrected_throttle < 0.8 {
                corrected_throttle = 0.8;
            }
        } else {
            thrust_type = ThrottleType::Engine;
        }

        if TurnHelper::get_angle_game_object_position(Some(&owner), self.offset.get())
            > self.thrust_angle.get()
            && TurnHelper::get_clearance(&pilot.own_ship, self.offset.get()) > 200.0
        {
            thrust.set_throttle(
                if thrust_type == ThrottleType::Cruise {
                    corrected_throttle
                } else {
                    0.0
                },
                thrust_type,
            );
        } else {
            if self.cruise_to_catch_up && distance_to_target > self.catch_up_distance.get() {
                self.catching_up.set(true);
                corrected_throttle = 1.2;
                thrust_type = ThrottleType::Cruise;
            }
            if self.use_afterburner.get() || pilot.surroundings.afterburner_active() {
                if !pilot.own_ship.is_player() && thrust_type == ThrottleType::Engine {
                    thrust.engage_afterburner(corrected_throttle > 2.0);
                }
            } else {
                thrust.engage_afterburner(false);
            }
            thrust.set_throttle(corrected_throttle, thrust_type);
        }

        if self
            .base
            .manager()
            .pathfind_manager
            .steering_goal
            .mode
            .get()
            != SteeringMode::GiveWay
            && self.match_nudge.get()
        {
            let mut nudge = Vector::new(0.0, 0.0, 0.0);
            target.get_nudge_vector(&mut nudge);
            let nudge_length = nudge.magnitude();
            if nudge_length > 0.1 {
                let target_nudge_speed =
                    target.get_speed(nudge_length, MotionEstimateThrustEquipType::Nudge);
                let own_nudge_throttle = owner.get_projected_throttle(
                    target_nudge_speed,
                    MotionEstimateThrustEquipType::Nudge,
                );
                owner.set_nudge_vector(own_nudge_throttle * TurnHelper::normalized(nudge));
            } else {
                thrust.set_nudge_vector(Vector::new(0.0, 0.0, 0.0));
            }
        }
        IdeaStatus::Running
    }
    fn update_cruise(&self) {
        let Some(target) = self.target.get() else {
            return;
        };
        let thrust = self.base.pilot.thrust();
        if self.match_cruise.get() {
            let mut cruising = false;
            target.is_cruise_active(&mut cruising);
            let target_velocity = target.get_velocity();
            let own_cruise = thrust.cruise_on.get();
            if cruising {
                if target_velocity.magnitude_squared() > 900.0 && !own_cruise {
                    thrust.engage_cruise(true);
                }
            } else if own_cruise && !self.catching_up.get() {
                thrust.engage_cruise(true);
            }
        } else {
            thrust.engage_cruise(false);
        }
    }
    fn stop(&self) {
        let thrust = self.base.pilot.thrust();
        thrust.set_nudge_vector(Vector::new(0.0, 0.0, 0.0));
        if !self.keep_throttle.get() {
            thrust.set_throttle(0.0, ThrottleType::Engine);
            thrust.engage_cruise(false);
        }
        thrust.engage_afterburner(false);
        self.base
            .manager()
            .pathfind_manager
            .goal_position
            .set(Vector::new(0.0, 0.0, 0.0));
    }
}
