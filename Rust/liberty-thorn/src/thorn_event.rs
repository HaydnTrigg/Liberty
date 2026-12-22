use std::any::Any;
use std::cell::{Cell, RefCell};
use std::rc::Rc;

use liberty_engine::mathematics::{Transform, Vector};
use liberty_files::ini::Numbers;

use crate::thorn_scene::ThornScene;
use crate::{
    ParameterCurve, ThornAttachEntityEvent, ThornAudioPropertyAnimationEvent,
    ThornCameraPropertyAnimationEvent, ThornCompoundEntity, ThornConnectHardpointsEvent,
    ThornEntity, ThornEntityBase, ThornEntityRef, ThornEntityType, ThornEventType,
    ThornFloorHeightAnimationEvent, ThornFogPropertyAnimationEvent, ThornIKEvent,
    ThornLightPropertyAnimationEvent, ThornMotionEvent, ThornParticleSystemEvent,
    ThornParticleSystemPropertyAnimationEvent, ThornPathAnimationEvent,
    ThornReverbPropertyAnimationEvent, ThornSetCameraEvent, ThornSoundEvent,
    ThornSpatialPropertyAnimationEvent, ThornSubSceneEvent, ThornSubtitleEvent, ThornTargetType,
};

pub type ThornEventRef = Rc<dyn ThornEvent>;

pub trait ThornEvent: Any {
    fn base(&self) -> &ThornEventBase;

    #[doc(hidden)]
    fn start(self: Rc<Self>, now: u32) -> bool;

    #[doc(hidden)]
    fn stop(self: Rc<Self>) {}

    #[doc(hidden)]
    fn update(self: Rc<Self>, now: u32) -> bool;
}

impl dyn ThornEvent {
    pub fn is<T: ThornEvent>(&self) -> bool {
        (self as &dyn Any).is::<T>()
    }

    pub fn downcast_ref<T: ThornEvent>(&self) -> Option<&T> {
        (self as &dyn Any).downcast_ref::<T>()
    }

    pub fn downcast_rc<T: ThornEvent>(self: &Rc<Self>) -> Option<Rc<T>> {
        let any: Rc<dyn Any> = self.clone();
        any.downcast::<T>().ok()
    }
}

pub(crate) fn create(
    r#type: ThornEventType,
    entity: ThornEntityRef,
    target: Option<ThornEntityRef>,
) -> Option<ThornEventRef> {
    Some(match r#type {
        ThornEventType::SetCamera => Rc::new(ThornSetCameraEvent::new(entity, target)),
        ThornEventType::StartSound => Rc::new(ThornSoundEvent::new(entity, target)),
        ThornEventType::StartLightPropertyAnimation => {
            Rc::new(ThornLightPropertyAnimationEvent::new(entity, target))
        }
        ThornEventType::StartCameraPropertyAnimation => {
            Rc::new(ThornCameraPropertyAnimationEvent::new(entity, target))
        }
        ThornEventType::StartPathAnimation => Rc::new(ThornPathAnimationEvent::new(entity, target)),
        ThornEventType::StartSpatialPropertyAnimation => {
            Rc::new(ThornSpatialPropertyAnimationEvent::new(entity, target))
        }
        ThornEventType::AttachEntity => Rc::new(ThornAttachEntityEvent::new(entity, target)),
        ThornEventType::ConnectHardpoints => {
            Rc::new(ThornConnectHardpointsEvent::new(entity, target))
        }
        ThornEventType::StartMotion => Rc::new(ThornMotionEvent::new(entity, target)),
        ThornEventType::StartIK => Rc::new(ThornIKEvent::new(entity, target)),
        ThornEventType::StartSubScene => Rc::new(ThornSubSceneEvent::new(entity, target)),
        ThornEventType::StartParticleSystem => {
            Rc::new(ThornParticleSystemEvent::new(entity, target))
        }
        ThornEventType::StartParticleSystemPropertyAnimation => Rc::new(
            ThornParticleSystemPropertyAnimationEvent::new(entity, target),
        ),
        ThornEventType::StartAudioPropertyAnimation => {
            Rc::new(ThornAudioPropertyAnimationEvent::new(entity, target))
        }
        ThornEventType::StartFogPropertyAnimation => {
            Rc::new(ThornFogPropertyAnimationEvent::new(entity, target))
        }
        ThornEventType::StartReverbPropertyAnimation => {
            Rc::new(ThornReverbPropertyAnimationEvent::new(entity, target))
        }
        ThornEventType::StartFloorHeightAnimation => {
            Rc::new(ThornFloorHeightAnimationEvent::new(entity, target))
        }
        ThornEventType::Subtitle => Rc::new(ThornSubtitleEvent::new(entity, target)),
        _ => return None,
    })
}

pub struct ThornEventBase {
    pub event_time: Cell<u32>,
    pub use_script_duration: Cell<bool>,
    pub event_flags: Cell<u32>,
    pub duration: Cell<i32>,
    pub parameter_curve: RefCell<Option<Rc<dyn ParameterCurve>>>,
    pub parameter_curve_period: Cell<i32>,
    event_type: ThornEventType,
    entity: ThornEntityRef,
    target: Option<ThornEntityRef>,
    scene: RefCell<Option<Rc<ThornScene>>>,
    end_time: Cell<i32>,
}

