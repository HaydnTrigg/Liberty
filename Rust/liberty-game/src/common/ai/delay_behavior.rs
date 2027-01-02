use crate::common::EvaluateResult;
use crate::common::SpaceObject;
use crate::common::Timing;
use crate::common::ai::BaseIdea;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::BehaviorType;
use crate::common::ai::IdleIdea;
use crate::common::ai::PilotState;
use crate::common::ai::TurnHelper;
use crate::common::ai::behavior_activate;
use crate::common::ai::behavior_deactivate;
use crate::server::ShipAiDelayDirective;
use crate::server::ShipAiOperation;
use crate::server::ShipAiSquadWait;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct DelayBehavior {
    pub this: Weak<Self>,
    pub base: BehaviorBase,
    pub idle: Rc<IdleIdea>,
    pub delay: Cell<f32>,
    pub elapsed: Cell<f32>,
    pub squad_wait: RefCell<Option<Rc<ShipAiSquadWait>>>,
}

impl DelayBehavior {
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
            delay: Cell::new(0.0),
            elapsed: Cell::new(0.0),
            squad_wait: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn player_arrived(&self, range: f32) -> bool {
        let pilot = &self.base.pilot;
        pilot.surroundings.get_ships().iter().any(|other| {
            let mut in_lane = false;
            other.get_ship().is_using_tradelane(&mut in_lane);
            other.is_player()
                && !in_lane
                && TurnHelper::get_distance_other(&pilot.own_ship, other) < range
        })
    }
}

impl Behavior for DelayBehavior {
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
        self.elapsed
            .set(self.elapsed.get() + self.base.delta_time.get());
        let done = match self.squad_wait.borrow().as_ref() {
            None => self.elapsed.get() > self.delay.get(),
            Some(wait) => {
                let now = Timing::get_global_time();
                if self.player_arrived(wait.arrival_range) {
                    wait.ends.set(Some(now));
                }
                wait.ends.get().is_some_and(|ends| now >= ends)
            }
        };
        if done {
            self.elapsed.set(-100000000.0);
            self.base.manager().set_behavior_result(BehaviorType::Delay);
        }
        self.base.result.set(BehaviorStatus::Running);
        BehaviorStatus::Running
    }
    fn set_directive(&self, directive: &Rc<dyn ShipAiOperation>) -> bool {
        let delay_directive = (directive.clone() as Rc<dyn Any>)
            .downcast::<ShipAiDelayDirective>()
            .unwrap_or_else(|_| panic!("Unable to cast the directive to ShipAi.DelayDirective."));
        self.delay.set(delay_directive.time.get());
        let squad_wait = delay_directive.squad_wait.borrow().clone();
        if let Some(wait) = &squad_wait
            && wait.ends.get().is_none()
        {
            wait.ends
                .set(Some(Timing::get_global_time() + self.delay.get() as f64));
        }
        *self.squad_wait.borrow_mut() = squad_wait;
        self.elapsed.set(self.delay.get());
        self.set_directed(true);
        true
    }
    fn activate(&self) {
        behavior_activate(self);
        self.elapsed.set(0.0);
    }
    fn deactivate(&self) {
        self.idle.stop();
        behavior_deactivate(self);
    }
}
