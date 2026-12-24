use std::cell::Cell;
use std::rc::Rc;

use super::{FLDustFieldProperties, FxNode, FxNodeProperties, FxParticleMotion};

pub(crate) struct FLDustField {
    radius: Cell<f32>,
    radius_squared: Cell<f32>,
}

impl FLDustField {
    pub fn new() -> FLDustField {
        FLDustField {
            radius: Cell::new(0.0),
            radius_squared: Cell::new(0.0),
        }
    }

    pub fn create_properties(&self) -> Rc<dyn FxNodeProperties> {
        Rc::new(FLDustFieldProperties::new())
    }

    pub fn update(&self, node: &FxNode, seconds: f32) {
        node.advance(seconds);
        self.radius.set(
            node.properties_as::<FLDustFieldProperties>()
                .radius
                .sample(node.parameter.get(), node.age.get()),
        );
        self.radius_squared
            .set(self.radius.get() * self.radius.get());
    }

    pub fn affect(&self, node: &FxNode, particle: &mut FxParticleMotion, particle_age: &mut f32) {
        let radius = self.radius.get();
        let radius_squared = self.radius_squared.get();
        let local = node
            .world
            .get()
            .inverse()
            .transform_point3(particle.position);
        let distance_squared = local.z * local.z + local.x * local.x + local.y * local.y;
        if distance_squared > radius_squared {
            *particle_age = f32::MAX;
            return;
        }
        let front = (1.0 - f64::from((radius - local.z) / (radius + radius))) as f32;
        let mut edge = 1.0;
        if local.z < 0.0 {
            let inner = radius_squared * 0.8;
            if distance_squared > inner {
                edge = 1.0 - (distance_squared - inner) / (radius_squared - inner);
            }
        }
        *particle_age = front * edge * 10.0;
    }
}
