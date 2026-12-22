use std::cell::Cell;
use std::ops::Deref;

use super::{
    FxAnimatedSingleRamp, FxAnimatedTransform, FxBlendPair, FxNodeProperties, FxNodePropertiesBase,
    FxPropertyKey, FxRampColorRamp, FxRampSingleRamp, FxTexturedProperties,
};

pub(crate) struct FxPerpAppearanceProperties {
    textured: FxTexturedProperties,
    pub viewing_angle_fade: Cell<bool>,
    pub size: FxRampSingleRamp,
}

impl Deref for FxPerpAppearanceProperties {
    type Target = FxTexturedProperties;

    fn deref(&self) -> &FxTexturedProperties {
        &self.textured
    }
}

impl FxPerpAppearanceProperties {
    pub fn new() -> FxPerpAppearanceProperties {
        FxPerpAppearanceProperties {
            textured: FxTexturedProperties::new(
                FxRampColorRamp::constant_color(FxTexturedProperties::DEFAULT_COLOR),
                FxTexturedProperties::alpha_blend(),
            ),
            viewing_angle_fade: Cell::new(false),
            size: FxRampSingleRamp::constant(1.0),
        }
    }
}

impl FxNodeProperties for FxPerpAppearanceProperties {
    fn node(&self) -> &FxNodePropertiesBase {
        self
    }

    fn set_bool(&self, key: FxPropertyKey, value: bool) {
        match key {
            FxPropertyKey::RectAppearanceViewingAngleFade => self.viewing_angle_fade.set(value),
            _ => self.textured.set_bool(key, value),
        }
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
