use liberty_files::profile::ProfileSection;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct AlchemyOptions {
    pub basic_pool: i32,
    pub particle_pool: i32,
    pub rect_pool: i32,
    pub perp_pool: i32,
    pub mesh_pool: i32,
    pub oriented_pool: i32,
    pub dust_pool: i32,
    pub beam_pool: i32,
}

impl Default for AlchemyOptions {
    fn default() -> AlchemyOptions {
        AlchemyOptions {
            basic_pool: Self::DEFAULT_POOL_SIZE,
            particle_pool: Self::DEFAULT_POOL_SIZE,
            rect_pool: Self::DEFAULT_POOL_SIZE,
            perp_pool: Self::DEFAULT_POOL_SIZE,
            mesh_pool: Self::DEFAULT_POOL_SIZE,
            oriented_pool: Self::DEFAULT_POOL_SIZE,
            dust_pool: Self::DEFAULT_POOL_SIZE,
            beam_pool: Self::DEFAULT_POOL_SIZE,
        }
    }
}

impl AlchemyOptions {
    pub const DEFAULT_POOL_SIZE: i32 = 1000;

    pub fn read(section: &ProfileSection) -> AlchemyOptions {
        let default = Self::DEFAULT_POOL_SIZE as u32;
        AlchemyOptions {
            basic_pool: section.get_unsigned("FxBasicAppearance.poolSize", default) as i32,
            particle_pool: section.get_unsigned("FxParticleAppearance.poolSize", default) as i32,
            rect_pool: section.get_unsigned("FxRectAppearance.poolSize", default) as i32,
            perp_pool: section.get_unsigned("FxPerpAppearance.poolSize", default) as i32,
            mesh_pool: section.get_unsigned("FxMeshAppearance.poolSize", default) as i32,
            oriented_pool: section.get_unsigned("FxOrientedAppearance.poolSize", default) as i32,
            dust_pool: section.get_unsigned("FLDustAppearance.poolSize", default) as i32,
            beam_pool: section.get_unsigned("FLBeamAppearance.poolSize", default) as i32,
        }
    }
}
