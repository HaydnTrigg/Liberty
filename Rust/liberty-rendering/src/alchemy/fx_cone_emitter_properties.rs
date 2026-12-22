use std::ops::Deref;

use super::{
    FxAnimatedSingleRamp, FxEmitterProperties, FxNodeProperties, FxNodePropertiesBase,
    FxPropertyKey, FxRampSingleRamp,
};

pub(crate) struct FxConeEmitterProperties {
    emitter: FxEmitterProperties,
    pub min_radius: FxAnimatedSingleRamp,
    pub max_radius: FxAnimatedSingleRamp,
    pub min_spread: FxAnimatedSingleRamp,
    pub max_spread: FxAnimatedSingleRamp,
}

impl Deref for FxConeEmitterProperties {
    type Target = FxEmitterProperties;

    fn deref(&self) -> &FxEmitterProperties {
        &self.emitter
    }
}

impl FxConeEmitterProperties {
    pub fn new() -> FxConeEmitterProperties {
        FxConeEmitterProperties {
            emitter: FxEmitterProperties::new(),
            min_radius: FxAnimatedSingleRamp::constant(0.0),
            max_radius: FxAnimatedSingleRamp::constant(1.0),
            min_spread: FxAnimatedSingleRamp::constant(0.0),
            max_spread: FxAnimatedSingleRamp::constant(0.0),
        }
    }
}

impl FxNodeProperties for FxConeEmitterProperties {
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
            FxPropertyKey::ConeEmitterMinRadius => Some(&self.min_radius),
            FxPropertyKey::ConeEmitterMaxRadius => Some(&self.max_radius),
            FxPropertyKey::ConeEmitterMinSpread => Some(&self.min_spread),
            FxPropertyKey::ConeEmitterMaxSpread => Some(&self.max_spread),
            _ => self.emitter.get_animated_single_ramp(key),
        }
    }

    fn as_emitter(&self) -> Option<&FxEmitterProperties> {
        Some(&self.emitter)
    }
}
