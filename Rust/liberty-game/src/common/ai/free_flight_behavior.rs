use crate::common::EvaluateResult;
use crate::common::ObjectId;
use crate::common::SpaceObject;
use crate::common::ai::ArrivalStyle;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::GotoBehavior;
use crate::common::ai::GotoBehaviorBase;
use crate::common::ai::PilotState;
use crate::server::GotoType;
use crate::server::ShipAiOperation;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;
use std::rc::Weak;

pub struct FreeFlightBehavior {
    pub this: Weak<Self>,
    pub base: GotoBehaviorBase,
}

impl FreeFlightBehavior {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GotoBehaviorBase::new(owner, manager, pilot),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Behavior for FreeFlightBehavior {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        crate::common::ai::goto_behavior_evaluate(self)
    }
    fn update(&self) -> BehaviorStatus {
        crate::common::ai::goto_behavior_update(self)
    }
    fn set_directive(&self, _directive: &Rc<dyn ShipAiOperation>) -> bool {
        self.set_finished(false);
        self.set_directed(true);
        self.base.turn_input.set(Vector::new(0.0, 0.0, 0.0));
        self.base.player_throttle.set(0.0);
        self.base.player_cruise.set(false);
        true
    }
    fn allow_steering(&self) -> bool {
        crate::common::ai::goto_behavior_allow_steering(self)
    }
    fn update_direction(&self, direction: Vector) {
        crate::common::ai::goto_behavior_update_direction(self, direction)
    }
    fn update_throttle(&self, throttle: f32) {
        crate::common::ai::goto_behavior_update_throttle(self, throttle)
    }
    fn update_cruise(&self, cruise: bool) {
        crate::common::ai::goto_behavior_update_cruise(self, cruise)
    }
    fn update_engage_engine(&self, engage: bool) {
        self.base.engine_engaged.set(engage);
        self.base.player_cruise.set(false);
    }
    fn update_brake_reverse(&self, brake: bool) {
        crate::common::ai::goto_behavior_update_brake_reverse(self, brake)
    }
    fn object_destroyed(&self, id: ObjectId) {
        crate::common::ai::goto_behavior_object_destroyed(self, id)
    }
    fn destruct(&self) {
        crate::common::ai::goto_behavior_destruct(self)
    }
    fn activate(&self) {
        let goto = &self.base;
        self.reset_update_state();
        self.set_directed(true);
        goto.first_update.set(true);
        goto.r#move.set_thrust_angle(MathConstants::PI);
        goto.arrive_distance.set(0.0);
        goto.r#move.arrive_distance.set(0.0);
        goto.r#move.arrival_style.set(ArrivalStyle::KeepMoving);
        self.set_avoidance(goto.base.pilot.thrust().auto_avoidance.get());
        goto.goto_mode.set(GotoType::Position);
        goto.turning.set(true);
        goto.turn_input.set(Vector::new(0.0, 0.0, 0.0));
        let owner = goto.base.owner();
        let mut player_throttle = goto.player_throttle.get();
        owner.get_throttle(&mut player_throttle);
        goto.player_throttle.set(player_throttle);
        let mut player_cruise = goto.player_cruise.get();
        owner.is_cruise_active(&mut player_cruise);
        goto.player_cruise.set(player_cruise);
        if goto.player_throttle.get() < 0.0 {
            goto.player_throttle.set(1.0);
            goto.brake_reverse.set(true);
        } else {
            goto.brake_reverse.set(false);
        }
        goto.target_position
            .set(Vector::new(1000000.0, 1000000.0, 1000000.0));
    }
    fn deactivate(&self) {
        self.clear_pathfind_target();
    }
    fn evaluate_for_player(&self) -> EvaluateResult {
        EvaluateResult::Allowed
    }
}

impl GotoBehavior for FreeFlightBehavior {
    fn goto_behavior_base(&self) -> &GotoBehaviorBase {
        &self.base
    }
    fn goto_behavior_rc(&self) -> Rc<dyn GotoBehavior> {
        self.rc()
    }
}
