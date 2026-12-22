use crate::{
    TextureAddress, TextureArgument, TextureFilter, TextureOperation, TextureTransformFlags,
};

#[derive(Clone, Copy, PartialEq, Debug, Default)]
pub struct StageStates {
    pub color_operation: TextureOperation,
    pub color_argument1: TextureArgument,
    pub color_argument2: TextureArgument,
    pub alpha_operation: TextureOperation,
    pub alpha_argument1: TextureArgument,
    pub alpha_argument2: TextureArgument,
    pub texture_coordinate_index: u32,
    pub address_u: TextureAddress,
    pub address_v: TextureAddress,
    pub border_color: u32,
    pub magnification_filter: TextureFilter,
    pub minification_filter: TextureFilter,
    pub mip_filter: TextureFilter,
    pub mip_map_lod_bias: f32,
    pub max_mip_level: u32,
    pub max_anisotropy: u32,
    pub texture_transform_flags: TextureTransformFlags,
    pub address_w: TextureAddress,
    pub color_argument0: TextureArgument,
    pub alpha_argument0: TextureArgument,
    pub result_argument: TextureArgument,
}

impl StageStates {
    pub fn default_for(stage: u32) -> StageStates {
        StageStates {
            color_operation: if stage == 0 {
                TextureOperation::Modulate
            } else {
                TextureOperation::Disable
            },
            color_argument1: TextureArgument::Texture,
            color_argument2: TextureArgument::Current,
            alpha_operation: if stage == 0 {
                TextureOperation::SelectArgument1
            } else {
                TextureOperation::Disable
            },
            alpha_argument1: TextureArgument::Texture,
            alpha_argument2: TextureArgument::Current,
            address_u: TextureAddress::Wrap,
            address_v: TextureAddress::Wrap,
            magnification_filter: TextureFilter::Linear,
            minification_filter: TextureFilter::Linear,
            mip_filter: TextureFilter::Point,
            max_anisotropy: 1,
            texture_transform_flags: TextureTransformFlags::Disable,
            address_w: TextureAddress::Wrap,
            color_argument0: TextureArgument::Current,
            alpha_argument0: TextureArgument::Current,
            result_argument: TextureArgument::Current,
            ..StageStates::default()
        }
    }
}
