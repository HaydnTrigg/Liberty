use crate::common::ObjectId;
use crate::common::SpaceObject;
use crate::common::ai::BehaviorManager;
use crate::common::ai::IdeaStatus;
use crate::common::ai::PilotState;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

pub struct BaseIdeaBase {
    pub owner: Option<Weak<dyn SpaceObject>>,
    pub pilot: Rc<PilotState>,
    pub manager: Option<Weak<BehaviorManager>>,
}

impl BaseIdeaBase {
    pub fn new(
        owner: Rc<dyn SpaceObject>,
        pilot: Rc<PilotState>,
        manager: Rc<BehaviorManager>,
    ) -> Self {
        Self {
            owner: Some(Rc::downgrade(&owner)),
            pilot,
            manager: Some(Rc::downgrade(&manager)),
        }
    }
    pub fn owner(&self) -> Rc<dyn SpaceObject> {
        self.owner
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The idea's ship is gone.")
    }
    pub fn manager(&self) -> Rc<BehaviorManager> {
        self.manager
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The behavior manager is gone.")
    }
}

pub trait BaseIdea: Any {
    fn base_idea_base(&self) -> &BaseIdeaBase;
    fn base_idea_rc(&self) -> Rc<dyn BaseIdea>;
    fn update(&self, delta_time: f32) -> IdeaStatus;
    fn update_cruise(&self) {
        base_idea_update_cruise(self)
    }
    fn stop(&self);
    fn set_target_object(&self, id: ObjectId) {
        self.base_idea_base()
            .manager()
            .pathfind_manager
            .target
            .set(id);
    }
}

pub fn base_idea_update_cruise<This: BaseIdea + ?Sized>(_this: &This) {}
