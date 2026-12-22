use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_thorn::ThornControl;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CameraTransformControl {
    pub this: Weak<Self>,
    pub position: Cell<Vector>,
    pub orientation: Cell<Matrix3>,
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
    fn set_position(&self, position: Vector) {
        self.position.set(position);
    }
    fn set_orientation(&self, orientation: Matrix3) {
        self.orientation.set(orientation);
    }
    fn get_position(&self, _position: Vector) -> Vector {
        self.position.get()
    }
    fn get_orientation(&self, _orientation: Matrix3) -> Matrix3 {
        self.orientation.get()
    }
}
