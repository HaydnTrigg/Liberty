use crate::interface::Object3D;
use glam::{Affine3, Vec3};
use std::cell::Cell;
use std::rc::Rc;

pub fn window_size_hit(half_size: Vec3, box_transform: Affine3, mouse: Vec3) -> bool {
    if half_size == Vec3::ZERO {
        return false;
    }

    let origin = -box_transform.translation;
    let direction = box_transform.inverse().transform_point3(mouse) - origin;
    (0..3).any(|axis| {
        if direction[axis] == 0.0 {
            return false;
        }
        let distance = -(origin[axis] / direction[axis]);
        let mut limit = half_size;
        limit[axis] = f32::INFINITY;
        distance > 0.0 && (direction * distance + origin).abs().cmplt(limit).all()
    })
}

pub fn set_window_size(size: &Cell<Vec3>, model: &Rc<Object3D>) {
    let mut bounds = [0.0; 6];
    if model.get_bounding_box(&mut bounds) {
        size.set(Vec3::new(bounds[0], bounds[2], 0.0));
    }
}
