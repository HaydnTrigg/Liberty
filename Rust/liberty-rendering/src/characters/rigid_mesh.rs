use std::cell::RefCell;
use std::rc::Rc;

use liberty_engine::cameras::IRenderCamera;
use liberty_engine::scene::ArchetypeLease;
use liberty_platform::{Log, LogSeverity};

use super::{DeformableComponent, DeformableMesh, DeformableMeshFields, DeformablePart};

pub struct RigidMesh {
    base: DeformableMeshFields,
    archetype: RefCell<ArchetypeLease>,
}

impl RigidMesh {
    pub(crate) fn new(
        component: &Rc<DeformableComponent>,
        name: &str,
        archetype: ArchetypeLease,
    ) -> RigidMesh {
        RigidMesh {
            base: DeformableMeshFields::new(component, name),
            archetype: RefCell::new(archetype),
        }
    }
}

impl DeformableMesh for RigidMesh {
    fn base(&self) -> &DeformableMeshFields {
        &self.base
    }

    fn destroy(&self) {
        self.archetype.borrow_mut().dispose();
    }

    fn render(&self, _camera: &dyn IRenderCamera, _part: &DeformablePart) {
        Log::once(
            LogSeverity::Warning,
            "Deformable.RigidPart",
            "Deformable: a rigid part (a VMesh of a deformable) is not drawn",
        );
    }
}
