use crate::common::BehaviorEvent;
use crate::common::EvaluateResult;
use crate::common::ObjectId;
use crate::common::SpaceObject;
use crate::common::StrafeDirection;
use crate::common::ThrottleType;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::PilotState;
use crate::server::ShipAiDockDirective;
use crate::server::ShipAiFollowDirective;
use crate::server::ShipAiGotoDirective;
use crate::server::ShipAiOperation;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct BehaviorBase {
    pub result: Cell<BehaviorStatus>,
    pub owner: Option<Weak<dyn SpaceObject>>,
    pub delta_time: Cell<f32>,
    pub manager: Option<Weak<BehaviorManager>>,
    pub pilot: Rc<PilotState>,
    pub finished: Cell<bool>,
    pub directed: Cell<bool>,
}

impl BehaviorBase {
    pub fn new(
        owner: Rc<dyn SpaceObject>,
        manager: Rc<BehaviorManager>,
        pilot: Rc<PilotState>,
    ) -> Self {
        Self {
            result: Cell::new(BehaviorStatus::Running),
            owner: Some(Rc::downgrade(&owner)),
            delta_time: Cell::new(0.0),
            manager: Some(Rc::downgrade(&manager)),
            pilot,
            finished: Cell::new(false),
            directed: Cell::new(false),
        }
    }
    pub fn owner(&self) -> Rc<dyn SpaceObject> {
        self.owner
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The behavior's ship is gone.")
    }
    pub fn manager(&self) -> Rc<BehaviorManager> {
        self.manager
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The behavior manager is gone.")
    }
    pub fn copy_directive(destination: &Rc<ShipAiDockDirective>, source: &Rc<ShipAiDockDirective>) {
        destination.base.r#type.set(source.base.r#type.get());
        destination
            .base
            .fire_weapons
            .set(source.base.fire_weapons.get());
        destination.target.set(source.target.get());
        destination.direction_ring.set(source.direction_ring.get());
        destination.use_index.set(source.use_index.get());
        destination.index.set(source.index.get());
        destination.pace_object.set(source.pace_object.get());
        destination
            .pace_near_distance
            .set(source.pace_near_distance.get());
        destination
            .pace_far_distance
            .set(source.pace_far_distance.get());
        destination
            .pace_speed_ratio
            .set(source.pace_speed_ratio.get());
    }
    pub fn copy_directive_follow_directive_follow_directive(
        destination: &Rc<ShipAiFollowDirective>,
        source: &Rc<ShipAiFollowDirective>,
    ) {
        destination.base.r#type.set(source.base.r#type.get());
        destination
            .base
            .fire_weapons
            .set(source.base.fire_weapons.get());
        destination.target.set(source.target.get());
        destination.distance.set(source.distance.get());
        destination.offset.set(source.offset.get());
        destination.max_range.set(source.max_range.get());
    }
    pub fn copy_directive_goto_directive_goto_directive(
        destination: &Rc<ShipAiGotoDirective>,
        source: &Rc<ShipAiGotoDirective>,
    ) {
        destination.base.r#type.set(source.base.r#type.get());
        destination
            .base
            .fire_weapons
            .set(source.base.fire_weapons.get());
        destination.goto_type.set(source.goto_type.get());
        destination.position.set(source.position.get());
        destination.target.set(source.target.get());
        if !Rc::ptr_eq(&source.spline, &destination.spline) {
            let points = source.spline.points.borrow();
            let mut target = destination.spline.points.borrow_mut();
            target[..4].copy_from_slice(&points[..4]);
        }
        destination.range.set(source.range.get());
        destination.thrust.set(source.thrust.get());
        destination.keep_moving.set(source.keep_moving.get());
        destination.force_cruise.set(source.force_cruise.get());
        destination.no_cruise.set(source.no_cruise.get());
        destination.pace_object.set(source.pace_object.get());
        destination
            .pace_near_distance
            .set(source.pace_near_distance.get());
        destination
            .pace_far_distance
            .set(source.pace_far_distance.get());
        destination
            .pace_speed_ratio
            .set(source.pace_speed_ratio.get());
        destination.no_avoidance.set(source.no_avoidance.get());
    }
}

