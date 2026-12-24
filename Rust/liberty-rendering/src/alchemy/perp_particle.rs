use std::cell::RefCell;

use super::{AlchemyRenderer, FxParticleKind, FxPool};
use glam::Vec3;

#[derive(Default)]
pub(crate) struct PerpParticle {
    pub up_direction: Vec3,
}

impl FxParticleKind for PerpParticle {
    fn pool(renderer: &AlchemyRenderer) -> &RefCell<FxPool<PerpParticle>> {
        &renderer.perp_pool
    }
}
