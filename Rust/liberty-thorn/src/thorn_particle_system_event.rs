use std::rc::Rc;

use crate::{
    ThornEntity, ThornEntityRef, ThornEvent, ThornEventBase, ThornEventType,
    ThornParticleSystemEntity,
};

pub struct ThornParticleSystemEvent {
    base: ThornEventBase,
}

impl ThornParticleSystemEvent {
    pub fn new(entity: ThornEntityRef, target: Option<ThornEntityRef>) -> ThornParticleSystemEvent {
        ThornParticleSystemEvent {
            base: ThornEventBase::new(ThornEventType::StartParticleSystem, entity, target),
        }
    }
}

impl ThornEvent for ThornParticleSystemEvent {
    fn base(&self) -> &ThornEventBase {
        &self.base
    }

    fn start(self: Rc<Self>, _now: u32) -> bool {
        let control = self
            .base
            .entity()
            .downcast_ref::<ThornParticleSystemEntity>()
            .and_then(|entity| entity.base().control());
        match control {
            Some(control) => control.start_particle_system(),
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
            .downcast_ref::<ThornParticleSystemEntity>()
            .and_then(|entity| entity.base().control())
        {
            control.stop_particle_system();
        }
    }
}
