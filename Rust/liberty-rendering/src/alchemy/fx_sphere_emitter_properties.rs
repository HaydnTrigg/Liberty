use std::ops::Deref;

use super::{
    FxAnimatedSingleRamp, FxEmitterProperties, FxNodeProperties, FxNodePropertiesBase,
    FxPropertyKey, FxRampSingleRamp,
};

pub(crate) struct FxSphereEmitterProperties {
    emitter: FxEmitterProperties,
    pub min_radius: FxAnimatedSingleRamp,
    pub max_radius: FxAnimatedSingleRamp,
}

impl Deref for FxSphereEmitterProperties {
    type Target = FxEmitterProperties;

    fn deref(&self) -> &FxEmitterProperties {
        &self.emitter
    }
}

impl FxSphereEmitterProperties {
    pub fn new() -> FxSphereEmitterProperties {
        FxSphereEmitterProperties {
            emitter: FxEmitterProperties::new(),
            min_radius: FxAnimatedSingleRamp::constant(0.0),
            max_radius: FxAnimatedSingleRamp::constant(1.0),
        }
    }
}

impl FxNodeProperties for FxSphereEmitterProperties {
    fn node(&self) -> &FxNodePropertiesBase {
        self
    }

    fn set_int(&self, key: FxPropertyKey, value: i32) {
        self.emitter.set_int(key, value);
    }

    fn get_ramp_single_ramp(&self, key: FxPropertyKey) -> Option<&FxRampSingleRamp> {
        self.emitter.get_ramp_single_ramp(key)
    }

    fn get_animated_single_ramp(&self, key: FxPropertyKey) -> Option<&FxAnimatedSingleRamp> {
        match key {
            FxPropertyKey::SphereEmitterMinRadius => Some(&self.min_radius),
            FxPropertyKey::SphereEmitterMaxRadius => Some(&self.max_radius),
            _ => self.emitter.get_animated_single_ramp(key),
        }
    }

    fn as_emitter(&self) -> Option<&FxEmitterProperties> {
        Some(&self.emitter)
    }
}
