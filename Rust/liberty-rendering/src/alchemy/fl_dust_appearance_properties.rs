use std::ops::Deref;

use super::{
    FxAnimatedSingleRamp, FxAnimatedTransform, FxBlendPair, FxNodeProperties, FxNodePropertiesBase,
    FxPropertyKey, FxRampColorRamp, FxRampSingleRamp, FxTexturedProperties,
};

pub(crate) struct FLDustAppearanceProperties {
    textured: FxTexturedProperties,
    pub size: FxRampSingleRamp,
}

impl Deref for FLDustAppearanceProperties {
    type Target = FxTexturedProperties;

    fn deref(&self) -> &FxTexturedProperties {
        &self.textured
    }
}

impl FLDustAppearanceProperties {
    pub fn new() -> FLDustAppearanceProperties {
        FLDustAppearanceProperties {
            textured: FxTexturedProperties::new(
                FxRampColorRamp::constant_color(FxTexturedProperties::DEFAULT_COLOR),
                FxTexturedProperties::alpha_blend(),
            ),
            size: FxRampSingleRamp::constant(1.0),
        }
    }
}

impl FxNodeProperties for FLDustAppearanceProperties {
    fn node(&self) -> &FxNodePropertiesBase {
        self
    }

    fn set_bool(&self, key: FxPropertyKey, value: bool) {
        self.textured.set_bool(key, value);
    }

    fn set_blend(&self, key: FxPropertyKey, value: FxBlendPair) {
        self.textured.set_blend(key, value);
    }

    fn set_string(&self, key: FxPropertyKey, value: Option<&str>) -> bool {
        self.textured.set_string(key, value)
    }

    fn get_ramp_single_ramp(&self, key: FxPropertyKey) -> Option<&FxRampSingleRamp> {
        match key {
            FxPropertyKey::BasicAppearanceSize => Some(&self.size),
            _ => self.textured.get_ramp_single_ramp(key),
        }
    }

    fn get_ramp_color_ramp(&self, key: FxPropertyKey) -> Option<&FxRampColorRamp> {
        self.textured.get_ramp_color_ramp(key)
    }

    fn get_animated_single_ramp(&self, key: FxPropertyKey) -> Option<&FxAnimatedSingleRamp> {
        self.textured.get_animated_single_ramp(key)
    }

    fn get_transform(&self, key: FxPropertyKey) -> Option<&FxAnimatedTransform> {
        self.textured.get_transform(key)
    }
}
