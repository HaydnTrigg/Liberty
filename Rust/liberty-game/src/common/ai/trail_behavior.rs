use crate::common::BaseWatcher;
use crate::common::EvaluateResult;
use crate::common::ObjectId;
use crate::common::ObjectResult;
use crate::common::ObjectType;
use crate::common::SpaceObject;
use crate::common::Watcher;
use crate::common::ai::AfterburnerIdea;
use crate::common::ai::BaseIdea;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::BehaviorType;
use crate::common::ai::FaceIdea;
use crate::common::ai::MatchThrottleIdea;
use crate::common::ai::MoveEngine;
use crate::common::ai::MoveIdea;
use crate::common::ai::PilotState;
use crate::common::ai::TurnHelper;
use crate::common::ai::behavior_activate;
use crate::common::ai::behavior_deactivate;
use crate::common::ai::behavior_destruct;
use crate::server::ShipAiOperation;
use crate::server::ShipAiTrailDirective;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct TrailBehavior {
    pub this: Weak<Self>,
    pub base: BehaviorBase,
    pub r#match: Rc<MatchThrottleIdea>,
    pub face: Rc<FaceIdea>,
    pub r#move: Rc<MoveIdea>,
    pub afterburner: Rc<AfterburnerIdea>,
    pub target: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub target_id: Cell<ObjectId>,
    pub has_directive: Cell<bool>,
    pub trail_offset: Cell<f32>,
    pub trail_distance: Cell<f32>,
    pub locked: Cell<bool>,
    pub lock_cone_cosine: Cell<f32>,
    pub break_timer: Cell<f32>,
    pub lock_timer: Cell<f32>,
    pub break_time: Cell<f32>,
    pub break_roll_window: f32,
    pub min_no_lock_time: Cell<f32>,
    pub break_roll_throttle: Cell<f32>,
    pub break_afterburner: Cell<bool>,
    pub max_turn_throttle: Cell<f32>,
    pub was_locked: Cell<bool>,
    pub sights_timer: Cell<f32>,
    pub sights_time: f32,
    pub facing: Cell<bool>,
    pub catch_up_distance: f32,
}

impl TrailBehavior {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        let target = Watcher::new(None);
        let base = BehaviorBase::new(owner.clone(), manager.clone(), pilot.clone());
        let catch_up_distance = 1500.0f32;
        target.set_t(None);
        let face = FaceIdea::new(owner, pilot, manager);
        let r#match = MatchThrottleIdea::new(owner, pilot, manager);
        r#match.set_thrust_angle(MathConstants::PI);
        r#match.catch_up_distance.set(catch_up_distance);
        if !owner.is_player() {
            r#match.use_afterburner.set(true);
        }
        let r#move = MoveIdea::new(owner, pilot, manager);
        r#move.set_engine_mode(MoveEngine::Nudge);
        let afterburner = AfterburnerIdea::new(owner, pilot, manager);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            r#match,
            face,
            r#move,
            afterburner,
            target,
            target_id: Cell::new(ObjectId::default()),
            has_directive: Cell::new(false),
            trail_offset: Cell::new(0.0),
            trail_distance: Cell::new(50.0),
            locked: Cell::new(false),
            lock_cone_cosine: Cell::new(f64::cos(MathConstants::PI as f64 / 6.0) as f32),
            break_timer: Cell::new(0.0),
            lock_timer: Cell::new(0.0),
            break_time: Cell::new(2.5),
            break_roll_window: 5.0,
            min_no_lock_time: Cell::new(3.0),
            break_roll_throttle: Cell::new(0.0),
            break_afterburner: Cell::new(false),
            max_turn_throttle: Cell::new(1.0),
            was_locked: Cell::new(false),
            sights_timer: Cell::new(0.0),
            sights_time: 4.0,
            facing: Cell::new(false),
            catch_up_distance,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn can_trail(target: Option<&Rc<dyn SpaceObject>>) -> bool {
        let Some(target) = target else {
            return false;
        };
        let mut r#type = ObjectType::None;
        if target.query_object_type(&mut r#type) != ObjectResult::Ok {
            return false;
        }
        if !r#type.is_ship() || r#type == ObjectType::Capital {
            return false;
        }
        let behavior = target.get_behavior_id();
        behavior != BehaviorType::Guide
            && behavior != BehaviorType::Follow
            && behavior != BehaviorType::Launch
    }
}

