use std::cell::Cell;
use std::rc::Rc;

use super::{FxAnimatedSingle, FxAnimatedSingleRamp};
use glam::{Affine3, Mat3, Vec3};

const DEFAULT_VALUES: [f32; 9] = [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 1.0, 1.0, 1.0];

pub(crate) struct FxAnimatedTransform {
    channels: [FxAnimatedSingleRamp; 9],
    translation_constant: Cell<bool>,
    rotation_constant: Cell<bool>,
    scale_constant: Cell<bool>,
}

impl FxAnimatedTransform {
    pub const CHANNEL_COUNT: i32 = 9;

    pub fn new() -> FxAnimatedTransform {
        let transform = FxAnimatedTransform {
            channels: std::array::from_fn(|index| {
                FxAnimatedSingleRamp::constant(DEFAULT_VALUES[index])
            }),
            translation_constant: Cell::new(true),
            rotation_constant: Cell::new(true),
            scale_constant: Cell::new(true),
        };
        transform.reset();
        transform
    }

    pub fn is_identity(&self) -> bool {
        self.translation_constant.get() && self.rotation_constant.get() && self.scale_constant.get()
    }

    pub fn get_channel(&self, index: i32) -> &FxAnimatedSingleRamp {
        &self.channels[index as usize]
    }

    pub fn reset(&self) {
        for (channel, default_value) in self.channels.iter().zip(DEFAULT_VALUES) {
            channel.clear();
            let curve = FxAnimatedSingle::new();
            curve.set_default_value(default_value);
            channel.add_key(0.0, Rc::new(curve));
        }
        self.translation_constant.set(true);
        self.rotation_constant.set(true);
        self.scale_constant.set(true);
    }

    pub fn update_constants(&self) {
        self.translation_constant
            .set(self.is_constant(0) && self.is_constant(1) && self.is_constant(2));
        self.rotation_constant
            .set(self.is_constant(3) && self.is_constant(4) && self.is_constant(5));
        self.scale_constant
            .set(self.is_constant(6) && self.is_constant(7) && self.is_constant(8));
    }

    pub fn sample(&self, parameter: f32, time: f32) -> Affine3 {
        let mut result = Affine3::IDENTITY;
        if self.is_identity() {
            return result;
        }
        if !self.rotation_constant.get() {
            let yaw = self.channels[4].sample(parameter, time);
            let roll = self.channels[5].sample(parameter, time);
            let pitch = self.channels[3].sample(parameter, time);
            result.matrix3 = Mat3::from_rotation_z(roll.to_radians())
                * Mat3::from_rotation_x(pitch.to_radians())
                * Mat3::from_rotation_y(yaw.to_radians());
        }
        if !self.scale_constant.get() {
            let mut scale = Affine3::IDENTITY;
            scale.matrix3.x_axis = Vec3::new(self.channels[6].sample(parameter, time), 0.0, 0.0);
            scale.matrix3.y_axis = Vec3::new(0.0, self.channels[7].sample(parameter, time), 0.0);
            scale.matrix3.z_axis = Vec3::new(0.0, 0.0, self.channels[8].sample(parameter, time));
            result = scale * result;
        }
        if !self.translation_constant.get() {
            let z = self.channels[2].sample(parameter, time);
            let y = self.channels[1].sample(parameter, time);
            let x = self.channels[0].sample(parameter, time);
            result.translation = Vec3::new(x, y, z);
        }
        result
    }

    fn is_constant(&self, index: usize) -> bool {
        let channel = &self.channels[index];
        for key in 0..channel.key_count() {
            let curve = channel.get_key_curve(key);
            let count = curve.key_count();
            let value = if count == 0 {
                curve.default_value()
            } else if count == 1 {
                curve.get_key(0).value
            } else {
                return false;
            };
            if value != DEFAULT_VALUES[index] {
                return false;
            }
        }
        true
    }
}
