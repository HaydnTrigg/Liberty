use std::rc::Rc;

use liberty_engine::mathematics::Vector;

use super::IFxMesh;

pub trait IFxMeshFactory {
    fn create(&self, name: Option<&str>, position: Vector) -> Option<Rc<dyn IFxMesh>>;
}
