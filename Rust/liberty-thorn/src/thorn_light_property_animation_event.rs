use std::cell::Cell;
use std::rc::Rc;

use crate::thorn_event::{interpolate_f32, interpolate_i32, interpolate_vector};
use crate::{
    LightPropertyIndex, PropertySet, ThornEntity, ThornEntityRef, ThornEntityType, ThornEvent,
    ThornEventBase, ThornEventType, ThornLightEntity, ThornLightProperties, ThornSceneEntity,
};

pub struct ThornLightPropertyAnimationEvent {
    base: ThornEventBase,
    pub animated_properties: Cell<PropertySet<LightPropertyIndex>>,
    pub target_properties: Cell<ThornLightProperties>,
    start_properties: Cell<ThornLightProperties>,
}

impl ThornLightPropertyAnimationEvent {
    pub fn new(
        entity: ThornEntityRef,
        target: Option<ThornEntityRef>,
    ) -> ThornLightPropertyAnimationEvent {
        ThornLightPropertyAnimationEvent {
            base: ThornEventBase::new(ThornEventType::StartLightPropertyAnimation, entity, target),
            animated_properties: Cell::new(PropertySet::new()),
            target_properties: Cell::new(ThornLightProperties::default()),
            start_properties: Cell::new(ThornLightProperties::default()),
        }
    }

    fn animate(
        &self,
        properties: &mut ThornLightProperties,
        target: &ThornLightProperties,
        percent: f32,
    ) {
        let mask = self.animated_properties.get();
        let start = self.start_properties.get();
        let start_light = &start.d3d_light;
        let target_light = &target.d3d_light;
        let light = &mut properties.d3d_light;

        if mask.contains(LightPropertyIndex::Range) {
            light.range = interpolate_f32(start_light.range, target_light.range, percent);
        }
        if mask.contains(LightPropertyIndex::Cutoff) {
            light.phi = interpolate_f32(start_light.phi, target_light.phi, percent);
        }
        if mask.contains(LightPropertyIndex::Type) && percent >= 1.0 {
            light.r#type = target_light.r#type;
        }
        if mask.contains(LightPropertyIndex::Theta) {
            light.theta = interpolate_f32(start_light.theta, target_light.theta, percent);
        }
        if mask.contains(LightPropertyIndex::Specular) {
            light.specular.r =
                interpolate_f32(start_light.specular.r, target_light.specular.r, percent);
            light.specular.g =
                interpolate_f32(start_light.specular.g, target_light.specular.g, percent);
            light.specular.b =
                interpolate_f32(start_light.specular.b, target_light.specular.b, percent);
        }
        if mask.contains(LightPropertyIndex::Ambient) {
            light.ambient.r =
                interpolate_f32(start_light.ambient.r, target_light.ambient.r, percent);
            light.ambient.g =
                interpolate_f32(start_light.ambient.g, target_light.ambient.g, percent);
            light.ambient.b =
                interpolate_f32(start_light.ambient.b, target_light.ambient.b, percent);
        }
        if mask.contains(LightPropertyIndex::Diffuse) {
            light.diffuse.r =
                interpolate_f32(start_light.diffuse.r, target_light.diffuse.r, percent);
            light.diffuse.g =
                interpolate_f32(start_light.diffuse.g, target_light.diffuse.g, percent);
            light.diffuse.b =
                interpolate_f32(start_light.diffuse.b, target_light.diffuse.b, percent);
        }
        if mask.contains(LightPropertyIndex::Attenuation) {
            light.constant_attenuation = interpolate_f32(
                start_light.constant_attenuation,
                target_light.constant_attenuation,
                percent,
            );
            light.linear_attenuation = interpolate_f32(
                start_light.linear_attenuation,
                target_light.linear_attenuation,
                percent,
            );
            light.quadratic_attenuation = interpolate_f32(
                start_light.quadratic_attenuation,
                target_light.quadratic_attenuation,
                percent,
            );
        }
        if mask.contains(LightPropertyIndex::Color) {
            properties.color.r = interpolate_i32(start.color.r, target.color.r, percent);
            properties.color.g = interpolate_i32(start.color.g, target.color.g, percent);
            properties.color.b = interpolate_i32(start.color.b, target.color.b, percent);
        }
        if mask.contains(LightPropertyIndex::Infinite) && percent >= 1.0 {
            properties.infinite = target.infinite;
        }
        if mask.contains(LightPropertyIndex::Direction) {
            properties.direction = interpolate_vector(start.direction, target.direction, percent);
        }
        if mask.contains(LightPropertyIndex::IsOn) && percent >= 1.0 {
            properties.is_on = target.is_on;
        }
    }
}

fn as_scene(entity: &ThornEntityRef) -> Option<&ThornSceneEntity> {
    entity
        .downcast_ref::<ThornSceneEntity>()
        .filter(|scene| scene.base().entity_type.get() == ThornEntityType::Scene)
}

impl ThornEvent for ThornLightPropertyAnimationEvent {
    fn base(&self) -> &ThornEventBase {
        &self.base
    }

    fn start(self: Rc<Self>, _now: u32) -> bool {
        if let Some(light) = self.base.entity().downcast_ref::<ThornLightEntity>() {
            self.start_properties.set(light.get_properties());
        } else if let Some(scene) = as_scene(self.base.entity()) {
            let start = ThornLightProperties {
                color: scene.current.get().ambient,
                ..Default::default()
            };
            self.start_properties.set(start);
        }
        self.base.set_end_time();
        true
    }

    fn update(self: Rc<Self>, now: u32) -> bool {
        if !self.animated_properties.get().is_empty() {
            let mut target = self.target_properties.get();
            if let Some(target_light) = self
                .base
                .target()
                .and_then(|target| target.downcast_ref::<ThornLightEntity>())
            {
                target = target_light.get_properties();
            } else if let Some(target_scene) = self.base.target().and_then(as_scene) {
                target.color = target_scene.current.get().ambient;
            }

            let percent = self.base.get_percent(now, true);
            let entity = self.base.entity();
            let light = entity.downcast_ref::<ThornLightEntity>();
            let scene = if entity.base().entity_type.get() == ThornEntityType::Scene {
                entity.downcast_ref::<ThornSceneEntity>()
            } else {
                None
            };

            let mut properties = ThornLightProperties::default();
            if let Some(light) = light {
                properties = light.current.get();
            } else if let Some(scene) = scene {
                properties.color = scene.current.get().ambient;
            }

            self.animate(&mut properties, &target, percent);

            if let Some(light) = light {
                light.set_properties(properties);
            } else if let Some(scene) = scene {
                let mut scene_properties = scene.current.get();
                scene_properties.ambient = properties.color;
                scene.set_properties(scene_properties);
            }
        }
        self.base.is_running(now)
    }
}
