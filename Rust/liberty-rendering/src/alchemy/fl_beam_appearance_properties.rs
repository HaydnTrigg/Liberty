use std::cell::Cell;
use std::ops::Deref;

use liberty_graphics::BlendFactor;

use super::{
    FxAnimatedSingleRamp, FxAnimatedTransform, FxBlendPair, FxNodeProperties, FxNodePropertiesBase,
    FxPropertyKey, FxRampColorRamp, FxRampSingleRamp, FxTexturedProperties,
};

pub(crate) struct FLBeamAppearanceProperties {
    textured: FxTexturedProperties,
    pub disable_place_holder: Cell<bool>,
    pub duplicate_first_particle: Cell<bool>,
    pub line_appearance: Cell<bool>,
    pub quad_texture: Cell<bool>,
    pub scale: FxRampSingleRamp,
    pub length: FxRampSingleRamp,
    pub width: FxRampSingleRamp,
    pub unnamed_transform: FxAnimatedTransform,
}

impl Deref for FLBeamAppearanceProperties {
    type Target = FxTexturedProperties;

    fn deref(&self) -> &FxTexturedProperties {
        &self.textured
    }
}

impl FLBeamAppearanceProperties {
    pub fn new() -> FLBeamAppearanceProperties {
        FLBeamAppearanceProperties {
            textured: FxTexturedProperties::new(
                FxRampColorRamp::constant(0.8, 0.8, 0.8),
                FxBlendPair::new(BlendFactor::SourceAlpha, BlendFactor::One),
            ),
            disable_place_holder: Cell::new(false),
            duplicate_first_particle: Cell::new(false),
            line_appearance: Cell::new(false),
            quad_texture: Cell::new(true),
            scale: FxRampSingleRamp::constant(1.0),
            length: FxRampSingleRamp::constant(1.0),
            width: FxRampSingleRamp::constant(1.0),
            unnamed_transform: FxAnimatedTransform::new(),
        }
    }
}

impl FxNodeProperties for FLBeamAppearanceProperties {
    fn node(&self) -> &FxNodePropertiesBase {
        self
    }

    fn set_bool(&self, key: FxPropertyKey, value: bool) {
        match key {
            FxPropertyKey::BeamAppearanceDisablePlaceHolder => self.disable_place_holder.set(value),
            FxPropertyKey::BeamAppearanceDuplicateFirstParticle => {
                self.duplicate_first_particle.set(value)
            }
            FxPropertyKey::BeamAppearanceLineAppearance => self.line_appearance.set(value),
            FxPropertyKey::BasicAppearanceQuadTexture => self.quad_texture.set(value),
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
            FxPropertyKey::RectAppearanceScale => Some(&self.scale),
            FxPropertyKey::RectAppearanceLength => Some(&self.length),
            FxPropertyKey::RectAppearanceWidth => Some(&self.width),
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
        if key == FxPropertyKey::BeamAppearanceUnnamedTransform {
            Some(&self.unnamed_transform)
        } else {
            self.textured.get_transform(key)
        }
    }
}
