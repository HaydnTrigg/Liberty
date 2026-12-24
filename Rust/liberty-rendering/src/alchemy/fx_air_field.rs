use std::cell::Cell;
use std::rc::Rc;

use super::{FxAirFieldProperties, FxNode, FxNodeProperties, FxParticleMotion};
use glam::Vec3;

pub(crate) struct FxAirField {
    magnitude: Cell<f32>,
    share: Cell<f32>,
    target: Cell<Vec3>,
}

impl FxAirField {
    pub fn new() -> FxAirField {
        FxAirField {
            magnitude: Cell::new(0.0),
            share: Cell::new(0.0),
            target: Cell::new(Vec3::default()),
        }
    }

    pub fn create_properties(&self) -> Rc<dyn FxNodeProperties> {
        Rc::new(FxAirFieldProperties::new())
    }

    pub fn clone_field(&self) -> FxAirField {
        let field = FxAirField::new();
        field.target.set(self.target.get());
        field
    }

    pub fn update(&self, node: &FxNode, seconds: f32) {
        node.advance(seconds);
        let properties = node.properties_as::<FxAirFieldProperties>();
        let approach = properties
            .approach
            .sample(node.parameter.get(), node.age.get());
        self.magnitude.set(
            properties
                .magnitude
                .sample(node.parameter.get(), node.age.get()),
        );
        self.share.set(seconds * approach * 4.0);
        if self.share.get() > 1.0 {
            self.share.set(1.0);
        }
    }

    pub fn prepare(&self, node: &FxNode, appearance: &FxNode) {
        self.target.set(
            node.get_relative_transform(appearance)
                .transform_vector3(Vec3::new(0.0, self.magnitude.get(), 0.0)),
        );
    }

    pub fn affect(&self, particle: &mut FxParticleMotion) {
        particle.velocity = Vec3::lerp(particle.velocity, self.target.get(), self.share.get());
    }
}
