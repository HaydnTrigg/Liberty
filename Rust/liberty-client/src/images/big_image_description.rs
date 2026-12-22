use crate::images::BigImageRenderCallback;
use liberty_graphics::PixelFormat;
use liberty_graphics::RenderPipelineRef;
use liberty_graphics::textures::TextureLibraryRef;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy)]
pub struct BigImageSource<'a> {
    pub bits: &'a [u8],
    pub format: PixelFormat,
    pub width: i32,
    pub height: i32,
    pub stride: i32,
}

#[derive(Default)]
pub struct BigImageDescription {
    pub this: Weak<Self>,
    pub render_pipeline: Option<RenderPipelineRef>,
    pub texture_library: Option<TextureLibraryRef>,
    pub destination_format: Cell<PixelFormat>,
    pub source_format: Cell<PixelFormat>,
    pub bits: Option<Vec<u8>>,
    pub width: i32,
    pub height: i32,
    pub stride: i32,
    pub render_callback: Option<BigImageRenderCallback>,
}

impl BigImageDescription {
    pub fn new(
        render_pipeline: Option<RenderPipelineRef>,
        texture_library: Option<TextureLibraryRef>,
        destination_format: PixelFormat,
        source: BigImageSource<'_>,
        render_callback: Option<BigImageRenderCallback>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            render_pipeline,
            texture_library,
            destination_format: Cell::new(destination_format),
            source_format: Cell::new(source.format),
            bits: Some(source.bits.to_vec()),
            width: source.width,
            height: source.height,
            stride: source.stride,
            render_callback,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
