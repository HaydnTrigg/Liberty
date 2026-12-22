use std::cell::RefCell;
use std::rc::Rc;

use super::{AlchemyRenderer, FxParticleKind, FxPool, IFxMesh};

#[derive(Default)]
pub(crate) struct MeshParticle {
    pub mesh: Option<Rc<dyn IFxMesh>>,
}

impl FxParticleKind for MeshParticle {
    fn pool(renderer: &AlchemyRenderer) -> &RefCell<FxPool<MeshParticle>> {
        &renderer.mesh_pool
    }
}
