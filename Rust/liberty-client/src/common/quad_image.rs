use crate::common::QuadRect;
use liberty_graphics::PipelineTexture;
use liberty_graphics::textures::TextureFrame;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct QuadImage {
    pub this: Weak<Self>,
    pub texture: RefCell<PipelineTexture>,
    pub uv: Cell<QuadRect>,
}

impl QuadImage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            texture: RefCell::new(PipelineTexture::none()),
            uv: Cell::new(QuadRect::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<QuadImage>) {
        let texture = other.texture.borrow().clone();
        *self.texture.borrow_mut() = texture;
        self.uv.set(other.uv.get());
    }
    pub fn from_frame(frame: &TextureFrame) -> Rc<QuadImage> {
        let image = QuadImage::new();
        *image.texture.borrow_mut() = frame.texture();
        image.uv.set(QuadRect {
            x0: frame.u0,
            y0: frame.v0,
            x1: frame.u1,
            y1: frame.v1,
        });
        image
    }
}
