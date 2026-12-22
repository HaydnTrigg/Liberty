use std::cell::Cell;
use std::rc::Rc;

use liberty_engine::mathematics::Vector;

use super::{
    FxEmitter, FxMath, FxNode, FxNodeProperties, FxParticleMotion, FxRandom,
    FxSphereEmitterProperties,
};

pub(crate) struct FxSphereEmitter {
    min_radius: Cell<f32>,
    radius_range: Cell<f32>,
}

impl FxSphereEmitter {
    pub fn new() -> FxSphereEmitter {
        FxSphereEmitter {
            min_radius: Cell::new(0.0),
            radius_range: Cell::new(0.0),
        }
    }

    pub fn create_properties(&self) -> Rc<dyn FxNodeProperties> {
        Rc::new(FxSphereEmitterProperties::new())
    }

    pub fn update(&self, node: &FxNode, emitter: &FxEmitter, seconds: f32) {
        let time = node.age.get() + seconds;
        let properties = node.properties_as::<FxSphereEmitterProperties>();
        let parameter = node.parameter.get();
        self.min_radius
            .set(properties.min_radius.sample(parameter, time));
        self.radius_range
            .set(properties.max_radius.sample(parameter, time) - self.min_radius.get());
        emitter.update_base(node, seconds);
    }

    pub fn emit(
        &self,
        _node: &FxNode,
        emitter: &FxEmitter,
        particle_age: f32,
        position: Vector,
        velocity: Vector,
    ) {
        let direction = FxMath::random_direction();
        let motion = FxParticleMotion {
            velocity: direction,
            position: direction
                * (FxRandom::next() * self.radius_range.get() + self.min_radius.get()),
        };
        emitter.launch(motion, particle_age, position, velocity);
    }
}
