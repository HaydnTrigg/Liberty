use crate::common::LibraryTexture;
use crate::common::LibraryTextureBase;
use crate::common::QuadRect;
use liberty_graphics::textures::TextureObject;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct Shape {
    pub this: Weak<Self>,
    pub base: LibraryTextureBase,
    pub u0: Cell<f32>,
    pub v0: Cell<f32>,
    pub u1: Cell<f32>,
    pub v1: Cell<f32>,
    pub width: Cell<i32>,
    pub height: Cell<i32>,
}

impl Shape {
    pub const MAX_PUFF_SHAPES: i32 = 8;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: LibraryTextureBase::new(),
            u0: Cell::new(0.0),
            v0: Cell::new(0.0),
            u1: Cell::new(0.0),
            v1: Cell::new(0.0),
            width: Cell::new(0),
            height: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_texture(&self, texture: &TextureObject) {
        self.set(texture);
        if self.texture() != TextureObject::none() {
            self.set_rect(
                0.0,
                0.0,
                0.0,
                0.0,
                QuadRect {
                    x0: -1.0,
                    y0: -1.0,
                    x1: -1.0,
                    y1: -1.0,
                },
            );
        }
    }
    pub fn set_rect(&self, x: f32, y: f32, width: f32, height: f32, corners: QuadRect) {
        let (mut x, mut y, mut width, mut height) = (x, y, width, height);
        let image = self.texture().frame(0);
        let texture_width = image.texture().width();
        let texture_height = image.texture().height();

        if x <= 1.0 && y <= 1.0 {
            x *= texture_width as f32;
            y *= texture_height as f32;
        }

        if width != 0.0 && height != 0.0 {
            if width <= 1.0 && height <= 1.0 {
                width *= texture_width as f32;
                height *= texture_height as f32;
            }
        } else {
            width = texture_width as f32;
            height = texture_height as f32;
        }

        let right = x + width;
        let bottom = y + height;
        self.u0.set((x + 0.01) / texture_width as f32);
        self.v0.set((y + 0.01) / texture_height as f32);
        self.u1.set((right - 0.01) / texture_width as f32);
        self.v1.set((bottom - 0.01) / texture_height as f32);
        self.width.set(FloatConversion::float_to_int(width));
        self.height.set(FloatConversion::float_to_int(height));
        let _ = corners;
    }
}

impl LibraryTexture for Shape {
    fn library_texture_base(&self) -> &LibraryTextureBase {
        &self.base
    }
    fn library_texture_rc(&self) -> Rc<dyn LibraryTexture> {
        self.rc()
    }
}
