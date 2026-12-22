use std::cell::Cell;
use std::rc::Rc;

use liberty_engine::mathematics::Vector;

use super::{FxGravityFieldProperties, FxNode, FxNodeProperties, FxParticleMotion};

pub(crate) struct FxGravityField {
    impulse: Cell<f32>,
    local_gravity: Cell<Vector>,
}

impl FxGravityField {
    pub fn new() -> FxGravityField {
        FxGravityField {
            impulse: Cell::new(0.0),
            local_gravity: Cell::new(Vector::default()),
        }
    }

    pub fn create_properties(&self) -> Rc<dyn FxNodeProperties> {
        Rc::new(FxGravityFieldProperties::new())
    }

    pub fn update(&self, node: &FxNode, seconds: f32) {
        node.advance(seconds);
        self.impulse.set(
            node.properties_as::<FxGravityFieldProperties>()
                .gravity
                .sample(node.parameter.get(), node.age.get())
                * seconds,
        );
    }

    pub fn prepare(&self, node: &FxNode, appearance: &FxNode) {
        self.local_gravity
            .set(node.get_relative_transform(appearance).rotate(Vector::new(
                0.0,
                -self.impulse.get(),
                0.0,
            )));
    }

    pub fn affect(&self, particle: &mut FxParticleMotion) {
        particle.velocity += self.local_gravity.get();
    }
}
