use std::cell::RefCell;
use std::rc::Rc;

use super::{FxEffectLibrary, FxNodeLibrary, IFxMeshFactory};

pub struct FxRuntime {
    node_library: Rc<FxNodeLibrary>,
    effect_library: Rc<FxEffectLibrary>,
    mesh_factory: RefCell<Option<Rc<dyn IFxMeshFactory>>>,
}

impl FxRuntime {
    pub fn new(node_library: Rc<FxNodeLibrary>, effect_library: Rc<FxEffectLibrary>) -> FxRuntime {
        FxRuntime {
            node_library,
            effect_library,
            mesh_factory: RefCell::new(None),
        }
    }

    pub fn node_library(&self) -> &Rc<FxNodeLibrary> {
        &self.node_library
    }

    pub fn effect_library(&self) -> &Rc<FxEffectLibrary> {
        &self.effect_library
    }

    pub fn mesh_factory(&self) -> Option<Rc<dyn IFxMeshFactory>> {
        self.mesh_factory.borrow().clone()
    }

    pub fn set_mesh_factory(&self, value: Option<Rc<dyn IFxMeshFactory>>) {
        *self.mesh_factory.borrow_mut() = value;
    }
}
