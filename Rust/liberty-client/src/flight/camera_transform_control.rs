use glam::{Mat3, Vec3};
use liberty_thorn::ThornControl;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CameraTransformControl {
    pub this: Weak<Self>,
    pub position: Cell<Vec3>,
    pub orientation: Cell<Mat3>,
}

impl CameraTransformControl {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            position: Cell::new(Default::default()),
            orientation: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl ThornControl for CameraTransformControl {
    fn set_position(&self, position: Vec3) {
        self.position.set(position);
    }
    fn set_orientation(&self, orientation: Mat3) {
        self.orientation.set(orientation);
    }
    fn get_position(&self, _position: Vec3) -> Vec3 {
        self.position.get()
    }
    fn get_orientation(&self, _orientation: Mat3) -> Mat3 {
        self.orientation.get()
    }
}
