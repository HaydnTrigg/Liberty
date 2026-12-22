use liberty_graphics::PipelineTexture;
use liberty_graphics::textures::TextureLease;
use liberty_graphics::textures::TextureObject;
use liberty_platform::DacomCrc;
use liberty_platform::Log;
use liberty_rendering::interop::RenderHost;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LibraryTextureBase {
    pub this: Weak<Self>,
    lease: RefCell<TextureLease>,
    pub has_alpha: Cell<Option<bool>>,
}

impl LibraryTextureBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            lease: RefCell::new(TextureLease::none()),
            has_alpha: Cell::new(None),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn acquire(name: &str) -> TextureLease {
        RenderHost::textures()
            .borrow_mut()
            .acquire_crc(DacomCrc::compute_str(name))
    }
    pub fn query_alpha(texture: &Rc<dyn LibraryTexture>) -> bool {
        let has_alpha = &texture.library_texture_base().has_alpha;
        has_alpha.get().unwrap_or_else(|| {
            let value = texture.texture().format().has_alpha();
            has_alpha.set(Some(value));
            value
        })
    }
}

impl Default for LibraryTextureBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait LibraryTexture: Any {
    fn library_texture_base(&self) -> &LibraryTextureBase;
    fn library_texture_rc(&self) -> Rc<dyn LibraryTexture>;
    fn delete(&self) {
        library_texture_delete(self)
    }
    fn release(&self) {
        self.library_texture_base()
            .lease
            .replace(TextureLease::none())
            .dispose();
    }
    fn get_pipeline_handle(&self, frame: u32) -> PipelineTexture {
        self.get_pipeline_texture(frame)
    }
    fn texture(&self) -> TextureObject {
        self.library_texture_base().lease.borrow().texture()
    }
    fn load(&self, name: &str) {
        self.release();
        let lease = LibraryTextureBase::acquire(name);
        if lease == TextureLease::none() {
            Log::error(&format!("texture ({name}) is not defined"));
        }
        *self.library_texture_base().lease.borrow_mut() = lease;
    }
    fn get_pipeline_texture(&self, frame: u32) -> PipelineTexture {
        self.texture().frame(frame).texture()
    }
    fn set(&self, texture: &TextureObject) {
        self.release();
        let lease = RenderHost::textures().borrow_mut().acquire(texture);
        *self.library_texture_base().lease.borrow_mut() = lease;
    }
}

pub fn library_texture_delete<This: LibraryTexture + ?Sized>(this: &This) {
    this.release();
}

impl LibraryTexture for LibraryTextureBase {
    fn library_texture_base(&self) -> &LibraryTextureBase {
        self
    }
    fn library_texture_rc(&self) -> Rc<dyn LibraryTexture> {
        self.rc()
    }
}
