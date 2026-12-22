use std::rc::Rc;

use super::{ArchetypePart, JointInfo};

pub struct ArchetypeJoint {
    parent: Rc<ArchetypePart>,
    child: Rc<ArchetypePart>,
    info: JointInfo,
}

impl ArchetypeJoint {
    pub fn new(
        parent: Rc<ArchetypePart>,
        child: Rc<ArchetypePart>,
        info: JointInfo,
    ) -> ArchetypeJoint {
        ArchetypeJoint {
            parent,
            child,
            info,
        }
    }

    pub fn parent(&self) -> &Rc<ArchetypePart> {
        &self.parent
    }

    pub fn child(&self) -> &Rc<ArchetypePart> {
        &self.child
    }

    pub fn info(&self) -> &JointInfo {
        &self.info
    }
}
