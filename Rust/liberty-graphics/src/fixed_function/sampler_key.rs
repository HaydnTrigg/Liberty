use std::hash::{Hash, Hasher};

use crate::{TextureAddress, TextureFilter};

#[derive(Clone, Copy, Debug, Default)]
pub(crate) struct SamplerKey {
    pub min_filter: TextureFilter,
    pub mag_filter: TextureFilter,
    pub mip_filter: TextureFilter,
    pub address_u: TextureAddress,
    pub address_v: TextureAddress,
    pub address_w: TextureAddress,
    pub border_color: u32,
    pub max_mip_level: u32,
    pub lod_bias: f32,
    pub max_anisotropy: u32,
}

impl SamplerKey {
    fn parts(
        &self,
    ) -> (
        TextureFilter,
        TextureFilter,
        TextureFilter,
        TextureAddress,
        TextureAddress,
        TextureAddress,
        u32,
        u32,
        u32,
        u32,
    ) {
        (
            self.min_filter,
            self.mag_filter,
            self.mip_filter,
            self.address_u,
            self.address_v,
            self.address_w,
            self.border_color,
            self.max_mip_level,
            self.lod_bias.to_bits(),
            self.max_anisotropy,
        )
    }
}

impl PartialEq for SamplerKey {
    fn eq(&self, other: &Self) -> bool {
        self.parts() == other.parts()
    }
}

impl Eq for SamplerKey {}

impl Hash for SamplerKey {
    fn hash<H: Hasher>(&self, state: &mut H) {
        self.parts().hash(state);
    }
}
