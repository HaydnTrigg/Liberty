use std::cell::Cell;
use std::ops::Deref;

use super::{FxAnimatedSingleRamp, FxNodePropertiesBase, FxPropertyKey, FxRampSingleRamp};

pub(crate) struct FxEmitterProperties {
    node: FxNodePropertiesBase,
    pub frequency: FxAnimatedSingleRamp,
    pub max_particles: FxAnimatedSingleRamp,
    pub initial_life_span: FxAnimatedSingleRamp,
    pub pressure: FxAnimatedSingleRamp,
    pub emit_count: FxAnimatedSingleRamp,
    pub velocity_approach: FxAnimatedSingleRamp,
    pub lod_curve: FxRampSingleRamp,
    pub initial_particles: Cell<i32>,
}

impl Deref for FxEmitterProperties {
    type Target = FxNodePropertiesBase;

    fn deref(&self) -> &FxNodePropertiesBase {
        &self.node
    }
}

impl FxEmitterProperties {
    pub fn new() -> FxEmitterProperties {
        FxEmitterProperties {
            node: FxNodePropertiesBase::new(),
            frequency: FxAnimatedSingleRamp::constant(100.0),
            max_particles: FxAnimatedSingleRamp::constant(10000.0),
            initial_life_span: FxAnimatedSingleRamp::constant(2.0),
            pressure: FxAnimatedSingleRamp::constant(10.0),
            emit_count: FxAnimatedSingleRamp::constant(0.0),
            velocity_approach: FxAnimatedSingleRamp::constant(0.0),
            lod_curve: FxRampSingleRamp::constant(1.0),
            initial_particles: Cell::new(0),
        }
    }

    pub fn set_int(&self, key: FxPropertyKey, value: i32) {
        if key != FxPropertyKey::EmitterInitialParticles {
            return;
        }
        self.initial_particles.set(value);
    }

    pub fn get_ramp_single_ramp(&self, key: FxPropertyKey) -> Option<&FxRampSingleRamp> {
        if key == FxPropertyKey::EmitterLodCurve {
            Some(&self.lod_curve)
        } else {
            None
        }
    }

    pub fn get_animated_single_ramp(&self, key: FxPropertyKey) -> Option<&FxAnimatedSingleRamp> {
        match key {
            FxPropertyKey::EmitterFrequency => Some(&self.frequency),
            FxPropertyKey::EmitterMaxParticles => Some(&self.max_particles),
            FxPropertyKey::EmitterEmitCount => Some(&self.emit_count),
            FxPropertyKey::EmitterPressure => Some(&self.pressure),
            FxPropertyKey::EmitterInitialLifeSpan => Some(&self.initial_life_span),
            FxPropertyKey::EmitterVelocityApproach => Some(&self.velocity_approach),
            _ => None,
        }
    }
}
