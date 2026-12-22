use std::cell::RefCell;

use super::{AlchemyRenderer, FxParticleKind, FxPool};

#[derive(Default)]
pub(crate) struct BasicParticle;

impl FxParticleKind for BasicParticle {
    fn pool(renderer: &AlchemyRenderer) -> &RefCell<FxPool<BasicParticle>> {
        &renderer.basic_pool
    }
}