impl ThornEventBase {
    pub(crate) fn new(
        r#type: ThornEventType,
        entity: ThornEntityRef,
        target: Option<ThornEntityRef>,
    ) -> ThornEventBase {
        ThornEventBase {
            event_time: Cell::new(0),
            use_script_duration: Cell::new(false),
            event_flags: Cell::new(0),
            duration: Cell::new(0),
            parameter_curve: RefCell::new(None),
            parameter_curve_period: Cell::new(-1),
            event_type: r#type,
            entity,
            target,
            scene: RefCell::new(None),
            end_time: Cell::new(0),
        }
    }

    pub fn event_type(&self) -> ThornEventType {
        self.event_type
    }

    pub fn entity(&self) -> &ThornEntityRef {
        &self.entity
    }

    pub fn target(&self) -> Option<&ThornEntityRef> {
        self.target.as_ref()
    }

    pub fn entity_index(&self) -> i32 {
        self.entity.base().index()
    }

    pub fn target_entity_index(&self) -> i32 {
        match &self.target {
            Some(target) => target.base().index(),
            None => ThornEntityBase::INVALID_INDEX,
        }
    }

    pub(crate) fn scene(&self) -> Option<Rc<ThornScene>> {
        self.scene.borrow().clone()
    }

    pub(crate) fn set_scene(&self, scene: Option<Rc<ThornScene>>) {
        *self.scene.borrow_mut() = scene;
    }

    pub(crate) fn end_time(&self) -> i32 {
        self.end_time.get()
    }

    pub(crate) fn set_end_time_value(&self, end_time: i32) {
        self.end_time.set(end_time);
    }

    pub(crate) fn parameter_curve(&self) -> Option<Rc<dyn ParameterCurve>> {
        self.parameter_curve.borrow().clone()
    }

    pub(crate) fn set_end_time(&self) {
        self.end_time.set(if self.use_script_duration.get() {
            -1
        } else {
            self.duration
                .get()
                .wrapping_add(self.event_time.get() as i32)
        });
    }

    pub(crate) fn is_running(&self, now: u32) -> bool {
        now < self.end_time.get() as u32 || self.end_time.get() < 0
    }

    pub(crate) fn get_percent(&self, now: u32, use_period: bool) -> f32 {
        if self.duration.get() != 0 {
            let elapsed = now.wrapping_sub(self.event_time.get());
            if let Some(curve) = self.parameter_curve() {
                if use_period && self.parameter_curve_period.get() > 0 {
                    return curve.evaluate_step(elapsed as i32, self.parameter_curve_period.get());
                }
                return curve.evaluate(elapsed as f32 / self.duration.get() as f32);
            }
            return elapsed as f32 / self.duration.get() as f32;
        }
        1.0
    }

    pub(crate) fn get_part_transform(
        &self,
        entity: &ThornEntityRef,
        target_type: ThornTargetType,
        target_part: Option<&str>,
        transform: &mut Transform,
    ) -> bool {
        let Some(target_part) = target_part else {
            return false;
        };
        if target_type == ThornTargetType::Root {
            return false;
        }
        let r#type = entity.base().entity_type.get();
        if r#type != ThornEntityType::Deformable && r#type != ThornEntityType::Compound {
            return false;
        }
        let Some(compound) = entity.downcast_ref::<ThornCompoundEntity>() else {
            return false;
        };
        let Some(control) = compound.base().control() else {
            return false;
        };

        *transform = control.get_part_transform(target_type, Some(target_part), *transform);
        if let Some(scene) = self.scene() {
            *transform = scene.transform.get().inverse() * *transform;
        }
        true
    }

    #[cfg(feature = "testing")]
    pub fn end_time_for_testing(&self) -> i32 {
        self.end_time.get()
    }
}

pub(crate) fn interpolate_f32(start: f32, target: f32, percent: f32) -> f32 {
    ((target as f64 - start as f64) * percent as f64 + start as f64) as f32
}

pub(crate) fn interpolate_i32(start: i32, target: i32, percent: f32) -> i32 {
    Numbers::truncate_to_int(target.wrapping_sub(start) as f64 * percent as f64 + start as f64)
}

pub(crate) fn interpolate_u32(start: u32, target: u32, percent: f32) -> u32 {
    Numbers::truncate_to_int(target.wrapping_sub(start) as f64 * percent as f64 + start as f64)
        as u32
}

pub(crate) fn interpolate_vector(start: Vector, target: Vector, percent: f32) -> Vector {
    Vector::new(
        interpolate_f32(start.x, target.x, percent),
        interpolate_f32(start.y, target.y, percent),
        interpolate_f32(start.z, target.z, percent),
    )
}

pub(crate) fn get_step(percent: f32, last_percent: &Cell<f32>) -> f32 {
    let delta = percent as f64 - last_percent.get() as f64;
    if delta == 0.0 {
        return 0.0;
    }
    if percent < 1.0 {
        let remaining = 1.0 - last_percent.get() as f64;
        last_percent.set(percent);
        return if remaining == 0.0 {
            1.0
        } else {
            (delta / remaining) as f32
        };
    }
    1.0
}
