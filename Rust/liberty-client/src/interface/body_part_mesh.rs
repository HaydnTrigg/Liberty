use liberty_rendering::characters::DeformPartMeshDescription;
use liberty_rendering::characters::DeformPartMeshDescriptionRef;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct BodyPartMesh {
    pub this: Weak<Self>,
    pub name: RefCell<String>,
    pub description: DeformPartMeshDescriptionRef,
}

impl BodyPartMesh {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: RefCell::new(String::new()),
            description: DeformPartMeshDescription::new_ref(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
