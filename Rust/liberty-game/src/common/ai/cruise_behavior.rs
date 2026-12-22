use crate::common::EvaluateResult;
use crate::common::SpaceObject;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::PilotState;
use crate::common::ai::behavior_activate;
use crate::common::ai::behavior_deactivate;
use std::rc::Rc;
use std::rc::Weak;

pub struct CruiseBehavior {
    pub this: Weak<Self>,
    pub base: BehaviorBase,
}

impl CruiseBehavior {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BehaviorBase::new(owner.clone(), manager.clone(), pilot.clone()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Behavior for CruiseBehavior {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        EvaluateResult::Allowed
    }
    fn update(&self) -> BehaviorStatus {
        self.base.result.set(BehaviorStatus::Running);
        BehaviorStatus::Running
    }
    fn activate(&self) {
        behavior_activate(self);
        self.base.pilot.thrust().engage_cruise(true);
    }
    fn deactivate(&self) {
        self.base.pilot.thrust().engage_cruise(false);
        behavior_deactivate(self);
    }
    fn evaluate_for_player(&self) -> EvaluateResult {
        EvaluateResult::Allowed
    }
}
