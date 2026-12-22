use crate::common::OpenGl;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct StarLensGlowEntry {
    pub this: Weak<Self>,
    pub x: Cell<f32>,
    pub y: Cell<f32>,
    pub u: Cell<f32>,
    pub v: Cell<f32>,
    pub visibility: Cell<f32>,
}

impl StarLensGlowEntry {
    pub const GLOW_ALPHA: f32 = 0.5;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            x: Cell::new(Default::default()),
            y: Cell::new(Default::default()),
            u: Cell::new(Default::default()),
            v: Cell::new(Default::default()),
            visibility: Cell::new(1.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn update(&self, hidden: f32, rise: f32, fall: f32, scale: f32) {
        let target = (1.0 - hidden) * scale;
        let mut visibility = self.visibility.get();
        if target > visibility {
            visibility += rise;
            if visibility > target {
                visibility = target;
            }
        } else if target < visibility {
            visibility -= fall;
            if visibility < target {
                visibility = target;
            }
        }
        visibility = visibility.clamp(0.0, 1.0);
        self.visibility.set(visibility);
    }
    pub fn draw(&self, position: Vector, size: f32, color: Vector, alpha: f32) {
        OpenGl::color4f(
            color.x,
            color.y,
            color.z,
            Self::GLOW_ALPHA * self.visibility.get() * alpha,
        );
        OpenGl::tex_coord2f(self.u.get(), self.v.get());
        OpenGl::vertex3f(
            size * self.x.get() + position.x,
            size * self.y.get() + position.y,
            0.0,
        );
    }
}
