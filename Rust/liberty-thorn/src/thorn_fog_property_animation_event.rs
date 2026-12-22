use std::cell::Cell;
use std::rc::Rc;

use crate::thorn_event::{interpolate_f32, interpolate_i32};
use crate::{
    FogPropertyIndex, PropertySet, ThornEntity, ThornEntityRef, ThornEntityType, ThornEvent,
    ThornEventBase, ThornEventType, ThornFogProperties, ThornSceneEntity,
};

pub struct ThornFogPropertyAnimationEvent {
    base: ThornEventBase,
    pub animated_properties: Cell<PropertySet<FogPropertyIndex>>,
    pub target_properties: Cell<ThornFogProperties>,
    start_properties: Cell<ThornFogProperties>,
}

impl ThornFogPropertyAnimationEvent {
    pub fn new(
        entity: ThornEntityRef,
        target: Option<ThornEntityRef>,
    ) -> ThornFogPropertyAnimationEvent {
        ThornFogPropertyAnimationEvent {
            base: ThornEventBase::new(ThornEventType::StartFogPropertyAnimation, entity, target),
            animated_properties: Cell::new(PropertySet::new()),
            target_properties: Cell::new(ThornFogProperties::default()),
            start_properties: Cell::new(ThornFogProperties::default()),
        }
    }
}

fn as_scene(entity: &ThornEntityRef) -> Option<&ThornSceneEntity> {
    entity
        .downcast_ref::<ThornSceneEntity>()
        .filter(|scene| scene.base().entity_type.get() == ThornEntityType::Scene)
}

impl ThornEvent for ThornFogPropertyAnimationEvent {
    fn base(&self) -> &ThornEventBase {
        &self.base
    }

    fn start(self: Rc<Self>, _now: u32) -> bool {
        if let Some(scene) = as_scene(self.base.entity()) {
            if let Some(control) = scene.base().control() {
                let mut current = scene.current.get();
                current.fog = control.get_fog_properties(current.fog);
                scene.current.set(current);
            }
            self.start_properties.set(scene.current.get().fog);
        }
        self.base.set_end_time();
        true
    }

    fn update(self: Rc<Self>, now: u32) -> bool {
        if !self.animated_properties.get().is_empty() {
            let target = self.target_properties.get();
            let percent = self.base.get_percent(now, true);
            let mask = self.animated_properties.get();

            if let Some(scene) = as_scene(self.base.entity()) {
                let mut properties = scene.current.get();
                let start = self.start_properties.get();

                if percent >= 1.0 {
                    if mask.contains(FogPropertyIndex::IsOn) {
                        properties.fog.fog_on = target.fog_on;
                    }
                    if mask.contains(FogPropertyIndex::Table) {
                        properties.fog.fog_table = target.fog_table;
                    }
                    if mask.contains(FogPropertyIndex::Mode) {
                        properties.fog.fog_mode = target.fog_mode;
                    }
                }

                if mask.contains(FogPropertyIndex::Start) {
                    properties.fog.fog_start =
                        interpolate_f32(start.fog_start, target.fog_start, percent);
                }
                if mask.contains(FogPropertyIndex::End) {
                    properties.fog.fog_end =
                        interpolate_f32(start.fog_end, target.fog_end, percent);
                }
                if mask.contains(FogPropertyIndex::Density) {
                    properties.fog.fog_density =
                        interpolate_f32(start.fog_density, target.fog_density, percent);
                }
                if mask.contains(FogPropertyIndex::Color) {
                    properties.fog.fog_color.r =
                        interpolate_i32(start.fog_color.r, target.fog_color.r, percent);
                    properties.fog.fog_color.g =
                        interpolate_i32(start.fog_color.g, target.fog_color.g, percent);
                    properties.fog.fog_color.b =
                        interpolate_i32(start.fog_color.b, target.fog_color.b, percent);
                }

                scene.set_properties(properties);
                scene.set_fog(mask);
            }
        }
        self.base.is_running(now)
    }
}
