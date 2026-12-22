use std::cell::RefCell;

use super::{AlchemyRenderer, FxParticleKind, FxPool};

#[derive(Default)]
pub(crate) struct OrientedParticle;

impl FxParticleKind for OrientedParticle {
    fn pool(renderer: &AlchemyRenderer) -> &RefCell<FxPool<OrientedParticle>> {
        &renderer.oriented_pool
    }
}
