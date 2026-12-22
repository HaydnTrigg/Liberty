use crate::common::Csys;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct RoomCameraInfo {
    pub this: Weak<Self>,
    pub name: RefCell<String>,
    pub csys: Rc<Csys>,
    pub fov: Cell<f32>,
    pub near_plane: Cell<f32>,
    pub far_plane: Cell<f32>,
}

impl RoomCameraInfo {
    pub const DEFAULT_FOV: f32 = 35.0;
    pub const DEFAULT_NEAR_PLANE: f32 = 0.25;
    pub const DEFAULT_FAR_PLANE: f32 = 1000000.0;
    pub fn new() -> Rc<Self> {
        let info = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: RefCell::new(String::new()),
            csys: Csys::new(),
            fov: Cell::new(0.0),
            near_plane: Cell::new(0.0),
            far_plane: Cell::new(0.0),
        });
        info.clear();
        info
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<RoomCameraInfo>) {
        let name = other.name.borrow().clone();
        *self.name.borrow_mut() = name;
        self.csys.copy_from(&other.csys);
        self.fov.set(other.fov.get());
        self.near_plane.set(other.near_plane.get());
        self.far_plane.set(other.far_plane.get());
    }
    pub fn clear(&self) {
        *self.name.borrow_mut() = String::new();
        self.csys.set_identity();
        self.fov.set(Self::DEFAULT_FOV);
        self.near_plane.set(Self::DEFAULT_NEAR_PLANE);
        self.far_plane.set(Self::DEFAULT_FAR_PLANE);
    }
}
