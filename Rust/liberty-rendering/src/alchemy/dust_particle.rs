use std::cell::RefCell;

use super::{AlchemyRenderer, FxParticleKind, FxPool};
use glam::Vec3;

#[derive(Default)]
pub(crate) struct DustParticle {
    pub view_position: Vec3,
}

impl FxParticleKind for DustParticle {
    fn pool(renderer: &AlchemyRenderer) -> &RefCell<FxPool<DustParticle>> {
        &renderer.dust_pool
    }
}
