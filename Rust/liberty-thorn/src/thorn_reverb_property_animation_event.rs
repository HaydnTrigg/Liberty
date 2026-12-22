use std::cell::Cell;
use std::rc::Rc;

use liberty_platform::EaxEnvironment;

use crate::thorn_event::interpolate_f32;
use crate::{
    PropertySet, ReverbPropertyIndex, ThornEntity, ThornEntityRef, ThornEntityType, ThornEvent,
    ThornEventBase, ThornEventType, ThornReverbProperties, ThornSceneEntity,
};

pub struct ThornReverbPropertyAnimationEvent {
    base: ThornEventBase,
    pub animated_properties: Cell<PropertySet<ReverbPropertyIndex>>,
    pub target_properties: Cell<ThornReverbProperties>,
    start_properties: Cell<ThornReverbProperties>,
}

impl ThornReverbPropertyAnimationEvent {
    pub fn new(
        entity: ThornEntityRef,
        target: Option<ThornEntityRef>,
    ) -> ThornReverbPropertyAnimationEvent {
        ThornReverbPropertyAnimationEvent {
            base: ThornEventBase::new(ThornEventType::StartReverbPropertyAnimation, entity, target),
            animated_properties: Cell::new(PropertySet::new()),
            target_properties: Cell::new(ThornReverbProperties::default()),
            start_properties: Cell::new(ThornReverbProperties::default()),
        }
    }
}

fn as_scene(entity: &ThornEntityRef) -> Option<&ThornSceneEntity> {
    entity
        .downcast_ref::<ThornSceneEntity>()
        .filter(|scene| scene.base().entity_type.get() == ThornEntityType::Scene)
}

impl ThornEvent for ThornReverbPropertyAnimationEvent {
    fn base(&self) -> &ThornEventBase {
        &self.base
    }

    fn start(self: Rc<Self>, _now: u32) -> bool {
        if let Some(scene) = as_scene(self.base.entity()) {
            if let Some(control) = scene.base().control() {
                self.start_properties
                    .set(control.get_reverb(self.start_properties.get()));
            } else {
                let mut start = self.start_properties.get();
                start.environment = EaxEnvironment::Generic;
                start.volume = 0.0;
                start.decay = 1.0;
                start.damping = 1.0;
                self.start_properties.set(start);
            }
        }
        self.base.set_end_time();
        true
    }

    fn update(self: Rc<Self>, now: u32) -> bool {
        if !self.animated_properties.get().is_empty() {
            let target = self.target_properties.get();
            let percent = self.base.get_percent(now, false);
            let mask = self.animated_properties.get();

            if let Some(scene) = as_scene(self.base.entity())
                && let Some(reverb) = scene.base().control()
            {
                let start = self.start_properties.get();
                let mut properties = start;

                if percent >= 1.0 && mask.contains(ReverbPropertyIndex::Environment) {
                    properties.environment = target.environment;
                }
                if mask.contains(ReverbPropertyIndex::Volume) {
                    properties.volume = interpolate_f32(start.volume, target.volume, percent);
                }
                if mask.contains(ReverbPropertyIndex::Decay) {
                    properties.decay = interpolate_f32(start.decay, target.decay, percent);
                }
                if mask.contains(ReverbPropertyIndex::Damping) {
                    properties.damping = interpolate_f32(start.damping, target.damping, percent);
                }

                reverb.set_reverb(
                    properties.environment,
                    properties.volume,
                    properties.decay,
                    properties.damping,
                );
            }
        }
        self.base.is_running(now)
    }
}
