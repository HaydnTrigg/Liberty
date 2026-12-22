use std::cell::RefCell;
use std::rc::Rc;

use crate::{
    ThornCompoundEntity, ThornEntity, ThornEntityRef, ThornEvent, ThornEventBase, ThornEventType,
};

pub struct ThornConnectHardpointsEvent {
    base: ThornEventBase,
    pub hardpoint: RefCell<Option<String>>,
    pub parent_hardpoint: RefCell<Option<String>>,
}

impl ThornConnectHardpointsEvent {
    pub fn new(
        entity: ThornEntityRef,
        target: Option<ThornEntityRef>,
    ) -> ThornConnectHardpointsEvent {
        ThornConnectHardpointsEvent {
            base: ThornEventBase::new(ThornEventType::ConnectHardpoints, entity, target),
            hardpoint: RefCell::new(None),
            parent_hardpoint: RefCell::new(None),
        }
    }
}

impl ThornEvent for ThornConnectHardpointsEvent {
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
            Some(control) => control.connect_hardpoints(&self),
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
            control.disconnect_hardpoints(&self);
        }
    }
}
