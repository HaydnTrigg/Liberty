use liberty_engine::mathematics::Vector;
use liberty_platform::interop::Rect;
use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct BigImageBaseBase;

impl BigImageBaseBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait BigImageBase: Any {
    fn big_image_base_base(&self) -> &BigImageBaseBase;
    fn big_image_base_rc(&self) -> Rc<dyn BigImageBase>;
    fn render_rects(&self, source: Option<Rect>, destination: Rect);
    fn set_alpha(&self, alpha: f32);
    fn set_color(&self, color: &mut Vector);
}
