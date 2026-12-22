use std::cell::{Cell, RefCell};
use std::rc::Rc;

use crate::{
    ThornCompoundEntity, ThornEntity, ThornEntityRef, ThornEvent, ThornEventBase, ThornEventType,
};

pub struct ThornMotionEvent {
    base: ThornEventBase,
    pub start_time: Cell<f32>,
    pub transition_duration: Cell<f32>,
    pub time_scale: Cell<f32>,
    pub weight: Cell<f32>,
    pub script_name: RefCell<Option<String>>,
    pub heading: Cell<f32>,
    pub locked_bone: RefCell<Option<String>>,
    pub translation_scale: Cell<f32>,
    pub r#loop: Cell<bool>,
}

impl ThornMotionEvent {
    pub fn new(entity: ThornEntityRef, target: Option<ThornEntityRef>) -> ThornMotionEvent {
        ThornMotionEvent {
            base: ThornEventBase::new(ThornEventType::StartMotion, entity, target),
            start_time: Cell::new(0.0),
            transition_duration: Cell::new(0.0),
            time_scale: Cell::new(1.0),
            weight: Cell::new(1.0),
            script_name: RefCell::new(None),
            heading: Cell::new(-1.0),
            locked_bone: RefCell::new(None),
            translation_scale: Cell::new(1.0),
            r#loop: Cell::new(false),
        }
    }
}

impl ThornEvent for ThornMotionEvent {
    fn base(&self) -> &ThornEventBase {
        &self.base
    }

    fn start(self: Rc<Self>, _now: u32) -> bool {
        self.base.set_end_time();
        let control = self
            .base
            .entity()
            .downcast_ref::<ThornCompoundEntity>()
            .and_then(|entity| entity.base().control());
        match control {
            Some(control) => control.start_motion(&self),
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
            .downcast_ref::<ThornCompoundEntity>()
            .and_then(|entity| entity.base().control())
        {
            control.stop_motion(&self);
        }
    }
}
