use crate::images::BigImageRectangle;
use crate::images::BigImageUv;
use liberty_graphics::PipelineTexture;
use std::rc::Rc;

pub type BigImageRenderCallback =
    Rc<dyn Fn(&PipelineTexture, u32, &Rc<BigImageRectangle>, &mut [BigImageUv])>;
