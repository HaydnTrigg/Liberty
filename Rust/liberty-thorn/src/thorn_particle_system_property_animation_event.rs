use std::cell::Cell;
use std::rc::Rc;

use crate::thorn_event::interpolate_f32;
use crate::{
    ThornEntity, ThornEntityRef, ThornEvent, ThornEventBase, ThornEventType,
    ThornParticleSystemEntity,
};

pub struct ThornParticleSystemPropertyAnimationEvent {
    base: ThornEventBase,
    pub animates_parameter: Cell<bool>,
    pub target_parameter: Cell<f32>,
    start_parameter: Cell<f32>,
}

impl ThornParticleSystemPropertyAnimationEvent {
    pub fn new(
        entity: ThornEntityRef,
        target: Option<ThornEntityRef>,
    ) -> ThornParticleSystemPropertyAnimationEvent {
        ThornParticleSystemPropertyAnimationEvent {
            base: ThornEventBase::new(
                ThornEventType::StartParticleSystemPropertyAnimation,
                entity,
                target,
            ),
            animates_parameter: Cell::new(false),
            target_parameter: Cell::new(0.0),
            start_parameter: Cell::new(0.0),
        }
    }
}

impl ThornEvent for ThornParticleSystemPropertyAnimationEvent {
    fn base(&self) -> &ThornEventBase {
        &self.base
    }

    fn start(self: Rc<Self>, _now: u32) -> bool {
        if let Some(particle_system) = self
            .base
            .entity()
            .downcast_ref::<ThornParticleSystemEntity>()
        {
            if let Some(control) = particle_system.base().control() {
                particle_system.current_parameter.set(
                    control.get_particle_system_parameter(particle_system.current_parameter.get()),
                );
            }
            self.start_parameter
                .set(particle_system.current_parameter.get());
        }
        self.base.set_end_time();
        true
    }

    fn update(self: Rc<Self>, now: u32) -> bool {
        if self.animates_parameter.get() {
            let mut target = self.target_parameter.get();
            if let Some(target_entity) = self
                .base
                .target()
                .and_then(|target| target.downcast_ref::<ThornParticleSystemEntity>())
            {
                target = target_entity.current_parameter.get();
            }

            let percent = self.base.get_percent(now, true);
            if let Some(particle_system) = self
                .base
                .entity()
                .downcast_ref::<ThornParticleSystemEntity>()
            {
                particle_system.set_parameter(interpolate_f32(
                    self.start_parameter.get(),
                    target,
                    percent,
                ));
            }
        }
        self.base.is_running(now)
    }
}
