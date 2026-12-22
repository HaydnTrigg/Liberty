use crate::common::EvaluateResult;
use crate::common::SpaceObject;
use crate::common::ai::BaseIdea;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::IdleIdea;
use crate::common::ai::PilotState;
use crate::common::ai::behavior_activate;
use crate::common::ai::behavior_deactivate;
use crate::server::ShipAiOperation;
use std::rc::Rc;
use std::rc::Weak;

pub struct IdleBehavior {
    pub this: Weak<Self>,
    pub base: BehaviorBase,
    pub idle: Rc<IdleIdea>,
}

impl IdleBehavior {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        let idle = IdleIdea::new(owner, pilot, manager);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BehaviorBase::new(owner.clone(), manager.clone(), pilot.clone()),
            idle,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Behavior for IdleBehavior {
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
        self.idle.update(self.base.delta_time.get());
        self.base.result.set(BehaviorStatus::Running);
        BehaviorStatus::Running
    }
    fn set_directive(&self, _directive: &Rc<dyn ShipAiOperation>) -> bool {
        self.set_directed(true);
        true
    }
    fn activate(&self) {
        behavior_activate(self);
    }
    fn deactivate(&self) {
        self.idle.stop();
        behavior_deactivate(self);
    }
}
