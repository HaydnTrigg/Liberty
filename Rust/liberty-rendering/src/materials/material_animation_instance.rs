use std::cell::Cell;
use std::rc::{Rc, Weak};

use crate::materials::{MaterialAnimation, MaterialAnimationData, MaterialAnimationKey};
use glam::Mat4;

pub struct MaterialAnimationInstance {
    library: Weak<MaterialAnimation>,
    animation: Rc<MaterialAnimationData>,
    time: Cell<f32>,
    frame: Cell<i32>,
}

impl MaterialAnimationInstance {
    pub(crate) fn new(
        library: Weak<MaterialAnimation>,
        animation: Rc<MaterialAnimationData>,
    ) -> MaterialAnimationInstance {
        MaterialAnimationInstance {
            library,
            animation,
            time: Cell::new(0.0),
            frame: Cell::new(0),
        }
    }

    pub(crate) fn update(&self, seconds: f32) {
        let deltas = &self.animation.deltas;
        if seconds <= 0.0 || deltas.is_empty() {
            return;
        }
        self.time.set(self.time.get() + seconds);
        while self.time.get() > deltas[self.frame.get() as usize].duration {
            self.time
                .set(self.time.get() - deltas[self.frame.get() as usize].duration);
            self.frame.set(self.frame.get() + 1);
            if self.frame.get() >= deltas.len() as i32 {
                self.frame.set(0);
            }
        }
    }

    pub fn try_get_transform(&self, transform: &mut Mat4) -> bool {
        *transform = Mat4::IDENTITY;
        if self.animation.deltas.is_empty() {
            return false;
        }
        let frame = self.frame.get();
        let key = if frame != 0 {
            self.animation.keys[(frame - 1) as usize]
        } else {
            MaterialAnimationKey::default()
        };
        let delta = self.animation.deltas[frame as usize];
        let time = self.time.get();
        transform.x_axis.x = delta.u_scale * time + key.u_scale + 1.0;
        transform.y_axis.y = delta.v_scale * time + key.v_scale + 1.0;
        transform.z_axis.x = delta.u_offset * time + key.u_offset;
        transform.z_axis.y = delta.v_offset * time + key.v_offset;
        true
    }

    pub fn dispose(&self) {
        if let Some(library) = self.library.upgrade() {
            library.remove(self);
        }
    }
}
