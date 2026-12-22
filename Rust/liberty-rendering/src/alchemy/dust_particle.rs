use std::cell::RefCell;

use liberty_engine::mathematics::Vector;

use super::{AlchemyRenderer, FxParticleKind, FxPool};

#[derive(Default)]
pub(crate) struct DustParticle {
    pub view_position: Vector,
}

impl FxParticleKind for DustParticle {
    fn pool(renderer: &AlchemyRenderer) -> &RefCell<FxPool<DustParticle>> {
        &renderer.dust_pool
    }
}
