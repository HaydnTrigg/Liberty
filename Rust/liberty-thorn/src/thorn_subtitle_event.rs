use std::rc::Rc;

use crate::{ThornEntityRef, ThornEvent, ThornEventBase, ThornEventType};

pub struct ThornSubtitleEvent {
    base: ThornEventBase,
}

impl ThornSubtitleEvent {
    pub fn new(entity: ThornEntityRef, target: Option<ThornEntityRef>) -> ThornSubtitleEvent {
        ThornSubtitleEvent {
            base: ThornEventBase::new(ThornEventType::Subtitle, entity, target),
        }
    }
}

impl ThornEvent for ThornSubtitleEvent {
    fn base(&self) -> &ThornEventBase {
        &self.base
    }

    fn start(self: Rc<Self>, _now: u32) -> bool {
        self.base.set_end_time();
        true
    }

    fn update(self: Rc<Self>, now: u32) -> bool {
        self.base.is_running(now)
    }
}
