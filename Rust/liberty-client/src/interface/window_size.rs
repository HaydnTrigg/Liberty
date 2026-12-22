use crate::interface::Object3D;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;

#[derive(Clone, Copy, Default)]
pub struct WindowSize {
    pub x: f32,
    pub y: f32,
    pub z: f32,
}

impl WindowSize {
    pub fn new() -> Self {
        Self {
            x: Default::default(),
            y: Default::default(),
            z: Default::default(),
        }
    }
    pub fn new_x_y_z(x: f32, y: f32, z: f32) -> Self {
        Self { x, y, z }
    }
    pub fn hit(&self, box_transform: Transform, mouse: Vector) -> bool {
        if self.x == 0.0 && self.y == 0.0 && self.z == 0.0 {
            return false;
        }

        let origin = -box_transform.translation;
        let local_mouse = box_transform.inverse_rotate_translate(mouse);
        let direction = local_mouse - origin;
        if direction.x != 0.0 {
            let distance = -(origin.x / direction.x);
            if distance > 0.0 {
                let crossing = direction * distance + origin;
                if crossing.y.abs() < self.y && crossing.z.abs() < self.z {
                    return true;
                }
            }
        }
        if direction.y != 0.0 {
            let distance = -(origin.y / direction.y);
            if distance > 0.0 {
                let crossing = direction * distance + origin;
                if crossing.x.abs() < self.x && crossing.z.abs() < self.z {
                    return true;
                }
            }
        }
        if direction.z != 0.0 {
            let distance = -(origin.z / direction.z);
            if distance > 0.0 {
                let crossing = direction * distance + origin;
                if crossing.y.abs() < self.y && crossing.x.abs() < self.x {
                    return true;
                }
            }
        }
        false
    }
    pub fn set(&mut self, model: &Rc<Object3D>) {
        let mut bounds = [0.0; 6];
        if !model.get_bounding_box(&mut bounds) {
            return;
        }

        self.x = bounds[0];
        self.y = bounds[2];
        self.z = 0.0;
    }
}

impl From<WindowSize> for Vector {
    fn from(value: WindowSize) -> Vector {
        Vector::new(value.x, value.y, value.z)
    }
}

impl From<Vector> for WindowSize {
    fn from(value: Vector) -> WindowSize {
        Self::new_x_y_z(value.x, value.y, value.z)
    }
}