pub trait Behavior: Any {
    fn behavior_base(&self) -> &BehaviorBase;
    fn behavior_rc(&self) -> Rc<dyn Behavior>;
    fn evaluate(&self) -> EvaluateResult;
    fn update(&self) -> BehaviorStatus;
    fn frame_update(&self) {
        behavior_frame_update(self)
    }
    fn set_directive(&self, directive: &Rc<dyn ShipAiOperation>) -> bool {
        behavior_set_directive(self, directive)
    }
    fn allow_steering(&self) -> bool {
        behavior_allow_steering(self)
    }
    fn update_direction(&self, direction: Vector) {
        behavior_update_direction(self, direction)
    }
    fn update_throttle(&self, throttle: f32) {
        behavior_update_throttle(self, throttle)
    }
    fn update_cruise(&self, cruise: bool) {
        behavior_update_cruise(self, cruise)
    }
    fn update_engage_engine(&self, engage: bool) {
        behavior_update_engage_engine(self, engage)
    }
    fn update_brake_reverse(&self, brake: bool) {
        behavior_update_brake_reverse(self, brake)
    }
    fn object_destroyed(&self, id: ObjectId) {
        behavior_object_destroyed(self, id)
    }
    fn notify(&self, event: &Rc<dyn BehaviorEvent>) {
        behavior_notify(self, event)
    }
    fn clear_directed(&self) {
        behavior_clear_directed(self)
    }
    fn get_dock_target(&self) -> Option<Rc<dyn SpaceObject>> {
        behavior_get_dock_target(self)
    }
    fn finished(&self) -> bool {
        self.behavior_base().finished.get()
    }
    fn set_finished(&self, value: bool) {
        self.behavior_base().finished.set(value);
    }
    fn directed(&self) -> bool {
        self.behavior_base().directed.get()
    }
    fn set_directed(&self, value: bool) {
        self.behavior_base().directed.set(value);
    }
    fn destruct(&self) {
        behavior_destruct(self)
    }
    fn delete(&self) {
        self.destruct();
    }
    fn activate(&self) {
        behavior_activate(self)
    }
    fn reset_update_state(&self) {
        self.behavior_base().result.set(BehaviorStatus::Running);
        self.set_finished(false);
        self.behavior_base().delta_time.set(0.0);
    }
    fn deactivate(&self) {
        behavior_deactivate(self)
    }
    fn clear_pathfind_target(&self) {
        self.behavior_base()
            .manager()
            .pathfind_manager
            .target
            .set(ObjectId::none());
    }
    fn update_afterburner(&self, engaged: bool) {
        behavior_update_afterburner(self, engaged)
    }
    fn evaluate_for_player(&self) -> EvaluateResult {
        behavior_evaluate_for_player(self)
    }
    fn update_slide_strafe_burst(&self, direction: StrafeDirection) {
        behavior_update_slide_strafe_burst(self, direction)
    }
    fn finish(&self) {
        self.set_finished(true);
        self.set_directed(false);
    }
    fn set_avoidance(&self, enable: bool) {
        self.behavior_base()
            .manager()
            .pathfind_manager
            .set_avoidance(enable);
    }
}

pub fn behavior_frame_update<This: Behavior + ?Sized>(_this: &This) {}

pub fn behavior_set_directive<This: Behavior + ?Sized>(
    _this: &This,
    _directive: &Rc<dyn ShipAiOperation>,
) -> bool {
    true
}

pub fn behavior_allow_steering<This: Behavior + ?Sized>(_this: &This) -> bool {
    false
}

pub fn behavior_update_direction<This: Behavior + ?Sized>(_this: &This, _direction: Vector) {}

pub fn behavior_update_throttle<This: Behavior + ?Sized>(_this: &This, _throttle: f32) {}

pub fn behavior_update_cruise<This: Behavior + ?Sized>(_this: &This, _cruise: bool) {}

pub fn behavior_update_engage_engine<This: Behavior + ?Sized>(_this: &This, _engage: bool) {}

pub fn behavior_update_brake_reverse<This: Behavior + ?Sized>(_this: &This, _brake: bool) {}

pub fn behavior_object_destroyed<This: Behavior + ?Sized>(_this: &This, _id: ObjectId) {}

pub fn behavior_notify<This: Behavior + ?Sized>(_this: &This, _event: &Rc<dyn BehaviorEvent>) {}

pub fn behavior_clear_directed<This: Behavior + ?Sized>(this: &This) {
    this.set_directed(false);
}

pub fn behavior_get_dock_target<This: Behavior + ?Sized>(
    _this: &This,
) -> Option<Rc<dyn SpaceObject>> {
    None
}

pub fn behavior_destruct<This: Behavior + ?Sized>(_this: &This) {}

pub fn behavior_activate<This: Behavior + ?Sized>(this: &This) {
    this.reset_update_state();
}

pub fn behavior_deactivate<This: Behavior + ?Sized>(this: &This) {
    this.clear_pathfind_target();
}

pub fn behavior_update_afterburner<This: Behavior + ?Sized>(this: &This, engaged: bool) {
    let mut cruise = false;
    let mut charging = false;

    let pilot = &this.behavior_base().pilot;
    pilot
        .required_ship()
        .is_cruise_active_charging(&mut cruise, &mut charging);
    if !cruise || charging {
        if engaged {
            pilot.thrust().engage_afterburner(true);
            pilot.thrust().set_throttle(
                1.0,
                if charging {
                    ThrottleType::Cruise
                } else {
                    ThrottleType::Engine
                },
            );
        } else {
            pilot.thrust().engage_afterburner(false);
        }
    }
}

pub fn behavior_evaluate_for_player<This: Behavior + ?Sized>(_this: &This) -> EvaluateResult {
    EvaluateResult::Refused
}

pub fn behavior_update_slide_strafe_burst<This: Behavior + ?Sized>(
    this: &This,
    direction: StrafeDirection,
) {
    this.behavior_base()
        .pilot
        .thrust()
        .set_strafe_direction(direction);
}
