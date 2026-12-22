use std::cell::RefCell;

use liberty_engine::mathematics::Vector;

use super::{AlchemyRenderer, FxParticleKind, FxPool};

#[derive(Default)]
pub(crate) struct PerpParticle {
    pub up_direction: Vector,
}

impl FxParticleKind for PerpParticle {
    fn pool(renderer: &AlchemyRenderer) -> &RefCell<FxPool<PerpParticle>> {
        &renderer.perp_pool
    }
}
