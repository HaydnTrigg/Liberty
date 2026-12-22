use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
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
    pub frame: Cell<Transform>,
    pub world: Cell<Transform>,
}

impl GameObjectGeoTransformControl {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object: Watcher::new(None),
            frame: Cell::new(Transform::identity()),
            world: Cell::new(Transform::identity()),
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
    fn set_position(&self, _position: Vector) {}
    fn set_orientation(&self, _orientation: Matrix3) {}
    fn get_position(&self, _position: Vector) -> Vector {
        if let Some(watched) = self.object.get() {
            let mut world = self.world.get();
            world.translation = watched.get_position();
            self.world.set(world);
        }
        self.frame
            .get()
            .inverse_rotate_translate(self.world.get().translation)
    }
    fn get_orientation(&self, _orientation: Matrix3) -> Matrix3 {
        if let Some(watched) = self.object.get() {
            let mut world = self.world.get();
            world.orientation = watched.get_orientation();
            self.world.set(world);
        }
        self.frame.get().orientation.transpose() * self.world.get().orientation
    }
}
