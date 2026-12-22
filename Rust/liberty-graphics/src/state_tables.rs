use liberty_files::profile::ProfileSection;
use liberty_platform::FogMode;

use crate::{
    BlendFactor, BlendOperation, CompareFunction, CullMode, FillMode, MaterialColorSource,
    RenderStates, StageStates, StencilOperation, TextureAddress, TextureArgument, TextureFilter,
    TextureOperation, TextureTransformFlags,
};

pub(crate) type StateRead<T> = fn(&T) -> u32;

pub(crate) type StateWrite<T> = fn(&mut T, u32);

#[derive(Clone, Copy)]
pub(crate) struct StateKey<T: 'static> {
    pub key: &'static str,
    pub read: StateRead<T>,
    pub write: StateWrite<T>,
}

macro_rules! flag {
    ($key:literal, $field:ident) => {
        StateKey {
            key: $key,
            read: |s| if s.$field { 1 } else { 0 },
            write: |s, v| s.$field = v != 0,
        }
    };
}

macro_rules! number {
    ($key:literal, $field:ident) => {
        StateKey {
            key: $key,
            read: |s| s.$field,
            write: |s, v| s.$field = v,
        }
    };
}

macro_rules! enumeration {
    ($key:literal, $field:ident, $type:ident) => {
        StateKey {
            key: $key,
            read: |s| s.$field.0,
            write: |s, v| s.$field = $type(v),
        }
    };
}

macro_rules! float {
    ($key:literal, $field:ident) => {
        StateKey {
            key: $key,
            read: |s| s.$field.to_bits(),
            write: |s, v| s.$field = f32::from_bits(v),
        }
    };
}

pub(crate) struct StateTables;

impl StateTables {
    pub const RENDER: &'static [StateKey<RenderStates>] = &[
        flag!("ZENABLE", z_enable),
        enumeration!("FILLMODE", fill_mode, FillMode),
        flag!("ZWRITEENABLE", z_write_enable),
        flag!("ALPHATESTENABLE", alpha_test_enable),
        enumeration!("SRCBLEND", source_blend, BlendFactor),
        enumeration!("DESTBLEND", destination_blend, BlendFactor),
        enumeration!("CULLMODE", cull_mode, CullMode),
        enumeration!("ZFUNC", z_function, CompareFunction),
        number!("ALPHAREF", alpha_reference),
        enumeration!("ALPHAFUNC", alpha_function, CompareFunction),
        flag!("DITHERENABLE", dither_enable),
        flag!("ALPHABLENDENABLE", alpha_blend_enable),
        flag!("FOGENABLE", fog_enable),
        flag!("SPECULARENABLE", specular_enable),
        number!("FOGCOLOR", fog_color),
        enumeration!("FOGTABLEMODE", fog_table_mode, FogMode),
        float!("FOGSTART", fog_start),
        float!("FOGEND", fog_end),
        float!("FOGDENSITY", fog_density),
        number!("ZBIAS", z_bias),
        flag!("RANGEFOGENABLE", range_fog_enable),
        flag!("STENCILENABLE", stencil_enable),
        enumeration!("STENCILFAIL", stencil_fail, StencilOperation),
        enumeration!("STENCILZFAIL", stencil_z_fail, StencilOperation),
        enumeration!("STENCILPASS", stencil_pass, StencilOperation),
        enumeration!("STENCILFUNC", stencil_function, CompareFunction),
        number!("STENCILREF", stencil_reference),
        number!("STENCILMASK", stencil_mask),
        number!("STENCILWRITEMASK", stencil_write_mask),
        number!("TEXTUREFACTOR", texture_factor),
        flag!("CLIPPING", clipping),
        flag!("LIGHTING", lighting),
        number!("AMBIENT", ambient),
        enumeration!("FOGVERTEXMODE", fog_vertex_mode, FogMode),
        flag!("COLORVERTEX", color_vertex),
        flag!("LOCALVIEWER", local_viewer),
        flag!("NORMALIZENORMALS", normalize_normals),
        enumeration!(
            "DIFFUSEMATERIALSOURCE",
            diffuse_material_source,
            MaterialColorSource
        ),
        enumeration!(
            "SPECULARMATERIALSOURCE",
            specular_material_source,
            MaterialColorSource
        ),
        enumeration!(
            "AMBIENTMATERIALSOURCE",
            ambient_material_source,
            MaterialColorSource
        ),
        enumeration!(
            "EMISSIVEMATERIALSOURCE",
            emissive_material_source,
            MaterialColorSource
        ),
        number!("COLORWRITEENABLE", color_write_enable),
        enumeration!("BLENDOP", blend_operation, BlendOperation),
    ];

    pub const STAGE: &'static [StateKey<StageStates>] = &[
        enumeration!("COLOROP", color_operation, TextureOperation),
        enumeration!("ALPHAOP", alpha_operation, TextureOperation),
        enumeration!("COLORARG1", color_argument1, TextureArgument),
        enumeration!("COLORARG2", color_argument2, TextureArgument),
        enumeration!("ALPHAARG1", alpha_argument1, TextureArgument),
        enumeration!("ALPHAARG2", alpha_argument2, TextureArgument),
        number!("TEXCOORDINDEX", texture_coordinate_index),
        enumeration!("ADDRESSU", address_u, TextureAddress),
        enumeration!("ADDRESSV", address_v, TextureAddress),
        number!("BORDERCOLOR", border_color),
        enumeration!("MAGFILTER", magnification_filter, TextureFilter),
        enumeration!("MINFILTER", minification_filter, TextureFilter),
        enumeration!("MIPFILTER", mip_filter, TextureFilter),
        float!("MIPMAPLODBIAS", mip_map_lod_bias),
        number!("MAXMIPLEVEL", max_mip_level),
        number!("MAXANISOTROPY", max_anisotropy),
        enumeration!(
            "TEXTURETRANSFORMFLAGS",
            texture_transform_flags,
            TextureTransformFlags
        ),
        enumeration!("ADDRESSW", address_w, TextureAddress),
        enumeration!("COLORARG0", color_argument0, TextureArgument),
        enumeration!("ALPHAARG0", alpha_argument0, TextureArgument),
        enumeration!("RESULTARG", result_argument, TextureArgument),
    ];

    pub fn with_profile(profile: &ProfileSection) -> RenderStates {
        let mut states = RenderStates::default_states();
        for entry in Self::RENDER {
            if let Some(value) = profile.get_value(entry.key) {
                (entry.write)(&mut states, ProfileSection::parse_unsigned(&value));
            }
        }
        states
    }
}
