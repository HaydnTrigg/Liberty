use crate::common::Csys;
use glam::Vec3;
use liberty_thorn::D3DLight;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct RoomLightInfo {
    pub this: Weak<Self>,
    pub csys: Rc<Csys>,
    pub direction: Cell<Vec3>,
    pub d3d_light: Cell<D3DLight>,
    pub light_group: Cell<u8>,
}

impl RoomLightInfo {
    pub fn new() -> Rc<Self> {
        let info = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            csys: Csys::new(),
            direction: Cell::new(Vec3::default()),
            d3d_light: Cell::new(D3DLight::default()),
            light_group: Cell::new(0),
        });
        info.clear();
        info
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {}
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn clear(&self) {
        self.csys.set_identity();
        self.direction.set(Vec3::new(0.0, 0.0, -1.0));
        self.light_group.set(0);
    }
}
