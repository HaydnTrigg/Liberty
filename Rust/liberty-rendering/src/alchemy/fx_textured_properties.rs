use std::cell::Cell;
use std::ops::Deref;

use liberty_graphics::BlendFactor;
use liberty_platform::DacomCrc;

use super::{
    FxAnimatedSingleRamp, FxAppearanceProperties, FxBlendPair, FxPropertyKey, FxRampColorRamp,
    FxRampSingleRamp,
};

pub(crate) struct FxTexturedProperties {
    appearance: FxAppearanceProperties,
    pub use_common_texture_frame: Cell<bool>,
    pub flip_texture_u: Cell<bool>,
    pub flip_texture_v: Cell<bool>,
    pub texture_crc: Cell<u32>,
    pub blend: Cell<FxBlendPair>,
    pub color: FxRampColorRamp,
    pub alpha: FxRampSingleRamp,
    pub particle_texture_frame: FxRampSingleRamp,
    pub common_texture_frame: FxAnimatedSingleRamp,
}

impl Deref for FxTexturedProperties {
    type Target = FxAppearanceProperties;

    fn deref(&self) -> &FxAppearanceProperties {
        &self.appearance
    }
}

impl FxTexturedProperties {
    pub const DEFAULT_COLOR: u32 = 0xCCCCCC;

    pub fn new(color: FxRampColorRamp, blend: FxBlendPair) -> FxTexturedProperties {
        FxTexturedProperties {
            appearance: FxAppearanceProperties::new(),
            use_common_texture_frame: Cell::new(false),
            flip_texture_u: Cell::new(false),
            flip_texture_v: Cell::new(false),
            texture_crc: Cell::new(0),
            blend: Cell::new(blend),
            color,
            alpha: FxRampSingleRamp::constant(1.0),
            particle_texture_frame: FxRampSingleRamp::constant(0.0),
            common_texture_frame: FxAnimatedSingleRamp::constant(0.0),
        }
    }

    pub fn alpha_blend() -> FxBlendPair {
        FxBlendPair::new(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha)
    }

    pub fn set_bool(&self, key: FxPropertyKey, value: bool) {
        match key {
            FxPropertyKey::BasicAppearanceUseCommonTextureFrame => {
                self.use_common_texture_frame.set(value)
            }
            FxPropertyKey::BasicAppearanceFlipTextureU => self.flip_texture_u.set(value),
            FxPropertyKey::BasicAppearanceFlipTextureV => self.flip_texture_v.set(value),
            _ => {}
        }
    }

    pub fn set_blend(&self, key: FxPropertyKey, value: FxBlendPair) {
        if key != FxPropertyKey::BasicAppearanceBlendInfo {
            return;
        }
        self.blend.set(value);
    }

    pub fn set_string(&self, key: FxPropertyKey, value: Option<&str>) -> bool {
        if key != FxPropertyKey::BasicAppearanceTextureName {
            return self.appearance.set_string(key, value);
        }
        self.texture_crc
            .set(DacomCrc::compute_str(value.unwrap_or("")));
        true
    }

    pub fn get_ramp_color_ramp(&self, key: FxPropertyKey) -> Option<&FxRampColorRamp> {
        if key == FxPropertyKey::BasicAppearanceColor {
            Some(&self.color)
        } else {
            None
        }
    }

    pub fn get_ramp_single_ramp(&self, key: FxPropertyKey) -> Option<&FxRampSingleRamp> {
        match key {
            FxPropertyKey::BasicAppearanceAlpha => Some(&self.alpha),
            FxPropertyKey::BasicAppearanceTextureFrame => Some(&self.particle_texture_frame),
            _ => self.appearance.get_ramp_single_ramp(key),
        }
    }

    pub fn get_animated_single_ramp(&self, key: FxPropertyKey) -> Option<&FxAnimatedSingleRamp> {
        if key == FxPropertyKey::BasicAppearanceCommonTextureFrame {
            Some(&self.common_texture_frame)
        } else {
            None
        }
    }
}
