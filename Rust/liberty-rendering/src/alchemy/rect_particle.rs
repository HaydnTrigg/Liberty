use std::cell::RefCell;

use super::{AlchemyRenderer, FxParticleKind, FxPool};

#[derive(Default)]
pub(crate) struct RectParticle;

impl FxParticleKind for RectParticle {
    fn pool(renderer: &AlchemyRenderer) -> &RefCell<FxPool<RectParticle>> {
        &renderer.rect_pool
    }
}
