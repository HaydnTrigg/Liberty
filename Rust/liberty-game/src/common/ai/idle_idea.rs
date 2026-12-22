use crate::common::SpaceObject;
use crate::common::StrafeDirection;
use crate::common::ThrottleType;
use crate::common::ai::BaseIdea;
use crate::common::ai::BaseIdeaBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::IdeaStatus;
use crate::common::ai::PilotState;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;
use std::rc::Weak;

pub struct IdleIdea {
    pub this: Weak<Self>,
    pub base: BaseIdeaBase,
}

impl IdleIdea {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        pilot: &Rc<PilotState>,
        manager: &Rc<BehaviorManager>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BaseIdeaBase::new(owner.clone(), pilot.clone(), manager.clone()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl BaseIdea for IdleIdea {
    fn base_idea_base(&self) -> &BaseIdeaBase {
        &self.base
    }
    fn base_idea_rc(&self) -> Rc<dyn BaseIdea> {
        self.rc()
    }
    fn update(&self, _delta_time: f32) -> IdeaStatus {
        let thrust = self.base.pilot.thrust();
        thrust.set_throttle(0.0, ThrottleType::Cruise);
        thrust.set_throttle(0.0, ThrottleType::Engine);
        thrust.set_axis_throttle(Vector::new(0.0, 0.0, 0.0));
        thrust.set_nudge_vector(Vector::new(0.0, 0.0, 0.0));
        thrust.set_strafe_direction(StrafeDirection::None);
        thrust.engage_afterburner(false);
        IdeaStatus::Running
    }
    fn stop(&self) {}
}
