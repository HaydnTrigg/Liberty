use std::cell::Cell;
use std::rc::Rc;

use liberty_engine::mathematics::MathConstants;

use super::{
    FxConeEmitterProperties, FxEmitter, FxMath, FxNode, FxNodeProperties, FxParticleMotion,
    FxRandom,
};
use glam::Vec3;

pub(crate) struct FxConeEmitter {
    min_spread: Cell<f32>,
    spread_range: Cell<f32>,
    min_radius: Cell<f32>,
    radius_range: Cell<f32>,
}

impl FxConeEmitter {
    pub fn new() -> FxConeEmitter {
        FxConeEmitter {
            min_spread: Cell::new(0.0),
            spread_range: Cell::new(0.0),
            min_radius: Cell::new(0.0),
            radius_range: Cell::new(0.0),
        }
    }

    pub fn create_properties(&self) -> Rc<dyn FxNodeProperties> {
        Rc::new(FxConeEmitterProperties::new())
    }

    pub fn update(&self, node: &FxNode, emitter: &FxEmitter, seconds: f32) {
        let time = node.age.get() + seconds;
        let properties = node.properties_as::<FxConeEmitterProperties>();
        let parameter = node.parameter.get();
        self.min_radius
            .set(properties.min_radius.sample(parameter, time));
        self.radius_range
            .set(properties.max_radius.sample(parameter, time) - self.min_radius.get());
        self.min_spread
            .set(properties.min_spread.sample(parameter, time) * MathConstants::DEGREES_TO_RADIANS);
        self.spread_range.set(
            properties.max_spread.sample(parameter, time) * MathConstants::DEGREES_TO_RADIANS
                - self.min_spread.get(),
        );
        emitter.update_base(node, seconds);
    }

    pub fn emit(
        &self,
        _node: &FxNode,
        emitter: &FxEmitter,
        particle_age: f32,
        position: Vec3,
        velocity: Vec3,
    ) {
        let direction = FxMath::cone_direction(self.min_spread.get(), self.spread_range.get());
        let motion = FxParticleMotion {
            velocity: direction,
            position: direction
                * (FxRandom::next() * self.radius_range.get() + self.min_radius.get()),
        };
        emitter.launch(motion, particle_age, position, velocity);
    }
}
