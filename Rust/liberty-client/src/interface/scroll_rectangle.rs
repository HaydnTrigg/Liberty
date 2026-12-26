use glam::Vec3;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ScrollRectangle {
    pub this: Weak<Self>,
    pub left: Cell<f32>,
    pub top: Cell<f32>,
    pub right: Cell<f32>,
    pub bottom: Cell<f32>,
    pub hot: Cell<bool>,
}

impl ScrollRectangle {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            left: Cell::new(Default::default()),
            top: Cell::new(Default::default()),
            right: Cell::new(Default::default()),
            bottom: Cell::new(Default::default()),
            hot: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set(&self, left: f32, top: f32, right: f32, bottom: f32) {
        self.left.set(left);
        self.top.set(top);
        self.right.set(right);
        self.bottom.set(bottom);
    }
    pub fn edges(&self) -> (f32, f32, f32, f32) {
        (
            self.left.get(),
            self.top.get(),
            self.right.get(),
            self.bottom.get(),
        )
    }
    pub fn contains(&self, point: Vec3) -> bool {
        point.x >= self.left.get()
            && point.x <= self.right.get()
            && point.y <= self.top.get()
            && point.y >= self.bottom.get()
    }
}
