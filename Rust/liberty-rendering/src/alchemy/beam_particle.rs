use std::cell::RefCell;

use super::{AlchemyRenderer, FxParticleKind, FxPool};

#[derive(Default)]
pub(crate) struct BeamParticle;

impl FxParticleKind for BeamParticle {
    fn pool(renderer: &AlchemyRenderer) -> &RefCell<FxPool<BeamParticle>> {
        &renderer.beam_pool
    }
}
