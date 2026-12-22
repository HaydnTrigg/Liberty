use std::rc::Rc;

use crate::{
    ThornCameraEntity, ThornEntity, ThornEntityRef, ThornEvent, ThornEventBase, ThornEventType,
};

pub struct ThornSetCameraEvent {
    base: ThornEventBase,
}

impl ThornSetCameraEvent {
    pub fn new(entity: ThornEntityRef, target: Option<ThornEntityRef>) -> ThornSetCameraEvent {
        ThornSetCameraEvent {
            base: ThornEventBase::new(ThornEventType::SetCamera, entity, target),
        }
    }
}

impl ThornEvent for ThornSetCameraEvent {
    fn base(&self) -> &ThornEventBase {
        &self.base
    }

    fn start(self: Rc<Self>, _now: u32) -> bool {
        let monitor = self.base.entity().downcast_rc::<ThornCameraEntity>();
        let camera = self
            .base
            .target()
            .and_then(|target| target.downcast_rc::<ThornCameraEntity>());
        if let (Some(monitor), Some(camera)) = (monitor, camera) {
            if camera.add_link(&monitor) {
                monitor.remove_links();
                monitor.add_link(&camera);
            }
            if let Some(control) = camera.base().control() {
                let mut current = camera.current.get();
                current.horizontal_fov = control.get_horizontal_fov(current.horizontal_fov);
                camera.current.set(current);
                let mut current = camera.current.get();
                current.aspect_ratio = control.get_v_to_h_aspect_ratio(current.aspect_ratio);
                camera.current.set(current);
                let mut current = camera.current.get();
                current.near_plane = control.get_near_plane_distance(current.near_plane);
                camera.current.set(current);
                let mut current = camera.current.get();
                current.far_plane = control.get_far_plane_distance(current.far_plane);
                camera.current.set(current);
            }
            monitor.set_properties(camera.current.get());
            monitor.set_position(camera.base().get_position());
            monitor.set_orientation(camera.base().get_orientation());
        }
        false
    }

    fn update(self: Rc<Self>, _now: u32) -> bool {
        false
    }
}
