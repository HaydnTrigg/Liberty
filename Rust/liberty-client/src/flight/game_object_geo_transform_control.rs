use glam::{Affine3, Mat3, Vec3};
use liberty_game::common::BaseWatcher;
use liberty_game::common::SpaceObject;
use liberty_game::common::Watcher;
use liberty_thorn::ThornControl;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct GameObjectGeoTransformControl {
    pub this: Weak<Self>,
    pub object: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub frame: Cell<Affine3>,
    pub world: Cell<Affine3>,
}

impl GameObjectGeoTransformControl {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object: Watcher::new(None),
            frame: Cell::new(Affine3::IDENTITY),
            world: Cell::new(Affine3::IDENTITY),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.object.delete();
    }
}

impl ThornControl for GameObjectGeoTransformControl {
    fn set_position(&self, _position: Vec3) {}
    fn set_orientation(&self, _orientation: Mat3) {}
    fn get_position(&self, _position: Vec3) -> Vec3 {
        if let Some(watched) = self.object.get() {
            let mut world = self.world.get();
            world.translation = watched.get_position();
            self.world.set(world);
        }
        self.frame
            .get()
            .inverse()
            .transform_point3(self.world.get().translation)
    }
    fn get_orientation(&self, _orientation: Mat3) -> Mat3 {
        if let Some(watched) = self.object.get() {
            let mut world = self.world.get();
            world.matrix3 = watched.get_orientation();
            self.world.set(world);
        }
        self.frame.get().matrix3.transpose() * self.world.get().matrix3
    }
}
