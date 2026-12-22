use std::cell::Cell;
use std::ops::Deref;

use super::{
    FxAnimatedSingleRamp, FxAnimatedTransform, FxBlendPair, FxNodeProperties, FxNodePropertiesBase,
    FxPropertyKey, FxRampColorRamp, FxRampSingleRamp, FxTexturedProperties,
};

pub(crate) struct FxBasicAppearanceProperties {
    textured: FxTexturedProperties,
    pub triangle_texture: Cell<bool>,
    pub quad_texture: Cell<bool>,
    pub motion_blur: Cell<bool>,
    pub size: FxRampSingleRamp,
    pub rotate: FxRampSingleRamp,
    pub aspect: FxRampSingleRamp,
}

impl Deref for FxBasicAppearanceProperties {
    type Target = FxTexturedProperties;

    fn deref(&self) -> &FxTexturedProperties {
        &self.textured
    }
}

impl FxBasicAppearanceProperties {
    pub fn new() -> FxBasicAppearanceProperties {
        FxBasicAppearanceProperties {
            textured: FxTexturedProperties::new(
                FxRampColorRamp::constant(0.8, 0.8, 0.8),
                FxTexturedProperties::alpha_blend(),
            ),
            triangle_texture: Cell::new(false),
            quad_texture: Cell::new(false),
            motion_blur: Cell::new(false),
            size: FxRampSingleRamp::constant(1.0),
            rotate: FxRampSingleRamp::constant(0.0),
            aspect: FxRampSingleRamp::constant(1.0),
        }
    }
}

impl FxNodeProperties for FxBasicAppearanceProperties {
    fn node(&self) -> &FxNodePropertiesBase {
        self
    }

    fn set_bool(&self, key: FxPropertyKey, value: bool) {
        match key {
            FxPropertyKey::BasicAppearanceTriangleTexture => self.triangle_texture.set(value),
            FxPropertyKey::BasicAppearanceQuadTexture => self.quad_texture.set(value),
            FxPropertyKey::BasicAppearanceMotionBlur => self.motion_blur.set(value),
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
            FxPropertyKey::BasicAppearanceRotate => Some(&self.rotate),
            FxPropertyKey::BasicAppearanceHToVAspect => Some(&self.aspect),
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
