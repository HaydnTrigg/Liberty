use crate::client_config::ClientConfig;
use crate::common::DisplayManager;
use crate::common::OpenGl;
use crate::common::QuadCache;
use crate::images::BigImage;
use crate::images::BigImageBase;
use crate::images::BigImageDescription;
use crate::images::BigImageRenderCallback;
use crate::images::BigImageSource;
use crate::interface::ImageBase;
use crate::interface::ImageBaseBase;
use crate::interface::TgaHeader;
use crate::interface::image_base_delete;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_graphics::BlendFactor;
use liberty_graphics::CompareFunction;
use liberty_graphics::CullMode;
use liberty_graphics::PixelFormat;
use liberty_graphics::ScopedState;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use liberty_platform::interop::Rect;
use liberty_platform::interop::gdi;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::MaterialStates;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static IMAGE_TGA_PATH: RefCell<String> = RefCell::new("".to_string());
}

#[derive(Default)]
pub struct Image {
    pub this: Weak<Self>,
    pub base: ImageBaseBase,
    pub picture: RefCell<Option<Rc<dyn BigImageBase>>>,
}

impl Image {
    pub fn draw_in_layout(&self) {
        self.draw_centred(
            DisplayManager::layout_width(),
            DisplayManager::layout_height(),
        );
    }
    fn draw_centred(&self, width: i32, height: i32) {
        let Some(picture) = self.picture.borrow().clone() else {
            return;
        };

        OpenGl::ortho_screen();

        let pipeline = RenderHost::pipeline();
        let _cull = ScopedState::new(&pipeline, |states| &mut states.cull_mode, CullMode::None);
        let _z_function = ScopedState::new(
            &pipeline,
            |states| &mut states.z_function,
            CompareFunction::Always,
        );
        let _z_write = ScopedState::new(&pipeline, |states| &mut states.z_write_enable, false);
        let _z_enable = ScopedState::new(&pipeline, |states| &mut states.z_enable, false);
        let _source_blend = ScopedState::new(
            &pipeline,
            |states| &mut states.source_blend,
            BlendFactor::SourceAlpha,
        );
        let _destination_blend = ScopedState::new(
            &pipeline,
            |states| &mut states.destination_blend,
            BlendFactor::InverseSourceAlpha,
        );
        let _blend = ScopedState::new(&pipeline, |states| &mut states.alpha_blend_enable, true);

        MaterialStates::modulate(pipeline.borrow_mut().stage(0));
        MaterialStates::disable(pipeline.borrow_mut().stage(1));

        let left = (DisplayManager::screen_width() - width) / 2;
        let bottom = (DisplayManager::screen_height() - height) / 2;
        let destination = Rect {
            left,
            right: left + width,
            top: bottom + height,
            bottom,
        };
        let mut color = Vector::new(1.0, 1.0, 1.0);
        picture.set_alpha(1.0);
        picture.set_color(&mut color);
        picture.render_rects(None, destination);
    }
    pub fn with_tga_path<R>(f: impl FnOnce(&RefCell<String>) -> R) -> R {
        IMAGE_TGA_PATH.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ImageBaseBase::new(),
            picture: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn release(&self) {
        *self.picture.borrow_mut() = None;
    }
    pub fn load_bmp(&self, file: Option<&str>) -> bool {
        if self.picture.borrow().is_some() {
            return true;
        }

        let mut path = ClientConfig::current().data_path.borrow().clone();
        if !path.is_empty() && !path.ends_with('\\') {
            path.push('\\');
        }
        Self::with_tga_path(|tga_path| path.push_str(&tga_path.borrow()));
        path.push_str(file.unwrap_or_default());

        let bitmap =
            FileSystem::read_all_bytes(&path).map_or(0, |bytes| gdi::load_bitmap_memory(&bytes));
        if bitmap == 0 {
            return false;
        }

        let mut result = false;
        let mut dib = gdi::DibSection::default();
        if gdi::get_object(bitmap, &mut dib) == size_of::<gdi::DibSection>() as i32
            && matches!(
                dib.ds_bmih.bi_compression,
                gdi::BitmapCompression::Rgb | gdi::BitmapCompression::BitFields
            )
            && matches!(dib.ds_bmih.bi_bit_count, 16 | 24 | 32)
        {
            let mut red_bits = 8;
            let mut green_bits = 8;
            let mut blue_bits = 8;
            if dib.ds_bmih.bi_compression != gdi::BitmapCompression::Rgb {
                red_bits = Self::count_bits(dib.ds_bitfields[0]);
                green_bits = Self::count_bits(dib.ds_bitfields[1]);
                blue_bits = Self::count_bits(dib.ds_bitfields[2]);
            }

            let mut source_format =
                match (dib.ds_bmih.bi_bit_count, red_bits, green_bits, blue_bits) {
                    (16, 5, 6, 5) => PixelFormat::R5G6B5,
                    (16, 5, 5, 5) => PixelFormat::X1R5G5B5,
                    (24, 8, 8, 8) => PixelFormat::R8G8B8,
                    (32, 8, 8, 8) => PixelFormat::X8R8G8B8,
                    _ => PixelFormat::Unknown,
                };
            let mut destination_format = PixelFormat::X8R8G8B8;
            let mut bits = vec![0; (dib.ds_bm.bm_width_bytes * dib.ds_bm.bm_height) as usize];
            gdi::get_bitmap_bits(bitmap, &mut bits);
            result = self.create_picture(
                &mut destination_format,
                &mut bits,
                &mut source_format,
                dib.ds_bm.bm_width,
                dib.ds_bm.bm_height,
                dib.ds_bm.bm_width_bytes,
            );
        }
        gdi::delete_object(bitmap);
        result
    }
    pub fn load_tga(&self, file: Option<&str>) -> bool {
        if self.picture.borrow().is_some() {
            return true;
        }

        let name = Self::with_tga_path(|tga_path| {
            FileSystem::join(&tga_path.borrow(), file.unwrap_or_default())
        });
        let Some(mut view) = DataFolder::read_all_bytes(&name) else {
            return false;
        };
        if (view.len() as i32) < TgaHeader::SIZE {
            return false;
        }
        let header = TgaHeader::read(&view);
        if header.pixels() > view.len() as i32 {
            return false;
        }
        let mut source_format = header.format();
        if source_format.bits() < 32 {
            return false;
        }

        let stride = (source_format.bits() + 7) / 8 * header.width as i32;
        let mut destination_format = PixelFormat::A8R8G8B8;
        self.create_picture(
            &mut destination_format,
            &mut view[header.pixels() as usize..],
            &mut source_format,
            header.width as i32,
            header.height as i32,
            stride,
        )
    }
    fn create_picture(
        &self,
        destination_format: &mut PixelFormat,
        bits: &mut [u8],
        source_format: &mut PixelFormat,
        width: i32,
        height: i32,
        stride: i32,
    ) -> bool {
        let render_callback: BigImageRenderCallback = Rc::new(|texture, color, rect, tile_uvs| {
            QuadCache::draw_image(texture.clone(), color, rect, tile_uvs)
        });
        let description = BigImageDescription::new(
            Some(RenderHost::pipeline()),
            Some(RenderHost::textures()),
            *destination_format,
            BigImageSource {
                bits,
                format: *source_format,
                width,
                height,
                stride,
            },
            Some(render_callback),
        );
        let Some(picture) = BigImage::create(&description) else {
            Log::error("Failed to create a BigImage from an image source!");
            return false;
        };
        *self.picture.borrow_mut() = Some(picture);
        true
    }
    pub fn count_bits(mask: u32) -> i32 {
        mask.count_ones() as i32
    }
}

impl ImageBase for Image {
    fn image_base_base(&self) -> &ImageBaseBase {
        &self.base
    }
    fn image_base_rc(&self) -> Rc<dyn ImageBase> {
        self.rc()
    }
    fn delete(&self) {
        self.release();
        image_base_delete(self);
    }
    fn load(&self, file: &str) -> bool {
        if file
            .rfind('.')
            .is_some_and(|dot_index| eq_ignore_case(&file[dot_index + 1..], "bmp"))
        {
            return self.load_bmp(Some(file));
        }
        self.load_tga(Some(file))
    }
    fn draw(&self) {
        let pane = DisplayManager::window_pane();
        let (width, height) = (pane.right - pane.left + 1, pane.bottom - pane.top + 1);
        let (cover_width, cover_height) = (width.max(height * 4 / 3), height.max(width * 3 / 4));
        self.draw_centred(cover_width, cover_height);
    }
}
