use std::rc::Rc;

use super::IFxMesh;
use glam::Vec3;

pub trait IFxMeshFactory {
    fn create(&self, name: Option<&str>, position: Vec3) -> Option<Rc<dyn IFxMesh>>;
}
