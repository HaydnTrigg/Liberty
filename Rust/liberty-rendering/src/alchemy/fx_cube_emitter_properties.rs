use std::ops::Deref;

use super::{
    FxAnimatedSingleRamp, FxEmitterProperties, FxNodeProperties, FxNodePropertiesBase,
    FxPropertyKey, FxRampSingleRamp,
};

pub(crate) struct FxCubeEmitterProperties {
    emitter: FxEmitterProperties,
    pub width: FxAnimatedSingleRamp,
    pub height: FxAnimatedSingleRamp,
    pub depth: FxAnimatedSingleRamp,
    pub min_spread: FxAnimatedSingleRamp,
    pub max_spread: FxAnimatedSingleRamp,
}

impl Deref for FxCubeEmitterProperties {
    type Target = FxEmitterProperties;

    fn deref(&self) -> &FxEmitterProperties {
        &self.emitter
    }
}

impl FxCubeEmitterProperties {
    pub fn new() -> FxCubeEmitterProperties {
        FxCubeEmitterProperties {
            emitter: FxEmitterProperties::new(),
            width: FxAnimatedSingleRamp::constant(5.0),
            height: FxAnimatedSingleRamp::constant(5.0),
            depth: FxAnimatedSingleRamp::constant(5.0),
            min_spread: FxAnimatedSingleRamp::constant(0.0),
            max_spread: FxAnimatedSingleRamp::constant(15.0),
        }
    }
}

impl FxNodeProperties for FxCubeEmitterProperties {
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
            FxPropertyKey::CubeEmitterWidth => Some(&self.width),
            FxPropertyKey::CubeEmitterHeight => Some(&self.height),
            FxPropertyKey::CubeEmitterDepth => Some(&self.depth),
            FxPropertyKey::CubeEmitterMinSpread => Some(&self.min_spread),
            FxPropertyKey::CubeEmitterMaxSpread => Some(&self.max_spread),
            _ => self.emitter.get_animated_single_ramp(key),
        }
    }

    fn as_emitter(&self) -> Option<&FxEmitterProperties> {
        Some(&self.emitter)
    }
}
