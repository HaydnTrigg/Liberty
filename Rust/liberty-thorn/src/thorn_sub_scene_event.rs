use std::cell::Cell;
use std::rc::Rc;

use liberty_files::ini::Numbers;

use crate::{
    ThornEntity, ThornEntityRef, ThornEvent, ThornEventBase, ThornEventType, ThornSceneEntity,
};

pub struct ThornSubSceneEvent {
    base: ThornEventBase,
    pub start_time: Cell<f32>,
}

impl ThornSubSceneEvent {
    pub fn new(entity: ThornEntityRef, target: Option<ThornEntityRef>) -> ThornSubSceneEvent {
        ThornSubSceneEvent {
            base: ThornEventBase::new(ThornEventType::StartSubScene, entity, target),
            start_time: Cell::new(0.0),
        }
    }
}

impl ThornEvent for ThornSubSceneEvent {
    fn base(&self) -> &ThornEventBase {
        &self.base
    }

    fn start(self: Rc<Self>, _now: u32) -> bool {
        self.base.set_end_time();
        let control = self
            .base
            .entity()
            .downcast_ref::<ThornSceneEntity>()
            .and_then(|entity| entity.base().control());
        match control {
            Some(control) => {
                control.start_script(Numbers::truncate_to_int(self.start_time.get() as f64) as u32)
            }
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
            .downcast_ref::<ThornSceneEntity>()
            .and_then(|entity| entity.base().control())
        {
            control.stop_script();
        }
    }
}
