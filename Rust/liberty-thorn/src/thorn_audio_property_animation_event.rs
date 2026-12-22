use std::cell::Cell;
use std::rc::Rc;

use crate::thorn_event::{interpolate_f32, interpolate_u32};
use crate::{
    AudioPropertyIndex, PropertySet, ThornAudioProperties, ThornEntityRef, ThornEvent,
    ThornEventBase, ThornEventType, ThornSoundEntity,
};

pub struct ThornAudioPropertyAnimationEvent {
    base: ThornEventBase,
    pub animated_properties: Cell<PropertySet<AudioPropertyIndex>>,
    pub target_properties: Cell<ThornAudioProperties>,
    start_properties: Cell<ThornAudioProperties>,
}

impl ThornAudioPropertyAnimationEvent {
    pub fn new(
        entity: ThornEntityRef,
        target: Option<ThornEntityRef>,
    ) -> ThornAudioPropertyAnimationEvent {
        ThornAudioPropertyAnimationEvent {
            base: ThornEventBase::new(ThornEventType::StartAudioPropertyAnimation, entity, target),
            animated_properties: Cell::new(PropertySet::new()),
            target_properties: Cell::new(ThornAudioProperties {
                minimum_distance: 50.0,
                maximum_distance: 1000.0,
                inside_cone_angle: 360,
                outside_cone_angle: 360,
                ..ThornAudioProperties::default()
            }),
            start_properties: Cell::new(ThornAudioProperties::default()),
        }
    }
}

impl ThornEvent for ThornAudioPropertyAnimationEvent {
    fn base(&self) -> &ThornEventBase {
        &self.base
    }

    fn start(self: Rc<Self>, _now: u32) -> bool {
        if let Some(sound) = self.base.entity().downcast_ref::<ThornSoundEntity>() {
            self.start_properties.set(sound.get_properties());
        }
        self.base.set_end_time();
        true
    }

    fn update(self: Rc<Self>, now: u32) -> bool {
        if !self.animated_properties.get().is_empty() {
            let mut target = self.target_properties.get();
            if let Some(target_entity) = self
                .base
                .target()
                .and_then(|target| target.downcast_ref::<ThornSoundEntity>())
            {
                target = target_entity.current.get();
            }

            if let Some(sound) = self.base.entity().downcast_ref::<ThornSoundEntity>() {
                let percent = self.base.get_percent(now, true);
                let mask = self.animated_properties.get();
                let mut properties = sound.current.get();
                let start = self.start_properties.get();

                if mask.contains(AudioPropertyIndex::Attenuation) {
                    properties.attenuation =
                        interpolate_f32(start.attenuation, target.attenuation, percent);
                }
                if mask.contains(AudioPropertyIndex::Pan) {
                    properties.pan = interpolate_f32(start.pan, target.pan, percent);
                }
                if mask.contains(AudioPropertyIndex::MinimumDistance) {
                    properties.minimum_distance =
                        interpolate_f32(start.minimum_distance, target.minimum_distance, percent);
                }
                if mask.contains(AudioPropertyIndex::MaximumDistance) {
                    properties.maximum_distance =
                        interpolate_f32(start.maximum_distance, target.maximum_distance, percent);
                }
                if mask.contains(AudioPropertyIndex::InsideConeAngle) {
                    properties.inside_cone_angle =
                        interpolate_u32(start.inside_cone_angle, target.inside_cone_angle, percent);
                }
                if mask.contains(AudioPropertyIndex::OutsideConeAngle) {
                    properties.outside_cone_angle = interpolate_u32(
                        start.outside_cone_angle,
                        target.outside_cone_angle,
                        percent,
                    );
                }
                if mask.contains(AudioPropertyIndex::OutsideConeAttenuation) {
                    properties.outside_cone_attenuation = interpolate_f32(
                        start.outside_cone_attenuation,
                        target.outside_cone_attenuation,
                        percent,
                    );
                }
                if mask.contains(AudioPropertyIndex::ReverbMix) {
                    properties.reverb_mix =
                        interpolate_f32(start.reverb_mix, target.reverb_mix, percent);
                }

                sound.set_properties(properties);
            }
        }
        self.base.is_running(now)
    }
}
