use crate::common::EvaluateResult;
use crate::common::SpaceObject;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::PilotState;
use crate::common::ai::behavior_activate;
use crate::common::ai::behavior_deactivate;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct DrasticEvadeBehavior {
    pub this: Weak<Self>,
    pub base: BehaviorBase,
    pub elapsed_time: Cell<f32>,
}

impl DrasticEvadeBehavior {
    const DURATION: f32 = 4.0;
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BehaviorBase::new(owner.clone(), manager.clone(), pilot.clone()),
            elapsed_time: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Behavior for DrasticEvadeBehavior {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        if self.directed() {
            EvaluateResult::Required
        } else {
            EvaluateResult::Refused
        }
    }
    fn update(&self) -> BehaviorStatus {
        self.elapsed_time
            .set(self.elapsed_time.get() + self.base.delta_time.get());
        self.base
            .owner()
            .set_nudge_vector(Vector::new(0.0, 0.0, 0.0));
        let result = if self.elapsed_time.get() < Self::DURATION {
            BehaviorStatus::Running
        } else {
            BehaviorStatus::Finished
        };
        self.base.result.set(result);
        result
    }
    fn activate(&self) {
        behavior_activate(self);
        self.elapsed_time.set(0.0);
    }
    fn deactivate(&self) {
        behavior_deactivate(self);
        self.set_directed(true);
    }
}
