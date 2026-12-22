use liberty_graphics::numerics::Vector4;
use liberty_rendering::materials::AppearanceColor;
use liberty_rendering::materials::IAppearanceColor;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ObjectColor {
    pub this: Weak<Self>,
    pub r: Cell<f32>,
    pub g: Cell<f32>,
    pub b: Cell<f32>,
    pub alpha: Cell<f32>,
}

impl ObjectColor {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            r: Cell::new(1.0),
            g: Cell::new(1.0),
            b: Cell::new(1.0),
            alpha: Cell::new(1.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl IAppearanceColor for ObjectColor {
    fn appearance_color(&self) -> AppearanceColor {
        AppearanceColor::new(
            Vector4::new(self.r.get(), self.g.get(), self.b.get(), 1.0),
            self.alpha.get(),
        )
    }
}
