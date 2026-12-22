use std::ops::Deref;

use super::{
    FxAnimatedSingleRamp, FxEasing, FxNodeProperties, FxNodePropertiesBase, FxPropertyKey,
    FxRampSingleRamp,
};

pub(crate) struct FxRadialFieldProperties {
    node: FxNodePropertiesBase,
    pub magnitude: FxAnimatedSingleRamp,
    pub approach: FxAnimatedSingleRamp,
    pub radius: FxAnimatedSingleRamp,
    pub attenuation: FxRampSingleRamp,
}

impl Deref for FxRadialFieldProperties {
    type Target = FxNodePropertiesBase;

    fn deref(&self) -> &FxNodePropertiesBase {
        &self.node
    }
}

impl FxRadialFieldProperties {
    pub fn new() -> FxRadialFieldProperties {
        let properties = FxRadialFieldProperties {
            node: FxNodePropertiesBase::new(),
            magnitude: FxAnimatedSingleRamp::constant(10.0),
            approach: FxAnimatedSingleRamp::constant(0.3),
            radius: FxAnimatedSingleRamp::constant(50.0),
            attenuation: FxRampSingleRamp::constant(1.0),
        };
        let curve = properties.attenuation.get_key_curve(0);
        curve.add_key(1.0, 0.001);
        curve.set_easing(FxEasing::EaseOut);
        properties
    }
}

impl FxNodeProperties for FxRadialFieldProperties {
    fn node(&self) -> &FxNodePropertiesBase {
        &self.node
    }

    fn get_ramp_single_ramp(&self, key: FxPropertyKey) -> Option<&FxRampSingleRamp> {
        if key == FxPropertyKey::RadialFieldAttenuation {
            Some(&self.attenuation)
        } else {
            None
        }
    }

    fn get_animated_single_ramp(&self, key: FxPropertyKey) -> Option<&FxAnimatedSingleRamp> {
        match key {
            FxPropertyKey::RadialFieldRadius => Some(&self.radius),
            FxPropertyKey::RadialFieldMagnitude => Some(&self.magnitude),
            FxPropertyKey::RadialFieldApproach => Some(&self.approach),
            _ => None,
        }
    }
}
