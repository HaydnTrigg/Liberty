use std::cell::Cell;
use std::rc::Rc;

use liberty_engine::mathematics::{FastMath, Vector};

use super::{FxNode, FxNodeProperties, FxParticleMotion, FxRandom, FxTurbulenceFieldProperties};

pub(crate) struct FxTurbulenceField {
    share: Cell<f32>,
    magnitude: Cell<f32>,
}

impl FxTurbulenceField {
    pub fn new() -> FxTurbulenceField {
        FxTurbulenceField {
            share: Cell::new(0.0),
            magnitude: Cell::new(0.0),
        }
    }

    pub fn create_properties(&self) -> Rc<dyn FxNodeProperties> {
        Rc::new(FxTurbulenceFieldProperties::new())
    }

    pub fn update(&self, node: &FxNode, seconds: f32) {
        node.advance(seconds);
        let properties = node.properties_as::<FxTurbulenceFieldProperties>();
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

    pub fn affect(&self, particle: &mut FxParticleMotion) {
        let y = (FxRandom::next() - 0.5) * 2.0;
        let x = (FxRandom::next() - 0.5) * 2.0;
        let z = (FxRandom::next() - 0.5) * 2.0;
        let mut direction =
            Vector::new(x, y, z) * FastMath::inverse_square_root(y * y + (x * x + z * z));
        direction *= FxRandom::next() * self.magnitude.get();
        particle.velocity = Vector::lerp(particle.velocity, direction, self.share.get());
    }
}
