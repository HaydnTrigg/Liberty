use liberty_graphics::PipelineTexture;
use liberty_graphics::textures::{TextureLease, TextureLibraryRef};
use liberty_platform::{DacomCrc, Log};

pub struct ShadowTexture {
    library: Option<TextureLibraryRef>,
    initialized: bool,
    texture: PipelineTexture,
    source: TextureLease,
}

impl ShadowTexture {
    pub const NAME: &'static str = "efxshadow";

    pub fn new() -> ShadowTexture {
        ShadowTexture {
            library: None,
            initialized: false,
            texture: PipelineTexture::none(),
            source: TextureLease::none(),
        }
    }

    pub fn texture(&self) -> &PipelineTexture {
        &self.texture
    }

    pub fn source(&self) -> &TextureLease {
        &self.source
    }

    pub fn initialize(&mut self, textures: Option<&TextureLibraryRef>) {
        if self.initialized {
            return;
        }
        self.initialized = true;
        self.library = textures.cloned();
        let found = self.library.as_ref().map(|library| {
            library
                .borrow_mut()
                .acquire_crc(DacomCrc::compute_str(Self::NAME))
        });
        let Some(found) = found.filter(|found| *found != TextureLease::none()) else {
            Log::warning(&format!(
                "couldnt find texture '{}' (from efx.txm?)",
                Self::NAME
            ));
            return;
        };
        self.source = found.clone();
        let texture = found.texture();
        if texture.frame_count() > 0 {
            self.texture = texture.frame(0).texture();
        }
    }

    pub fn release(&mut self) {
        self.source.dispose();
        self.source = TextureLease::none();
    }
}

impl Default for ShadowTexture {
    fn default() -> Self {
        ShadowTexture::new()
    }
}
