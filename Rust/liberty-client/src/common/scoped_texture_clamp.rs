use liberty_graphics::TextureAddress;
use liberty_rendering::interop::RenderHost;

#[derive(Clone, Copy, Default)]
pub struct ScopedTextureClamp;

impl ScopedTextureClamp {
    pub fn new() -> Self {
        let pipeline = RenderHost::pipeline();
        pipeline.borrow_mut().stage(0).address_u = TextureAddress::Clamp;
        pipeline.borrow_mut().stage(0).address_v = TextureAddress::Clamp;
        Self
    }
    pub fn dispose(&self) {
        self.destruct();
    }
    pub fn destruct(&self) {
        let pipeline = RenderHost::pipeline();
        pipeline.borrow_mut().stage(0).address_u = TextureAddress::Wrap;
        pipeline.borrow_mut().stage(0).address_v = TextureAddress::Wrap;
    }
}
