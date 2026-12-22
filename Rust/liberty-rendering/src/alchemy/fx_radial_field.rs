use std::cell::Cell;
use std::rc::Rc;

use liberty_engine::mathematics::Vector;

use super::{FxNode, FxNodeProperties, FxParticleMotion, FxRadialFieldProperties};

pub(crate) struct FxRadialField {
    negative_magnitude: Cell<f32>,
    blend: Cell<f32>,
    inverse_radius: Cell<f32>,
    center: Cell<Vector>,
}

impl FxRadialField {
    pub fn new() -> FxRadialField {
        FxRadialField {
            negative_magnitude: Cell::new(0.0),
            blend: Cell::new(0.0),
            inverse_radius: Cell::new(0.0),
            center: Cell::new(Vector::default()),
        }
    }

    pub fn create_properties(&self) -> Rc<dyn FxNodeProperties> {
        Rc::new(FxRadialFieldProperties::new())
    }

    pub fn update(&self, node: &FxNode, seconds: f32) {
        node.advance(seconds);
        let properties = node.properties_as::<FxRadialFieldProperties>();
        let mut radius = properties
            .radius
            .sample(node.parameter.get(), node.age.get());
        if f64::from(radius) < 0.001 {
            radius = 0.001;
        }
        self.inverse_radius.set(1.0 / radius);
        let approach = properties
            .approach
            .sample(node.parameter.get(), node.age.get());
        self.negative_magnitude.set(
            -properties
                .magnitude
                .sample(node.parameter.get(), node.age.get()),
        );
        self.blend.set(seconds * approach * 4.0);
        if self.blend.get() > 1.0 {
            self.blend.set(1.0);
        }
    }

    pub fn prepare(&self, node: &FxNode, appearance: &FxNode) {
        self.center
            .set(node.get_relative_transform(appearance).translation);
    }

    pub fn affect(&self, node: &FxNode, particle: &mut FxParticleMotion) {
        let mut offset = self.center.get() - particle.position;
        let mut distance = Vector::dot(offset, offset).sqrt() * self.inverse_radius.get();
        if distance > 1.0 {
            distance = 1.0;
        }
        offset *= node
            .properties_as::<FxRadialFieldProperties>()
            .attenuation
            .sample(node.parameter.get(), distance)
            * self.negative_magnitude.get();
        particle.velocity = Vector::lerp(particle.velocity, offset, self.blend.get());
    }
}
