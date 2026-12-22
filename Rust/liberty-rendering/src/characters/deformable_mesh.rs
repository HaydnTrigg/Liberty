use std::cell::Cell;
use std::rc::{Rc, Weak};

use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::PartName;

use super::{DeformableComponent, DeformablePart, SkeletonInstance};

pub type DeformableMeshRef = Rc<dyn DeformableMesh>;

pub struct DeformableMeshFields {
    references: Cell<i32>,
    component: Weak<DeformableComponent>,
    name: String,
    id: u32,
}

impl DeformableMeshFields {
    pub(crate) fn new(component: &Rc<DeformableComponent>, name: &str) -> DeformableMeshFields {
        DeformableMeshFields {
            references: Cell::new(1),
            component: Rc::downgrade(component),
            name: name.to_string(),
            id: PartName::from_name(name).crc,
        }
    }

    pub(crate) fn component(&self) -> Rc<DeformableComponent> {
        self.component
            .upgrade()
            .unwrap_or_else(|| panic!("The deformable component has been released."))
    }

    pub fn name(&self) -> &str {
        &self.name
    }

    pub fn id(&self) -> u32 {
        self.id
    }
}

pub trait DeformableMesh {
    fn base(&self) -> &DeformableMeshFields;

    fn index_count(&self) -> i32 {
        0
    }

    fn vertex_count(&self) -> i32 {
        0
    }

    fn fill_indices(&self, _part: &DeformablePart) -> bool {
        false
    }

    fn fill_vertices(
        &self,
        _skeleton: &SkeletonInstance,
        _part: &DeformablePart,
        _all: bool,
    ) -> bool {
        false
    }

    fn get_bounding_sphere(&self) -> Option<(f32, Vector)> {
        None
    }

    fn render(&self, camera: &dyn IRenderCamera, part: &DeformablePart);

    fn destroy(&self) {}
}

impl dyn DeformableMesh {
    pub fn name(&self) -> &str {
        self.base().name()
    }

    pub fn id(&self) -> u32 {
        self.base().id()
    }

    pub(crate) fn add_reference(&self) {
        let references = &self.base().references;
        references.set(references.get().wrapping_add(1));
    }

    pub(crate) fn release(&self) {
        let references = &self.base().references;
        references.set(references.get().wrapping_sub(1));
        if references.get() <= 0 {
            if let Some(component) = self.base().component.upgrade() {
                component.remove_mesh(self.id());
            }
            self.destroy();
        }
    }
}