impl Behavior for TrailBehavior {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        let pilot = &self.base.pilot;
        let mut status = EvaluateResult::Refused;
        if !pilot.formation.is_following() {
            let target = pilot.targets.get_target();
            if let Some(target) = target
                && TurnHelper::get_current_speed(pilot.targets.get_target().as_ref()) >= 20.0
            {
                let mut r#type = ObjectType::None;
                target.query_object_type(&mut r#type);
                if r#type == ObjectType::Cruiser
                    || r#type == ObjectType::Transport
                    || r#type == ObjectType::Capital
                {
                    return status;
                }
                if pilot.own_ship.get_object_type().is_ship() {
                    status = EvaluateResult::Allowed;
                }
                if TurnHelper::get_angle(Some(&target), Some(&self.base.owner()))
                    < MathConstants::PI / 2.0
                {
                    return EvaluateResult::Refused;
                }
            }
            if self.has_directive.get() {
                status = EvaluateResult::Allowed;
            }
        }
        status
    }
    fn update(&self) -> BehaviorStatus {
        let pilot = &self.base.pilot;
        let delta_time = self.base.delta_time.get();
        let set_result = |status: BehaviorStatus| {
            self.base.result.set(status);
            status
        };
        if pilot.surroundings.evade_break_active() {
            return set_result(BehaviorStatus::Finished);
        }

        let mut target: Option<Rc<dyn SpaceObject>> = None;
        let mut from_targets = false;
        if self.has_directive.get() && self.target.get().is_some() {
            target = self.target.get();
        } else if pilot.targets.get_target().is_some() {
            target = pilot.targets.get_target();
            if !pilot.own_ship.is_player()
                && target.is_some()
                && TurnHelper::get_current_speed(pilot.targets.get_target().as_ref()) < 20.0
            {
                return set_result(BehaviorStatus::Failed);
            }
            from_targets = true;
        }
        let Some(target) = target else {
            return set_result(BehaviorStatus::Finished);
        };

        self.r#match.set_target_object(target.get_id());
        self.face.set_target_object(target.get_id());
        self.r#move.set_target_object(target.get_id());
        if target.get_id() != self.target_id.get() {
            self.activate();
        }
        self.target_id.set(target.get_id());

        if from_targets && !pilot.own_ship.is_player() {
            let to_target = TurnHelper::normalized(
                TurnHelper::get_center(Some(&target)) - pilot.own_ship.get_center(),
            );
            let dot = TurnHelper::clamped_dot(to_target, -pilot.own_ship.get_orientation().get_k());
            if self.was_locked.get()
                && !self.locked.get()
                && self.lock_timer.get() < self.break_roll_window + self.min_no_lock_time.get()
            {
                if self.lock_timer.get() > self.min_no_lock_time.get() {
                    self.lock_timer.set(self.lock_timer.get() + delta_time);
                    self.was_locked.set(false);
                    self.face
                        .turn(Vector::new(0.0, 0.0, self.break_roll_throttle.get()));
                    self.face.update(delta_time);
                    return set_result(BehaviorStatus::Running);
                }
                self.lock_timer.set(self.lock_timer.get() + delta_time);
            } else {
                self.lock_timer.set(0.0);
            }

            if self.locked.get()
                && dot < self.lock_cone_cosine.get()
                && self.break_timer.get() < self.break_time.get()
            {
                self.break_timer.set(self.break_timer.get() + delta_time);
                self.face
                    .turn(Vector::new(0.0, 0.0, self.break_roll_throttle.get()));
                if self.break_afterburner.get() {
                    self.afterburner.update(delta_time);
                }
                self.face.update(delta_time);
                self.r#move.set_engine_mode(MoveEngine::Main);
                self.r#move.set_throttle(1.0);
                self.r#move
                    .set_direction_orientation(pilot.own_ship.get_orientation());
                self.r#move.set_thrust_angle(MathConstants::PI);
                self.r#move.update(delta_time);
                return set_result(BehaviorStatus::Committed);
            }

            self.afterburner.stop();
            self.break_timer.set(0.0);
            self.locked.set(dot > self.lock_cone_cosine.get());
            if self.locked.get() {
                self.was_locked.set(true);
                let before = self.sights_timer.get() < self.sights_time;
                self.sights_timer.set(self.sights_timer.get() + delta_time);
                if self.sights_timer.get() > self.sights_time && before {
                    let callback = pilot.manager().content_callback.borrow().clone();
                    if let Some(callback) = callback {
                        callback.ship_in_sights_event(target.get_id());
                    }
                }
            } else {
                self.sights_timer.set(0.0);
            }
        }

        if !pilot.own_ship.is_player() {
            self.trail_distance
                .set(pilot.personality.trail.trail_distance.get());
        }
        self.trail_offset
            .set(TurnHelper::get_radius(&target) + self.trail_distance.get());
        let target_orientation = TurnHelper::get_orientation(&target);
        let trail_point = target_orientation * Vector::new(0.0, 0.0, self.trail_offset.get())
            + TurnHelper::get_center(Some(&target));
        self.facing
            .set(TurnHelper::is_facing(&pilot.own_ship, Some(&target), 0.0));
        if self.facing.get() {
            self.r#match.set_target(&target, trail_point);
            self.r#match.update(delta_time);
        } else {
            self.r#move.set_engine_mode(MoveEngine::Main);
            self.r#move.set_throttle(1.0);
            self.r#move.set_target(Some(&target));
            self.r#move.set_thrust_angle(MathConstants::PI);
            self.r#move.arrive_distance.set(self.trail_distance.get());
            self.r#move.update(delta_time);
        }
        self.face.face_object(Some(&target));
        if pilot.surroundings.roll_active() {
            self.face.set_up_direction(Vector::new(0.0, 0.0, 1.0));
        }
        self.face.update(delta_time);
        set_result(BehaviorStatus::Running)
    }
    fn frame_update(&self) {
        if self.facing.get() {
            self.r#match.update_cruise();
        }
    }
    fn set_directive(&self, directive: &Rc<dyn ShipAiOperation>) -> bool {
        let trail = (directive.clone() as Rc<dyn Any>)
            .downcast::<ShipAiTrailDirective>()
            .unwrap_or_else(|_| panic!("Unable to cast the directive to ShipAi.TrailDirective."));
        self.trail_distance.set(trail.distance.get());
        if let Some(target) = self.base.pilot.surroundings.find(trail.target.get()) {
            self.target.set_t(Some(&target));
            self.has_directive.set(true);
            self.set_directed(true);
            return true;
        }
        self.set_directed(false);
        false
    }
    fn update_direction(&self, direction: Vector) {
        if direction.z > 0.0 {
            self.trail_distance.set(direction.z);
        }
    }
    fn update_cruise(&self, cruise: bool) {
        self.r#match.match_cruise.set(cruise);
    }
    fn destruct(&self) {
        self.target.delete();
        self.r#move.delete();
        self.face.delete();
        self.r#match.delete();
        behavior_destruct(self);
    }
    fn activate(&self) {
        behavior_activate(self);
        let pilot = &self.base.pilot;
        self.set_avoidance(true);
        let mut target = pilot.targets.get_target();
        if target.is_none() {
            target = self.target.get();
        }
        self.locked.set(false);
        self.break_timer.set(0.0);
        self.lock_timer.set(0.0);
        if pilot.own_ship.is_player() {
            let mut cruise = false;
            self.base.owner().is_cruise_active(&mut cruise);
            self.r#match.match_cruise.set(cruise);
        }
        self.sights_timer.set(0.0);
        if let Some(target) = &target {
            self.r#move.set_target_object(target.get_id());
            self.face.set_target_object(target.get_id());
            self.target_id.set(target.get_id());
        } else {
            self.r#move.set_target_object(ObjectId::none());
            self.target_id.set(ObjectId::none());
        }
        let trail = pilot.personality.trail.clone();
        self.lock_cone_cosine
            .set(f64::cos(trail.trail_lock_cone_angle.get() as f64) as f32);
        self.break_time.set(trail.trail_break_time.get());
        self.min_no_lock_time
            .set(trail.trail_min_no_lock_time.get());
        self.break_roll_throttle
            .set(trail.trail_break_roll_throttle.get());
        self.break_afterburner
            .set(trail.trail_break_afterburner.get());
        self.max_turn_throttle
            .set(trail.trail_max_turn_throttle.get());
        self.face.set_throttle(self.max_turn_throttle.get());
        self.was_locked.set(false);
        self.facing.set(false);
    }
    fn deactivate(&self) {
        self.has_directive.set(false);
        self.target.set_t(None);
        self.face.stop();
        self.r#match.keep_throttle.set(true);
        self.r#match.stop();
        self.r#move.stop();
        self.afterburner.stop();
        behavior_deactivate(self);
    }
}
