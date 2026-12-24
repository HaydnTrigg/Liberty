use std::cell::Cell;
use std::rc::Rc;

use liberty_engine::mathematics::MathConstants;

use super::{
    FxCubeEmitterProperties, FxEmitter, FxMath, FxNode, FxNodeProperties, FxParticleMotion,
    FxRandom,
};
use glam::Vec3;

pub(crate) struct FxCubeEmitter {
    min_angle: Cell<f32>,
    angle_range: Cell<f32>,
    width: Cell<f32>,
    height: Cell<f32>,
    depth: Cell<f32>,
}

impl FxCubeEmitter {
    pub fn new() -> FxCubeEmitter {
        FxCubeEmitter {
            min_angle: Cell::new(0.0),
            angle_range: Cell::new(0.0),
            width: Cell::new(0.0),
            height: Cell::new(0.0),
            depth: Cell::new(0.0),
        }
    }

    pub fn create_properties(&self) -> Rc<dyn FxNodeProperties> {
        Rc::new(FxCubeEmitterProperties::new())
    }

    pub fn update(&self, node: &FxNode, emitter: &FxEmitter, seconds: f32) {
        let time = node.age.get() + seconds;
        let properties = node.properties_as::<FxCubeEmitterProperties>();
        let parameter = node.parameter.get();
        self.width.set(properties.width.sample(parameter, time));
        self.height.set(properties.height.sample(parameter, time));
        self.depth.set(properties.depth.sample(parameter, time));
        self.min_angle
            .set(properties.min_spread.sample(parameter, time) * MathConstants::DEGREES_TO_RADIANS);
        self.angle_range.set(
            properties.max_spread.sample(parameter, time) * MathConstants::DEGREES_TO_RADIANS
                - self.min_angle.get(),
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
        let direction = FxMath::cone_direction(self.min_angle.get(), self.angle_range.get());
        let y = (FxRandom::next() - 0.5) * self.height.get() * 2.0;
        let x = (FxRandom::next() - 0.5) * self.width.get() * 2.0;
        let z = (FxRandom::next() - 0.5) * self.depth.get() * 2.0;
        let motion = FxParticleMotion {
            velocity: direction,
            position: Vec3::new(x, y, z),
        };
        emitter.launch(motion, particle_age, position, velocity);
    }
}
