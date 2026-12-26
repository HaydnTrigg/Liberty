use crate::client_config::ClientConfig;
use crate::common::Blend;
use crate::common::DisplayManager;
use crate::common::Paint;
use crate::common::draw_mesh;
use crate::interface::ImageBase;
use crate::interface::ImageBaseBase;
use crate::interface::TgaHeader;
use crate::interface::image_base_delete;
use epaint::Color32;
use epaint::Mesh;
use epaint::pos2;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_graphics::PipelineTexture;
use liberty_graphics::PixelFormat;
use liberty_graphics::TextureFilter;
use liberty_platform::BitmapFile;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use liberty_platform::interop::Rect;
use liberty_rendering::interop::RenderHost;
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
    pub picture: RefCell<Option<Picture>>,
}

impl Image {
    pub fn draw_in_layout(&self) {
        self.draw_centred(
            DisplayManager::layout_width(),
            DisplayManager::layout_height(),
        );
    }
    fn draw_centred(&self, width: i32, height: i32) {
        let picture = self.picture.borrow();
        let Some(picture) = picture.as_ref() else {
            return;
        };
        let left = (DisplayManager::screen_width() - width) / 2;
        let bottom = (DisplayManager::screen_height() - height) / 2;
        picture.draw(Rect {
            left,
            right: left + width,
            top: bottom + height,
            bottom,
        });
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

        let Ok(bytes) = FileSystem::read_all_bytes(&path) else {
            return false;
        };
        let Some(bitmap) =
            BitmapFile::parse(&bytes).filter(|bitmap| matches!(bitmap.bit_count, 16 | 24 | 32))
        else {
            return false;
        };

        let (red_bits, green_bits, blue_bits) = if bitmap.bit_fields {
            (
                Self::count_bits(bitmap.masks[0]),
                Self::count_bits(bitmap.masks[1]),
                Self::count_bits(bitmap.masks[2]),
            )
        } else {
            (8, 8, 8)
        };
        let format = match (bitmap.bit_count, red_bits, green_bits, blue_bits) {
            (16, 5, 6, 5) => PixelFormat::R5G6B5,
            (16, 5, 5, 5) => PixelFormat::X1R5G5B5,
            (24, 8, 8, 8) => PixelFormat::R8G8B8,
            (32, 8, 8, 8) => PixelFormat::X8R8G8B8,
            _ => PixelFormat::Unknown,
        };
        self.create_picture(
            PixelFormat::X8R8G8B8,
            &PictureSource {
                bits: bitmap.rows,
                format,
                width: bitmap.width,
                height: bitmap.height,
                stride: bitmap.row_bytes as i32,
            },
        )
    }
    pub fn load_tga(&self, file: Option<&str>) -> bool {
        if self.picture.borrow().is_some() {
            return true;
        }

        let name = Self::with_tga_path(|tga_path| {
            FileSystem::join(&tga_path.borrow(), file.unwrap_or_default())
        });
        let Some(view) = DataFolder::read_all_bytes(&name) else {
            return false;
        };
        if (view.len() as i32) < TgaHeader::SIZE {
            return false;
        }
        let header = TgaHeader::read(&view);
        if header.pixels() > view.len() as i32 {
            return false;
        }
        let format = header.format();
        if format.bits() < 32 {
            return false;
        }

        self.create_picture(
            PixelFormat::A8R8G8B8,
            &PictureSource {
                bits: &view[header.pixels() as usize..],
                format,
                width: header.width as i32,
                height: header.height as i32,
                stride: (format.bits() + 7) / 8 * header.width as i32,
            },
        )
    }
    fn create_picture(&self, format: PixelFormat, source: &PictureSource) -> bool {
        let Some(picture) = Picture::create(format, source) else {
            Log::error("Failed to create a picture from an image source!");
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

pub struct PictureSource<'a> {
    pub bits: &'a [u8],
    pub format: PixelFormat,
    pub width: i32,
    pub height: i32,
    pub stride: i32,
}

pub struct Picture {
    texture: PipelineTexture,
    width: i32,
    height: i32,
}

impl Picture {
    pub fn create(format: PixelFormat, source: &PictureSource) -> Option<Picture> {
        let mut chosen = PixelFormat::Unknown;
        if source.width <= 0
            || source.height <= 0
            || !RenderHost::textures()
                .borrow()
                .choose_format(format, &mut chosen)
        {
            return None;
        }
        let texture = RenderHost::pipeline().borrow_mut().create_texture(
            (source.width as u32).next_power_of_two() as i32,
            (source.height as u32).next_power_of_two() as i32,
            chosen,
            1,
        );
        if texture == PipelineTexture::none() {
            return None;
        }
        let picture = Picture {
            texture,
            width: source.width,
            height: source.height,
        };
        picture.update(source).then_some(picture)
    }
    pub fn size(&self) -> (i32, i32) {
        (self.width, self.height)
    }
    pub fn update(&self, source: &PictureSource) -> bool {
        source.width == self.width
            && source.height == self.height
            && !source.bits.is_empty()
            && RenderHost::pipeline().borrow_mut().set_texture_level(
                &self.texture,
                0,
                source.width,
                source.height,
                source.stride,
                source.format,
                source.bits,
                &[],
                &[],
            )
    }
    pub fn draw(&self, destination: Rect) {
        let corner = |x: i32, y: i32| pos2(x as f32 - 0.5, y as f32 - 0.5);
        let mut mesh = Mesh::default();
        mesh.add_rect_with_uv(
            epaint::Rect::from_min_max(
                corner(destination.left, destination.top),
                corner(destination.right, destination.bottom),
            ),
            epaint::Rect::from_min_max(pos2(0.0, 0.0), pos2(1.0, 1.0)),
            Color32::WHITE,
        );
        draw_mesh(
            &mesh,
            &Paint::new(self.texture.clone(), Blend::ALPHA, TextureFilter::Point),
        );
    }
}

impl Drop for Picture {
    fn drop(&mut self) {
        self.texture.dispose();
    }
}
