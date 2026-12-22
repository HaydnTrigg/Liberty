use crate::common::Shape;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ButtonIcon {
    pub this: Weak<Self>,
    pub name: String,
    pub texture_u: f32,
    pub texture_v: f32,
    pub size: f32,
    pub shape: Option<Rc<Shape>>,
    pub scale: f32,
}

impl ButtonIcon {
    pub fn new(
        name: String,
        texture_u: f32,
        texture_v: f32,
        size: f32,
        shape: Option<Rc<Shape>>,
        scale: f32,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name,
            texture_u,
            texture_v,
            size,
            shape,
            scale,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
