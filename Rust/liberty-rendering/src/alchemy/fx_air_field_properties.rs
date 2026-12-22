use std::ops::Deref;

use super::{FxAnimatedSingleRamp, FxNodeProperties, FxNodePropertiesBase, FxPropertyKey};

pub(crate) struct FxAirFieldProperties {
    node: FxNodePropertiesBase,
    pub approach: FxAnimatedSingleRamp,
    pub magnitude: FxAnimatedSingleRamp,
}

impl Deref for FxAirFieldProperties {
    type Target = FxNodePropertiesBase;

    fn deref(&self) -> &FxNodePropertiesBase {
        &self.node
    }
}

impl FxAirFieldProperties {
    pub fn new() -> FxAirFieldProperties {
        FxAirFieldProperties {
            node: FxNodePropertiesBase::new(),
            approach: FxAnimatedSingleRamp::constant(1.0),
            magnitude: FxAnimatedSingleRamp::constant(1.0),
        }
    }
}

impl FxNodeProperties for FxAirFieldProperties {
    fn node(&self) -> &FxNodePropertiesBase {
        &self.node
    }

    fn get_animated_single_ramp(&self, key: FxPropertyKey) -> Option<&FxAnimatedSingleRamp> {
        match key {
            FxPropertyKey::AirFieldApproach => Some(&self.approach),
            FxPropertyKey::AirFieldMagnitude => Some(&self.magnitude),
            _ => None,
        }
    }
}
