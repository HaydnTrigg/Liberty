use glam::Vec3;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SpawnObstacle {
    pub this: Weak<Self>,
    pub position: Cell<Vec3>,
    pub radius: Cell<f32>,
}

impl SpawnObstacle {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            position: Cell::new(Default::default()),
            radius: Cell::new(Default::default()),
        })
    }
    pub fn new_position_radius(position: Vec3, radius: f32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            position: Cell::new(position),
            radius: Cell::new(radius),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<SpawnObstacle> {
        let copy = SpawnObstacle::new();
        copy.position.set(self.position.get());
        copy.radius.set(self.radius.get());
        copy
    }
    pub fn copy_from(&self, other: &Rc<SpawnObstacle>) {
        self.position.set(other.position.get());
        self.radius.set(other.radius.get());
    }
}
