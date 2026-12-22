use std::cell::Cell;
use std::rc::Rc;

use crate::thorn_event::interpolate_f32;
use crate::{
    CameraPropertyIndex, PropertySet, ThornCameraEntity, ThornCameraProperties, ThornEntity,
    ThornEntityRef, ThornEntityType, ThornEvent, ThornEventBase, ThornEventType,
};

pub struct ThornCameraPropertyAnimationEvent {
    base: ThornEventBase,
    pub animated_properties: Cell<PropertySet<CameraPropertyIndex>>,
    pub target_properties: Cell<ThornCameraProperties>,
    start_properties: Cell<ThornCameraProperties>,
}

impl ThornCameraPropertyAnimationEvent {
    pub fn new(
        entity: ThornEntityRef,
        target: Option<ThornEntityRef>,
    ) -> ThornCameraPropertyAnimationEvent {
        ThornCameraPropertyAnimationEvent {
            base: ThornEventBase::new(ThornEventType::StartCameraPropertyAnimation, entity, target),
            animated_properties: Cell::new(PropertySet::new()),
            target_properties: Cell::new(ThornCameraProperties::default()),
            start_properties: Cell::new(ThornCameraProperties::default()),
        }
    }

    fn fetch_properties(camera: &ThornCameraEntity) -> ThornCameraProperties {
        if let Some(control) = camera.base().control() {
            let mut current = camera.current.get();
            current.horizontal_fov = control.get_horizontal_fov(current.horizontal_fov);
            camera.current.set(current);
            let mut current = camera.current.get();
            current.near_plane = control.get_near_plane_distance(current.near_plane);
            camera.current.set(current);
            let mut current = camera.current.get();
            current.far_plane = control.get_far_plane_distance(current.far_plane);
            camera.current.set(current);
            let mut current = camera.current.get();
            current.aspect_ratio = control.get_v_to_h_aspect_ratio(current.aspect_ratio);
            camera.current.set(current);
        }
        camera.current.get()
    }
}

fn as_camera(entity: &ThornEntityRef) -> Option<&ThornCameraEntity> {
    entity
        .downcast_ref::<ThornCameraEntity>()
        .filter(|camera| camera.base().entity_type.get() == ThornEntityType::Camera)
}

impl ThornEvent for ThornCameraPropertyAnimationEvent {
    fn base(&self) -> &ThornEventBase {
        &self.base
    }

    fn start(self: Rc<Self>, _now: u32) -> bool {
        if let Some(camera) = as_camera(self.base.entity()) {
            self.start_properties
                .set(ThornCameraPropertyAnimationEvent::fetch_properties(camera));
        }
        self.base.set_end_time();
        true
    }

    fn update(self: Rc<Self>, now: u32) -> bool {
        if !self.animated_properties.get().is_empty() {
            let mut target = self.target_properties.get();
            if let Some(target_entity) = self.base.target().and_then(as_camera) {
                target = ThornCameraPropertyAnimationEvent::fetch_properties(target_entity);
            }

            if let Some(camera) = self.base.entity().downcast_ref::<ThornCameraEntity>() {
                let percent = self.base.get_percent(now, true);
                let mask = self.animated_properties.get();
                let mut properties = camera.current.get();
                let start = self.start_properties.get();

                if mask.contains(CameraPropertyIndex::HorizontalFov) {
                    properties.horizontal_fov =
                        interpolate_f32(start.horizontal_fov, target.horizontal_fov, percent);
                }
                if mask.contains(CameraPropertyIndex::Aspect) {
                    properties.aspect_ratio =
                        interpolate_f32(start.aspect_ratio, target.aspect_ratio, percent);
                }
                if mask.contains(CameraPropertyIndex::Near) {
                    properties.near_plane =
                        interpolate_f32(start.near_plane, target.near_plane, percent);
                }
                if mask.contains(CameraPropertyIndex::Far) {
                    properties.far_plane =
                        interpolate_f32(start.far_plane, target.far_plane, percent);
                }

                camera.set_properties(properties);
            }
        }
        self.base.is_running(now)
    }
}
