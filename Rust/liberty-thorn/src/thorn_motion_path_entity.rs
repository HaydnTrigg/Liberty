use std::cell::RefCell;
use std::rc::Rc;

use crate::{IMotionPath, MotionPathProperties, ThornControl, ThornEntity, ThornEntityBase};

#[derive(Default)]
pub struct ThornMotionPathEntity {
    base: ThornEntityBase,
    pub properties: RefCell<MotionPathProperties>,
    motion_path: RefCell<Option<Rc<dyn IMotionPath>>>,
}

impl ThornMotionPathEntity {
    pub fn new() -> ThornMotionPathEntity {
        ThornMotionPathEntity::default()
    }

    pub(crate) fn motion_path(&self) -> Option<Rc<dyn IMotionPath>> {
        self.motion_path.borrow().clone()
    }
}

impl ThornEntity for ThornMotionPathEntity {
    fn base(&self) -> &ThornEntityBase {
        &self.base
    }

    fn initialize(&self) {
        let path = self.properties.borrow().path.clone();
        *self.motion_path.borrow_mut() = path;
    }

    fn bind(&self, control: Rc<dyn ThornControl>) {
        self.base.bind_control(control.clone());
        *self.motion_path.borrow_mut() = control.as_motion_path();
    }

    fn release(&self) {
        let path = self.motion_path.borrow_mut().take();
        drop(path);
        self.base.release_control();
    }
}
