use std::cell::RefCell;
use std::rc::Rc;

use liberty_engine::scene::animation::{AnimationComponent, ScriptInstanceRef};

use super::IKScriptLink;

pub type ScriptLinkRef = Rc<ScriptLink>;

pub struct ScriptLink {
    instance: RefCell<Option<ScriptInstanceRef>>,
    aim: Option<Rc<IKScriptLink>>,
}

impl ScriptLink {
    pub(crate) fn new(
        instance: Option<ScriptInstanceRef>,
        aim: Option<Rc<IKScriptLink>>,
    ) -> ScriptLink {
        ScriptLink {
            instance: RefCell::new(instance),
            aim,
        }
    }

    pub(crate) fn is_aim(&self) -> bool {
        self.aim.is_some()
    }

    pub(crate) fn instance(&self) -> Option<ScriptInstanceRef> {
        self.instance.borrow().clone()
    }

    pub(crate) fn aim(&self) -> Option<&Rc<IKScriptLink>> {
        self.aim.as_ref()
    }

    pub(crate) fn release(&self, _animation: &AnimationComponent) {
        if let Some(aim) = &self.aim {
            aim.release();
        } else {
            let instance = self.instance.borrow().clone();
            if let Some(instance) = instance {
                instance.dispose();
            }
            *self.instance.borrow_mut() = None;
        }
    }
}
