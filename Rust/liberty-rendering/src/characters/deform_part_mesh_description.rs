use std::cell::RefCell;
use std::rc::Rc;

pub type DeformPartMeshDescriptionRef = Rc<RefCell<DeformPartMeshDescription>>;

#[derive(Clone, Debug, Default)]
pub struct DeformPartMeshDescription {
    pub mesh_name: Option<String>,

    pub lod_fraction: f32,
}

impl DeformPartMeshDescription {
    pub fn new_ref() -> DeformPartMeshDescriptionRef {
        Rc::new(RefCell::new(DeformPartMeshDescription::default()))
    }
}
