use std::cell::Cell;
use std::rc::Rc;

use crate::{
    ThornEntity, ThornEntityRef, ThornEvent, ThornEventBase, ThornEventType, ThornSoundEntity,
};

pub struct ThornSoundEvent {
    base: ThornEventBase,
    pub start_time: Cell<u32>,
    pub r#loop: Cell<bool>,
}

impl ThornSoundEvent {
    pub fn new(entity: ThornEntityRef, target: Option<ThornEntityRef>) -> ThornSoundEvent {
        ThornSoundEvent {
            base: ThornEventBase::new(ThornEventType::StartSound, entity, target),
            start_time: Cell::new(0),
            r#loop: Cell::new(false),
        }
    }
}

impl ThornEvent for ThornSoundEvent {
    fn base(&self) -> &ThornEventBase {
        &self.base
    }

    fn start(self: Rc<Self>, now: u32) -> bool {
        self.base.set_end_time();
        let control = self
            .base
            .entity()
            .downcast_ref::<ThornSoundEntity>()
            .and_then(|entity| entity.base().control());
        match control {
            Some(control) => control.start_sound(&self, now),
            None => false,
        }
    }

    fn update(self: Rc<Self>, now: u32) -> bool {
        self.base.is_running(now)
    }

    fn stop(self: Rc<Self>) {
        if let Some(control) = self
            .base
            .entity()
            .downcast_ref::<ThornSoundEntity>()
            .and_then(|entity| entity.base().control())
        {
            control.stop_sound();
        }
    }
}
