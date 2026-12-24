use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::DisplayManager;
use crate::common::IFont;
use crate::common::OpenGl;
use crate::common::QuadBlend;
use crate::common::QuadCache;
use crate::common::QuadGroup;
use crate::common::QuadImage;
use crate::common::QuadRect;
use crate::common::Required;
use crate::common::Rgba;
use crate::common::ScreenPoint;
use crate::common::TextSize;
use crate::common::WString;
use crate::common::w_string::utf16_length;
use crate::interface::WindowManager;
use indexmap::IndexMap;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_graphics::CompareFunction;
use liberty_graphics::PipelineTexture;
use liberty_graphics::PixelFormat;
use liberty_graphics::PixelRectangle;
use liberty_graphics::ScopedState;
use liberty_graphics::TextureFilter;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use liberty_platform::interop::Rect;
use liberty_platform::interop::gdi;
use liberty_platform::interop::gdi::BackgroundMode;
use liberty_platform::interop::gdi::BitmapCompression;
use liberty_platform::interop::gdi::BitmapInfo;
use liberty_platform::interop::gdi::BitmapInfoHeader;
use liberty_platform::interop::gdi::Logfont;
use liberty_platform::interop::gdi::Size;
use liberty_platform::interop::gdi::TextAlign;
use liberty_platform::interop::gdi::TextMetric;
use liberty_platform::interop::gdi::TextOutOptions;
use liberty_rendering::interop::RenderHost;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub type NumberGlyphCache = Vec<(Rc<dyn IFont>, Rc<FontNumberGlyphs>)>;

thread_local! {
    static FONT_SHADOW_COLOR: Cell<Rgba> = Cell::new(Rgba::new_u8_u8_u8_u8(8, 8, 8, 255));
    static FONT_GENERATION: Cell<i32> = const { Cell::new(1) };
    static FONT_TEXT_COLOR: Cell<Rgba> = Cell::new(Rgba::new());
    static FONT_QUAD_GROUP: Cell<QuadGroup> = Cell::new(QuadGroup::new_name("font"));
    static FONT_BITMAP: Rc<FontTextBitmap> = Font::initial_bitmap();
    static FONT_TILE_POOL: Rc<FontTilePool> = Font::initial_tile_pool();
    static FONT_NUMBER_TEXT: Rc<WString> = Font::initial_number_text();
    static FONT_NUMBER_GLYPHS: RefCell<NumberGlyphCache> = RefCell::new(Default::default());
    static FONT_FONTS: RefCell<Vec<Rc<FontGdiFont>>> = RefCell::new(Default::default());
    static FONT_GLYPH_NUMBER_STRING_PRINT_NUMBERS_READY: Cell<bool> = Cell::new(Default::default());
    static FONT_GLYPH_NUMBER_STRING_PRINT_NUMBER_INDEX: RefCell<Vec<i8>> = RefCell::new(vec![0; 256]);
}

pub struct Font;

impl Font {
    pub const NUMBER_CHARS: &str = "-.0123456789MK%/";
    pub const NUMBER_CHAR_COUNT: i32 = 17;
    pub const BITMAP_SIZE: u32 = 1024;
    pub fn shadow_color() -> Rgba {
        FONT_SHADOW_COLOR.with(Cell::get)
    }
    pub fn set_shadow_color(value: Rgba) {
        FONT_SHADOW_COLOR.with(|cell| cell.set(value));
    }
    const BLACK_COLOR: i32 = 0;
    const WHITE_COLOR: i32 = 16777215;
    pub fn generation() -> i32 {
        FONT_GENERATION.with(Cell::get)
    }
    pub fn set_generation(value: i32) {
        FONT_GENERATION.with(|cell| cell.set(value));
    }
    pub fn text_color() -> Rgba {
        FONT_TEXT_COLOR.with(Cell::get)
    }
    pub fn set_text_color(value: Rgba) {
        FONT_TEXT_COLOR.with(|cell| cell.set(value));
    }
    pub fn quad_group() -> QuadGroup {
        FONT_QUAD_GROUP.with(Cell::get)
    }
    pub fn set_quad_group(value: QuadGroup) {
        FONT_QUAD_GROUP.with(|cell| cell.set(value));
    }
    fn initial_bitmap() -> Rc<FontTextBitmap> {
        FontTextBitmap::new()
    }
    pub fn bitmap() -> Rc<FontTextBitmap> {
        FONT_BITMAP.with(Clone::clone)
    }
    fn initial_tile_pool() -> Rc<FontTilePool> {
        FontTilePool::new()
    }
    pub fn tile_pool() -> Rc<FontTilePool> {
        FONT_TILE_POOL.with(Clone::clone)
    }
    fn initial_number_text() -> Rc<WString> {
        WString::new_text(Some("-.0123456789MK%/"))
    }
    pub fn number_text() -> Rc<WString> {
        FONT_NUMBER_TEXT.with(Clone::clone)
    }
    pub fn with_number_glyphs<R>(f: impl FnOnce(&RefCell<NumberGlyphCache>) -> R) -> R {
        FONT_NUMBER_GLYPHS.with(f)
    }
    pub fn with_fonts<R>(f: impl FnOnce(&RefCell<Vec<Rc<FontGdiFont>>>) -> R) -> R {
        FONT_FONTS.with(f)
    }
    pub fn create_string() -> Rc<dyn FontString> {
        FontRenderedString::new()
    }
    pub fn size_to_screen(width: f32, height: f32, distance: f32) -> ScreenPoint {
        let mut depth = distance.abs();
        if depth < 0.001 {
            depth = 1.0;
        }

        let camera = WindowManager::camera();
        let base = camera.engine_camera_base();
        let scale = base.near_clip.get() / depth;
        ScreenPoint {
            x: base.pixels_per_unit_x.get() / base.near_clip.get() * scale * width,
            y: -(base.pixels_per_unit_y.get() / base.near_clip.get() * scale * height),
        }
    }
    pub fn to_screen(point: Vector) -> ScreenPoint {
        let mut screen = ScreenPoint::default();
        let mut depth = 0.0f32;
        if !WindowManager::camera().point_to_screen(&mut screen.x, &mut screen.y, &mut depth, point)
        {
            screen.x = 0.0;
            screen.y = 0.0;
        }

        screen
    }
    pub fn set_color(color: Rgba) {
        Font::set_text_color(color);
    }
    pub fn require_font(nickname: &str) -> Rc<dyn IFont> {
        Font::find_font(Some(nickname))
            .unwrap_or_else(|| panic!("There is no font named {nickname}."))
    }
    pub fn find_font(nickname: Option<&str>) -> Option<Rc<dyn IFont>> {
        let fonts = Font::with_fonts(|fonts| fonts.borrow().clone());
        fonts
            .into_iter()
            .find(|font| {
                nickname.is_some_and(|nickname| eq_ignore_case(&font.get_nickname(), nickname))
            })
            .map(|font| font as Rc<dyn IFont>)
    }
    pub fn read_file(file: Option<&str>) {
        let path = DataFolder::path(file.unwrap_or(""));

        let mut ini = IniReader::new();
        if !ini.open(&path) {
            return;
        }

        while ini.read_header() {
            if !ini.is_header("TrueType") {
                continue;
            }

            let mut nickname = String::new();
            let mut face = String::new();
            let mut fixed_height = 0.0f32;
            while ini.read_value() {
                if ini.is_value("nickname") {
                    nickname = ini.value();
                } else if ini.is_value("font") {
                    face = ini.get_string(0);
                } else if ini.is_value("fixed_height") {
                    fixed_height = ini.get_float(0);
                }
            }

            let new_font = FontGdiFont::new();
            Font::with_fonts(|fonts| fonts.borrow_mut().push(new_font.clone()));
            new_font.set_nickname(Some(&nickname));

            let description = FontDescription::new();
            *description.face.borrow_mut() = Some(face);
            description.fixed_height.set(fixed_height);
            if !new_font.init(&description) {
                Log::error(&format!("failed to create FONT font {nickname}"));
            }
        }
    }
    pub fn shutdown() {
        Font::bitmap().release();
        let fonts = Font::with_fonts(|fonts| fonts.borrow().clone());
        for font in &fonts {
            font.delete();
        }

        Font::with_fonts(|fonts| fonts.borrow_mut().clear());
        Font::tile_pool().clear();
        Font::reset_number_glyphs();
        QuadCache::clear();
    }
    pub fn flush() {
        OpenGl::push_projection();
        OpenGl::ortho_screen();

        let pipeline = RenderHost::pipeline();
        let magnification_filter = pipeline.borrow_mut().stage(0).magnification_filter;
        let minification_filter = pipeline.borrow_mut().stage(0).minification_filter;
        pipeline.borrow_mut().stage(0).magnification_filter = TextureFilter::Point;
        pipeline.borrow_mut().stage(0).minification_filter = TextureFilter::Point;

        let depth_function_state = ScopedState::new(
            &pipeline,
            |states| &mut states.z_function,
            CompareFunction::Always,
        );
        let depth_write_state =
            ScopedState::new(&pipeline, |states| &mut states.z_write_enable, false);
        QuadCache::flush(&pipeline, Font::quad_group());
        pipeline.borrow_mut().stage(0).magnification_filter = magnification_filter;
        pipeline.borrow_mut().stage(0).minification_filter = minification_filter;
        OpenGl::pop_projection();

        drop(depth_write_state);
        drop(depth_function_state);
    }
    pub fn reset() {
        let generation = Font::generation().wrapping_add(1);
        Font::set_generation(generation);
        if generation == 0 {
            Font::set_generation(1);
        }

        Font::reset_number_glyphs();
        Font::bitmap().release();
        Font::bitmap().init();
    }
    pub fn census_fonts(census: &Rc<CensusWriter>) {
        census.section(Some("client.font"));
        let mut index = 0i32;
        let fonts = Font::with_fonts(|fonts| fonts.borrow().clone());
        for font in &fonts {
            let scope = CensusScope::new(census.clone(), &format!("font[{index}]"));
            index += 1;
            census.text(Some("nickname"), Some(&font.nickname.borrow()));
            census.text(Some("name"), Some(&font.name.borrow()));
            census.text(Some("face"), Some(&font.face.borrow()));
            census.real(Some("fixed_height"), font.fixed_height.get());
            scope.dispose();
        }
        let count_scope = CensusScope::new(census.clone(), "font");
        census.integer(Some("count"), i64::from(index));
        count_scope.dispose();
    }
    pub fn quad_color(color: Rgba) -> u32 {
        (u32::from(Font::text_color().a) << 24)
            | (u32::from(color.r) << 16)
            | (u32::from(color.g) << 8)
            | u32::from(color.b)
    }
    pub fn next_power_of_two(value: u32) -> u32 {
        if (value & value.wrapping_sub(1)) == 0 {
            return value;
        }

        let mut power = if value > 64 { 128u32 } else { 1u32 };
        while power < value {
            power <<= 1;
        }

        power
    }
    pub fn get_number_glyphs(font: Option<&Rc<dyn IFont>>) -> Option<Rc<FontNumberGlyphs>> {
        let font = font?;

        let found = Font::with_number_glyphs(|glyphs| {
            glyphs
                .borrow()
                .iter()
                .find(|(key, _)| same_font(Some(key), Some(font)))
                .map(|(_, entry)| entry.clone())
        });
        let entry = match found {
            Some(entry) => {
                entry.reference_count.set(entry.reference_count.get() + 1);
                entry
            }
            None => {
                let entry = FontNumberGlyphs::new(font.clone());
                Font::with_number_glyphs(|glyphs| {
                    glyphs.borrow_mut().push((font.clone(), entry.clone()))
                });
                entry
            }
        };

        Some(entry)
    }
    pub fn reset_number_glyphs() {
        let entries: Vec<Rc<FontNumberGlyphs>> = Font::with_number_glyphs(|glyphs| {
            glyphs
                .borrow()
                .iter()
                .map(|(_, entry)| entry.clone())
                .collect()
        });
        for entry in &entries {
            entry.reset();
        }
    }
}

#[derive(Default)]
pub struct FontStringBase;

impl FontStringBase {
    pub fn new() -> Self {
        Self
    }
}

pub trait FontString: Any {
    fn font_string_base(&self) -> &FontStringBase;
    fn font_string_rc(&self) -> Rc<dyn FontString>;
    fn add_ref(&self);
    fn release(&self);
    fn set_font(&self, font: Option<Rc<dyn IFont>>);
    fn get_font(&self) -> Option<Rc<dyn IFont>>;
    fn get_text(&self) -> Option<String>;
    fn set_text(&self, text: Option<&str>);
    fn get_size(&self) -> TextSize;
    fn set_shadow_color(&self, color: Rgba);
    fn set_shadow(&self, shadow: bool);
    fn draw(&self, position: &[f32], left_cutoff: f32, right_cutoff: f32);
}

#[derive(Default)]
pub struct FontNumberStringBase {
    pub base: FontStringBase,
}

impl FontNumberStringBase {
    pub fn new() -> Self {
        Self {
            base: FontStringBase::new(),
        }
    }
}

pub trait FontNumberString: FontString {
    fn font_number_string_base(&self) -> &FontNumberStringBase;
    fn font_number_string_rc(&self) -> Rc<dyn FontNumberString>;
    fn print(&self, text: &str);
}

#[derive(Default)]
pub struct FontTextBitmap {
    pub this: Weak<Self>,
    pub bitmap_handle: Cell<isize>,
    pub previous_bitmap: Cell<isize>,
    pub bits: RefCell<Vec<u16>>,
    pub format: Cell<BitmapInfo>,
    pub device_context: Cell<isize>,
    pub width: Cell<u32>,
    pub height: Cell<u32>,
}

impl FontTextBitmap {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            bitmap_handle: Cell::new(Default::default()),
            previous_bitmap: Cell::new(Default::default()),
            bits: RefCell::new(Default::default()),
            format: Cell::new(Default::default()),
            device_context: Cell::new(Default::default()),
            width: Cell::new(Default::default()),
            height: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn init(&self) {
        self.width.set(Font::BITMAP_SIZE);
        self.height.set(Font::BITMAP_SIZE);
        let (width, height) = (self.width.get(), self.height.get());
        *self.bits.borrow_mut() = vec![0u16; (width * height) as usize];
        let mut format = BitmapInfo::default();
        format.bmi_header.bi_size = BitmapInfoHeader::SIZE;
        format.bmi_header.bi_bit_count = 16;
        format.bmi_header.bi_planes = 1;
        format.bmi_header.bi_compression = BitmapCompression::Rgb;
        format.bmi_header.bi_size_image = width * height * 2;
        format.bmi_header.bi_width = width as i32;
        format.bmi_header.bi_height = -(height as i32);

        let screen_context = gdi::get_dc(0);
        self.device_context
            .set(gdi::create_compatible_dc(screen_context));
        self.bitmap_handle.set(gdi::create_compatible_bitmap(
            screen_context,
            width as i32,
            height as i32,
        ));
        gdi::get_dib_bits_info(
            self.device_context.get(),
            self.bitmap_handle.get(),
            0,
            1,
            &mut format,
        );
        gdi::release_dc(0, screen_context);
        self.format.set(format);

        self.previous_bitmap.set(gdi::select_object(
            self.device_context.get(),
            self.bitmap_handle.get(),
        ));
        gdi::set_text_align(self.device_context.get(), TextAlign::TopLeft);
        gdi::set_bk_color(self.device_context.get(), Font::BLACK_COLOR as u32);
        gdi::set_bk_mode(self.device_context.get(), BackgroundMode::Transparent);
        gdi::set_text_color(self.device_context.get(), Font::WHITE_COLOR as u32);
    }
    pub fn release(&self) {
        self.bits.borrow_mut().clear();
        self.format.set(BitmapInfo::default());
        gdi::select_object(self.device_context.get(), self.previous_bitmap.get());
        gdi::delete_object(self.bitmap_handle.get());
        gdi::delete_dc(self.device_context.get());
    }
    pub fn bits(&self) -> Vec<u16> {
        let bits = self.bits.borrow();
        if bits.is_empty() {
            panic!("There is no text bitmap.");
        }
        bits.clone()
    }
    pub fn set_bits(&self, value: Vec<u16>) {
        *self.bits.borrow_mut() = value;
    }
}

pub struct FontTextureTile {
    pub this: Weak<Self>,
    pub handle: RefCell<PipelineTexture>,
    pub width: Cell<u32>,
    pub height: Cell<u32>,
    pub text_height: Cell<u32>,
    pub text_x: Cell<u32>,
    pub text_y: Cell<u32>,
    pub used_width: Cell<u32>,
    pub used_height: Cell<u32>,
    pub next_in_row: RefCell<Option<Rc<FontTextureTile>>>,
    pub first_of_next_row: RefCell<Option<Rc<FontTextureTile>>>,
}

impl FontTextureTile {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            handle: RefCell::new(PipelineTexture::none()),
            width: Cell::new(0),
            height: Cell::new(0),
            text_height: Cell::new(0),
            text_x: Cell::new(0),
            text_y: Cell::new(0),
            used_width: Cell::new(0),
            used_height: Cell::new(0),
            next_in_row: RefCell::new(None),
            first_of_next_row: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn total_width(&self) -> u32 {
        let mut total = self.width.get();
        let mut tile = self.next_in_row.borrow().clone();
        while let Some(current) = tile {
            total = total.wrapping_add(current.width.get());
            tile = current.next_in_row.borrow().clone();
        }

        total
    }
    pub fn total_height(&self) -> u32 {
        let mut total = self.height.get();
        let mut tile = self.first_of_next_row.borrow().clone();
        while let Some(current) = tile {
            total = total.wrapping_add(current.height.get());
            tile = current.first_of_next_row.borrow().clone();
        }

        total
    }
}

#[derive(Default)]
pub struct FontTilePool {
    pub this: Weak<Self>,
    pub free: RefCell<Vec<Rc<FontTextureTile>>>,
}

impl FontTilePool {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            free: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get(&self, width: u32, height: u32) -> Option<Rc<FontTextureTile>> {
        let found = {
            let free = self.free.borrow();
            free.iter().position(|candidate| {
                candidate.width.get() >= width && candidate.height.get() >= height
            })
        };
        if let Some(free_index) = found {
            return Some(self.free.borrow_mut().remove(free_index));
        }

        let tile = FontTextureTile::new();
        tile.width.set(Font::next_power_of_two(width));
        tile.height.set(Font::next_power_of_two(height));
        let handle = RenderHost::pipeline().borrow_mut().create_texture(
            tile.width.get() as i32,
            tile.height.get() as i32,
            PixelFormat::A1R5G5B5,
            1,
        );
        *tile.handle.borrow_mut() = handle.clone();
        if handle == PipelineTexture::none() {
            Log::warning("TilePool: failed to create texture");
            return None;
        }

        Some(tile)
    }
    pub fn release(&self, grid: Option<&Rc<FontTextureTile>>) {
        let mut row = grid.cloned();
        while let Some(current_row) = row {
            let mut tile = Some(current_row.clone());
            row = current_row.first_of_next_row.borrow().clone();
            while let Some(freed) = tile {
                tile = freed.next_in_row.borrow().clone();
                *freed.first_of_next_row.borrow_mut() = None;
                *freed.next_in_row.borrow_mut() = None;
                self.free.borrow_mut().push(freed);
            }
        }
    }
    pub fn clear(&self) {
        let free = self.free.borrow().clone();
        for tile in &free {
            if RenderHost::started() {
                let handle = tile.handle.borrow().clone();
                handle.dispose();
            }
        }

        self.free.borrow_mut().clear();
    }
}

#[derive(Default)]
pub struct FontScopedSelectObject {
    pub this: Weak<Self>,
    pub device_context: isize,
    pub previous: isize,
}

impl FontScopedSelectObject {
    pub fn new(device_context: isize, object: isize) -> Rc<Self> {
        let previous = gdi::select_object(device_context, object);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            device_context,
            previous,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        gdi::select_object(self.device_context, self.previous);
    }
    pub fn dispose(&self) {
        self.delete();
    }
}

pub struct FontRenderedString {
    pub this: Weak<Self>,
    pub base: FontStringBase,
    pub text: Rc<WString>,
    pub font: RefCell<Option<Rc<dyn IFont>>>,
    pub reference_count: Cell<i32>,
    pub textures: RefCell<Option<Rc<FontTextureTile>>>,
    pub size: Cell<TextSize>,
    pub size_generation: Cell<i32>,
    pub shadow_color: Cell<Rgba>,
    pub shadow: Cell<bool>,
}

impl FontRenderedString {
    pub fn new() -> Rc<Self> {
        let string = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: FontStringBase::new(),
            text: WString::new(),
            font: RefCell::new(None),
            reference_count: Cell::new(1),
            textures: RefCell::new(None),
            size: Cell::new(TextSize::new()),
            size_generation: Cell::new(0),
            shadow_color: Cell::new(Rgba::new()),
            shadow: Cell::new(false),
        });
        string.set_shadow_color(Font::shadow_color());
        string
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.release_textures();
        self.text.destroy();
    }
    pub fn release_textures(&self) {
        let textures = self.textures.borrow_mut().take();
        if let Some(textures) = textures {
            Font::tile_pool().release(Some(&textures));
        }
    }
    pub fn get_textures(&self, exact: bool) -> Option<Rc<FontTextureTile>> {
        if self.size_generation.get() != Font::generation() {
            self.release_textures();
        }

        if self.textures.borrow().is_none() {
            self.render(exact);
        }

        self.textures.borrow().clone()
    }
    pub fn textures_hold(&self, grid: TextSize, height: u32) -> bool {
        let Some(textures) = self.textures.borrow().clone() else {
            return false;
        };

        if textures.total_width() < grid.width || textures.total_height() < grid.height {
            self.release_textures();
        } else if textures.text_height.get() == height {
            return true;
        }

        false
    }
    fn raster_size(&self) -> TextSize {
        if self.size_generation.get() != Font::generation() {
            self.size_generation.set(Font::generation());
            let font = self.font.borrow().clone();
            if let Some(font) = font {
                let value = self.text.value.borrow().clone();
                let measured = font.get_raster_size(value.as_deref(), -1);
                let size = self.size.get();
                if measured.width != size.width || measured.height != size.height {
                    self.release_textures();
                    self.size.set(measured);
                }
            }
        }

        self.size.get()
    }
    fn raster_scale(&self) -> f32 {
        self.font
            .borrow()
            .as_ref()
            .map_or(1.0, |font| font.get_raster_scale())
    }
    pub fn render(&self, exact: bool) {
        let Some(font) = self.font.borrow().clone() else {
            return;
        };

        let bitmap = Font::bitmap();
        let mut grid = self.raster_size();
        let size = grid;
        if !exact {
            grid.width = Font::next_power_of_two(size.width);
            grid.height = Font::next_power_of_two(size.height);
            if grid.width > bitmap.width.get() || grid.height > bitmap.height.get() {
                return;
            }
        }

        if self.textures_hold(grid, size.height) {
            return;
        }

        let bitmap_width = bitmap.width.get();
        let bitmap_height = bitmap.height.get();
        if self.textures.borrow().is_none() {
            let pool = Font::tile_pool();
            let mut first: Option<Rc<FontTextureTile>> = None;
            let mut row_start: Option<Rc<FontTextureTile>> = None;
            let mut height_left = grid.height as i32;
            while height_left > 0 {
                let tile_height = if (height_left as u32) < bitmap_height {
                    height_left as u32
                } else {
                    bitmap_height
                };
                let mut previous: Option<Rc<FontTextureTile>> = None;
                let mut width_left = grid.width as i32;
                while width_left > 0 {
                    let Some(tile) = pool.get(
                        if (width_left as u32) < bitmap_width {
                            width_left as u32
                        } else {
                            bitmap_width
                        },
                        tile_height,
                    ) else {
                        pool.release(first.as_ref());
                        return;
                    };
                    match previous.as_ref() {
                        None => {
                            match row_start.as_ref() {
                                None => first = Some(tile.clone()),
                                Some(row_start) => {
                                    *row_start.first_of_next_row.borrow_mut() = Some(tile.clone())
                                }
                            }

                            row_start = Some(tile.clone());
                        }
                        Some(previous) => *previous.next_in_row.borrow_mut() = Some(tile.clone()),
                    }

                    tile.text_x.set(grid.width.wrapping_sub(width_left as u32));
                    tile.text_y
                        .set(grid.height.wrapping_sub(height_left as u32));
                    previous = Some(tile);
                    width_left -= bitmap_width as i32;
                }
                height_left -= bitmap_height as i32;
            }

            let Some(first) = first else {
                return;
            };

            *self.textures.borrow_mut() = Some(first);
        }

        let mut succeeded = true;
        let mut row = self.textures.borrow().clone();
        let select =
            FontScopedSelectObject::new(bitmap.device_context.get(), font.get_font_handle());
        let text = self
            .text
            .value
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("There is no String where one is needed."));
        let text_length = self.text.length() as i32;
        let mut height_left = size.height as i32;
        while height_left > 0 {
            let tile_height = if (height_left as u32) < bitmap_height {
                height_left as u32
            } else {
                bitmap_height
            };
            let mut tile = row.clone();
            let mut width_left = size.width as i32;
            while width_left > 0 {
                let tile_width = if (width_left as u32) < bitmap_width {
                    width_left as u32
                } else {
                    bitmap_width
                };
                let held = Required::require(tile.as_ref());
                held.used_width.set(tile_width);
                held.used_height.set(tile_height);

                let rect = Rect {
                    left: 0,
                    top: 0,
                    right: tile_width as i32,
                    bottom: tile_height as i32,
                };
                if !gdi::ext_text_out_rect(
                    bitmap.device_context.get(),
                    -(held.text_x.get() as i32),
                    -(held.text_y.get() as i32),
                    TextOutOptions::Opaque,
                    &rect,
                    &text,
                    text_length,
                ) {
                    Log::warning("RenderedString: ExtTextOutW failed.");
                    succeeded = false;
                } else if succeeded {
                    gdi::select_object(bitmap.device_context.get(), bitmap.previous_bitmap.get());
                    let mut format = bitmap.format.get();
                    {
                        let mut bits = bitmap.bits.borrow_mut();
                        if bits.is_empty() {
                            panic!("There is no text bitmap.");
                        }
                        gdi::get_dib_bits(
                            bitmap.device_context.get(),
                            bitmap.bitmap_handle.get(),
                            0,
                            tile_height,
                            bytemuck::cast_slice_mut(&mut bits[..]),
                            &mut format,
                        );
                    }
                    bitmap.format.set(format);
                    gdi::select_object(bitmap.device_context.get(), bitmap.bitmap_handle.get());

                    let source = bitmap.bits.borrow();
                    let mut pixels = vec![0u16; (tile_width * tile_height) as usize];
                    for pixel in 0..pixels.len() {
                        let value = source[pixel / tile_width as usize * bitmap_width as usize
                            + pixel % tile_width as usize];
                        pixels[pixel] = value | if value != 0 { 1 << 15 } else { 0 };
                    }
                    let area = PixelRectangle {
                        right: tile_width as i32,
                        bottom: tile_height as i32,
                        ..Default::default()
                    };
                    if !held.handle.borrow().upload(
                        area,
                        bytemuck::cast_slice(&pixels),
                        tile_width as i32 * 2,
                    ) {
                        Log::warning("RenderedString: Could not lock texture.");
                        succeeded = false;
                    }
                }

                tile = held.next_in_row.borrow().clone();
                width_left -= bitmap_width as i32;
            }

            row = Required::require(row.as_ref())
                .first_of_next_row
                .borrow()
                .clone();
            height_left -= bitmap_height as i32;
        }

        if succeeded {
            let textures = self.textures.borrow().clone();
            if let Some(textures) = textures {
                textures.text_height.set(size.height);
            }
        }
        select.dispose();
    }
}

impl FontString for FontRenderedString {
    fn font_string_base(&self) -> &FontStringBase {
        &self.base
    }
    fn font_string_rc(&self) -> Rc<dyn FontString> {
        self.rc()
    }
    fn add_ref(&self) {
        self.reference_count.set(self.reference_count.get() + 1);
    }
    fn release(&self) {
        let result = self.reference_count.get() - 1;
        self.reference_count.set(result);
        if result <= 0 {
            self.delete();
        }
    }
    fn set_font(&self, font: Option<Rc<dyn IFont>>) {
        if !same_font(self.font.borrow().as_ref(), font.as_ref()) {
            self.release_textures();
            self.size_generation.set(0);
            *self.font.borrow_mut() = font;
        }
    }
    fn get_font(&self) -> Option<Rc<dyn IFont>> {
        self.font.borrow().clone()
    }
    fn get_text(&self) -> Option<String> {
        self.text.value.borrow().clone()
    }
    fn set_text(&self, text: Option<&str>) {
        if self.text.not_equal(text) {
            self.release_textures();
            self.text.assign(text, !0u32);
            self.size_generation.set(0);
        }
    }
    fn get_size(&self) -> TextSize {
        let size = self.raster_size();
        let scale = self.raster_scale();
        TextSize::new_width_height(
            (size.width as f32 * scale).round() as u32,
            (size.height as f32 * scale).round() as u32,
        )
    }
    fn set_shadow_color(&self, color: Rgba) {
        self.shadow_color.set(color);
        self.set_shadow(true);
    }
    fn set_shadow(&self, shadow: bool) {
        self.shadow.set(shadow);
    }
    fn draw(&self, position: &[f32], left_cutoff: f32, right_cutoff: f32) {
        if !ClientConfig::is_option_on(ConfigOption::Text) {
            return;
        }

        if self
            .text
            .value
            .borrow()
            .as_ref()
            .is_none_or(|value| value.is_empty())
        {
            return;
        }

        let offset = ((if DisplayManager::layout_width() > 800 {
            1
        } else {
            0
        }) + 1) as f32;
        let mut origin = [position[0].floor(), position[1].floor()];
        let text_size = self.get_size();
        let pane = DisplayManager::window_pane();
        let mut clip_left = pane.left;
        let mut clip_right = pane.right;
        let cut_left = FloatConversion::double_to_int(f64::from(left_cutoff).floor());
        let cut_right = FloatConversion::double_to_int(f64::from(right_cutoff).floor());
        if cut_right > 0 || cut_left > 0 {
            clip_right = FloatConversion::float_to_int(
                origin[0] - cut_left as f32 + text_size.width as f32 - cut_right as f32,
            );
            if clip_right < pane.left {
                clip_right = pane.left;
            }

            if clip_right > pane.right {
                clip_right = pane.right;
            }

            if cut_left > 0 {
                clip_left = FloatConversion::float_to_int(origin[0]);
                origin[0] -= cut_left as f32;
                if clip_left < pane.left {
                    clip_left = pane.left;
                }
            }
        }

        QuadCache::set_group(Font::quad_group());
        let scale = self.raster_scale();
        let mut row = self.get_textures(true);
        while let Some(current_row) = row {
            let mut tile = Some(current_row.clone());
            while let Some(current) = tile {
                tile = current.next_in_row.borrow().clone();
                let tile_x = current.text_x.get() as f32 * scale + origin[0] - 0.5;
                let tile_y = current.text_y.get() as f32 * scale + origin[1] - 0.5;
                let mut uv = QuadRect {
                    x0: 0.0,
                    y0: 0.0,
                    x1: current.used_width.get() as f32 / current.width.get() as f32,
                    y1: current.used_height.get() as f32 / current.height.get() as f32,
                };
                let image = QuadImage::new();
                *image.texture.borrow_mut() = current.handle.borrow().clone();
                let batch = QuadCache::get_batch(&image, QuadBlend::Alpha, false);
                let mut quad = QuadRect {
                    x0: tile_x,
                    y0: tile_y,
                    x1: current.used_width.get() as f32 * scale + tile_x,
                    y1: current.used_height.get() as f32 * scale + tile_y,
                };
                let mut shadow_quad = QuadRect {
                    x0: quad.x0 + offset,
                    y0: quad.y0 + offset,
                    x1: quad.x1 + offset,
                    y1: quad.y1 + offset,
                };
                let size_x = quad.x1 - quad.x0 + 1.0;
                if !QuadCache::clip(
                    &mut quad.x0,
                    &mut quad.x1,
                    &mut uv.x0,
                    &mut uv.x1,
                    clip_left as f32,
                    clip_right as f32,
                    size_x,
                ) {
                    continue;
                }

                let size_y = quad.y1 - quad.y0 + 1.0;
                if !QuadCache::clip(
                    &mut quad.y0,
                    &mut quad.y1,
                    &mut uv.y0,
                    &mut uv.y1,
                    pane.top as f32,
                    pane.bottom as f32,
                    size_y,
                ) {
                    return;
                }

                if self.shadow.get() {
                    let mut shadow_uv = QuadRect {
                        x0: 0.0,
                        y0: 0.0,
                        x1: current.used_width.get() as f32 / current.width.get() as f32,
                        y1: current.used_height.get() as f32 / current.height.get() as f32,
                    };
                    let shadow_size_x = shadow_quad.x1 - shadow_quad.x0 + 1.0;
                    if QuadCache::clip(
                        &mut shadow_quad.x0,
                        &mut shadow_quad.x1,
                        &mut shadow_uv.x0,
                        &mut shadow_uv.x1,
                        clip_left as f32,
                        clip_right as f32,
                        shadow_size_x,
                    ) && {
                        let shadow_size_y = shadow_quad.y1 - shadow_quad.y0 + 1.0;
                        QuadCache::clip(
                            &mut shadow_quad.y0,
                            &mut shadow_quad.y1,
                            &mut shadow_uv.y0,
                            &mut shadow_uv.y1,
                            pane.top as f32,
                            pane.bottom as f32,
                            shadow_size_y,
                        )
                    } {
                        batch.add_quad_rect_uv_color(
                            shadow_quad,
                            shadow_uv,
                            Font::quad_color(self.shadow_color.get()),
                        );
                    }
                }

                batch.add_quad_rect_uv_color(quad, uv, Font::quad_color(Font::text_color()));
            }
            row = current_row.first_of_next_row.borrow().clone();
        }
    }
}

pub struct FontNumberGlyphs {
    pub this: Weak<Self>,
    pub string: RefCell<Option<Rc<FontRenderedString>>>,
    pub widths_generation: Cell<i32>,
    pub widths: RefCell<Vec<i32>>,
    pub uv: RefCell<Vec<QuadRect>>,
    pub owner_font: Rc<dyn IFont>,
    pub reference_count: Cell<i32>,
}

impl FontNumberGlyphs {
    pub fn new(font: Rc<dyn IFont>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            string: RefCell::new(None),
            widths_generation: Cell::new(0),
            widths: RefCell::new(vec![0; Font::NUMBER_CHAR_COUNT as usize + 1]),
            uv: RefCell::new(vec![QuadRect::default(); Font::NUMBER_CHAR_COUNT as usize]),
            owner_font: font,
            reference_count: Cell::new(1),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.reset();
    }
    pub fn release(&self) -> i32 {
        let result = self.reference_count.get() - 1;
        self.reference_count.set(result);
        if result <= 0 {
            self.delete();
        }

        result
    }
    pub fn get_width(&self, index: i32) -> i32 {
        self.update();
        self.widths.borrow()[index as usize]
    }
    pub fn get_uv(&self, index: i32) -> QuadRect {
        self.update();
        self.uv.borrow()[index as usize]
    }
    pub fn reset(&self) {
        let string = self.string.borrow_mut().take();
        if let Some(string) = string {
            string.release();
        }

        self.widths_generation.set(0);
    }
    pub fn get_string(&self) -> Option<Rc<FontRenderedString>> {
        if self.string.borrow().is_none() {
            let string = FontRenderedString::new();
            *self.string.borrow_mut() = Some(string.clone());
            string.set_font(Some(self.owner_font.clone()));
            let number_text = Font::number_text();
            let value = number_text.value.borrow().clone();
            string
                .text
                .assign(value.as_deref(), number_text.capacity.get());
            if string.get_textures(false).is_none() {
                string.release();
                *self.string.borrow_mut() = None;
            }
        }

        self.string.borrow().clone()
    }
    pub fn update(&self) {
        if self.widths_generation.get() == Font::generation() {
            return;
        }

        let Some(rendered) = self.get_string() else {
            return;
        };

        self.widths_generation.set(Font::generation());
        let Some(texture) = rendered.get_textures(false) else {
            return;
        };

        let mut widths = self.widths.borrow_mut();
        self.owner_font.get_widths(
            Font::NUMBER_CHARS,
            rendered.text.capacity.get() as i32,
            &mut widths,
        );
        let bottom = texture.used_height.get() as f32 / texture.height.get() as f32;
        let mut left = 0.0f32;
        let mut uv = self.uv.borrow_mut();
        for char_index in 0..Font::NUMBER_CHAR_COUNT as usize {
            let pixel_x = self
                .owner_font
                .get_raster_size(Some(Font::NUMBER_CHARS), char_index as i32 + 1)
                .width;
            let right = pixel_x as f32 / texture.width.get() as f32;
            uv[char_index].x0 = left;
            uv[char_index].y0 = 0.0;
            uv[char_index].x1 = right;
            uv[char_index].y1 = bottom;
            left = right;
        }
    }
}

#[derive(Default)]
pub struct FontGlyphNumberString {
    pub this: Weak<Self>,
    pub base: FontNumberStringBase,
    pub glyph_indices: RefCell<Vec<u8>>,
    pub font: RefCell<Option<Rc<dyn IFont>>>,
    pub reference_count: Cell<i32>,
    pub shadow_color: Cell<Rgba>,
    pub shadow: Cell<bool>,
    pub size_generation: Cell<i32>,
    pub size: Cell<TextSize>,
    pub glyphs: RefCell<Option<Rc<FontNumberGlyphs>>>,
}

impl FontGlyphNumberString {
    fn print_numbers_ready() -> bool {
        FONT_GLYPH_NUMBER_STRING_PRINT_NUMBERS_READY.with(Cell::get)
    }
    fn set_print_numbers_ready(value: bool) {
        FONT_GLYPH_NUMBER_STRING_PRINT_NUMBERS_READY.with(|cell| cell.set(value));
    }
    fn with_print_number_index<R>(f: impl FnOnce(&RefCell<Vec<i8>>) -> R) -> R {
        FONT_GLYPH_NUMBER_STRING_PRINT_NUMBER_INDEX.with(f)
    }
    pub fn new() -> Rc<Self> {
        let string = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: FontNumberStringBase::new(),
            glyph_indices: RefCell::new(Vec::new()),
            font: RefCell::new(None),
            reference_count: Cell::new(1),
            shadow_color: Cell::new(Rgba::new()),
            shadow: Cell::new(false),
            size_generation: Cell::new(0),
            size: Cell::new(TextSize::new()),
            glyphs: RefCell::new(None),
        });
        string.set_shadow_color(Font::shadow_color());
        string
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        let glyphs = self.glyphs.borrow().clone();
        if let Some(glyphs) = glyphs {
            self.release_glyphs(&glyphs);
        }
    }
    fn release_glyphs(&self, glyphs: &Rc<FontNumberGlyphs>) {
        let font = glyphs.owner_font.clone();
        let found = Font::with_number_glyphs(|entries| {
            entries
                .borrow()
                .iter()
                .any(|(key, _)| same_font(Some(key), Some(&font)))
        });
        let count = glyphs.release();
        *self.glyphs.borrow_mut() = None;
        if found && count <= 0 {
            Font::with_number_glyphs(|entries| {
                let mut entries = entries.borrow_mut();
                if let Some(index) = entries
                    .iter()
                    .position(|(key, _)| same_font(Some(key), Some(&font)))
                {
                    entries.remove(index);
                }
            });
        }
    }
}

impl FontString for FontGlyphNumberString {
    fn font_string_base(&self) -> &FontStringBase {
        &self.base.base
    }
    fn font_string_rc(&self) -> Rc<dyn FontString> {
        self.rc()
    }
    fn add_ref(&self) {
        self.reference_count.set(self.reference_count.get() + 1);
    }
    fn release(&self) {
        let result = self.reference_count.get() - 1;
        self.reference_count.set(result);
        if result <= 0 {
            self.delete();
        }
    }
    fn set_font(&self, font: Option<Rc<dyn IFont>>) {
        if !same_font(self.font.borrow().as_ref(), font.as_ref()) {
            *self.font.borrow_mut() = font;
            let glyphs = self.glyphs.borrow().clone();
            if let Some(glyphs) = glyphs {
                self.release_glyphs(&glyphs);
            }

            self.size_generation.set(0);
        }
    }
    fn get_font(&self) -> Option<Rc<dyn IFont>> {
        self.font.borrow().clone()
    }
    fn get_text(&self) -> Option<String> {
        Some(String::new())
    }
    fn set_text(&self, text: Option<&str>) {
        let _ = text;
    }
    fn get_size(&self) -> TextSize {
        if self.size_generation.get() != Font::generation() {
            self.size_generation.set(Font::generation());
            let mut size = TextSize::new();
            size.width = 0;
            size.height = 0;
            if self.glyphs.borrow().is_none() {
                let font = self.font.borrow().clone();
                let glyphs = Font::get_number_glyphs(font.as_ref());
                *self.glyphs.borrow_mut() = glyphs;
            }

            let glyphs = self.glyphs.borrow().clone();
            if let Some(entry) = glyphs
                && let Some(rendered) = entry.get_string()
            {
                size.height = rendered.get_size().height;
                let indices = self.glyph_indices.borrow().clone();
                for char_index in indices {
                    size.width = size
                        .width
                        .wrapping_add(entry.get_width(i32::from(char_index)) as u32);
                }
            }
            self.size.set(size);
        }

        self.size.get()
    }
    fn set_shadow_color(&self, color: Rgba) {
        self.shadow_color.set(color);
        self.set_shadow(true);
    }
    fn set_shadow(&self, shadow: bool) {
        self.shadow.set(shadow);
    }
    fn draw(&self, position: &[f32], left_cutoff: f32, right_cutoff: f32) {
        let _ = (left_cutoff, right_cutoff);
        if self.glyph_indices.borrow().is_empty() {
            return;
        }

        if self.glyphs.borrow().is_none() {
            let font = self.font.borrow().clone();
            let glyphs = Font::get_number_glyphs(font.as_ref());
            *self.glyphs.borrow_mut() = glyphs;
        }

        let Some(entry) = self.glyphs.borrow().clone() else {
            return;
        };

        let Some(rendered) = entry.get_string() else {
            return;
        };

        let Some(texture) = rendered.get_textures(false) else {
            return;
        };

        QuadCache::set_group(Font::quad_group());
        let pane = DisplayManager::window_pane();
        let offset = ((if DisplayManager::layout_width() > 800 {
            1
        } else {
            0
        }) + 1) as f32;
        let start_x = (f64::from(position[0]).floor() - 0.5) as f32;
        let start_y = (f64::from(position[1]).floor() - 0.5) as f32;
        let image = QuadImage::new();
        *image.texture.borrow_mut() = texture.handle.borrow().clone();
        let batch = QuadCache::get_batch(&image, QuadBlend::Alpha, true);
        entry.update();
        let text_size = self.get_size();

        let first_uv = entry.uv.borrow()[0];
        let mut quad = QuadRect {
            x0: start_x,
            y0: start_y,
            x1: text_size.width as f32 + start_x + offset,
            y1: text_size.height as f32 + start_y + offset,
        };
        let mut uv = QuadRect {
            x0: 0.0,
            y0: first_uv.y0,
            x1: 1.0,
            y1: first_uv.y1,
        };
        let size_y = quad.y1 - quad.y0 + 1.0;
        if !QuadCache::clip(
            &mut quad.y0,
            &mut quad.y1,
            &mut uv.y0,
            &mut uv.y1,
            pane.top as f32,
            pane.bottom as f32,
            size_y,
        ) {
            return;
        }

        let size_x = quad.x1 - quad.x0 + 1.0;
        if !QuadCache::clip(
            &mut quad.x0,
            &mut quad.x1,
            &mut uv.x0,
            &mut uv.x1,
            pane.left as f32,
            pane.right as f32,
            size_x,
        ) {
            return;
        }

        let mut pen_x = start_x;
        let indices = self.glyph_indices.borrow().clone();
        for index in indices {
            let char_width = entry.get_width(i32::from(index)) as f32;
            let char_uv = entry.get_uv(i32::from(index));
            let char_left = pen_x;
            pen_x += char_width;
            if char_left < quad.x0 {
                continue;
            }

            if pen_x >= quad.x1 {
                return;
            }

            if self.shadow.get() {
                let mut shadow_quad = QuadRect {
                    x0: char_left + offset,
                    y0: quad.y0 + offset,
                    x1: pen_x + offset,
                    y1: quad.y1,
                };
                let mut shadow_uv = QuadRect {
                    x0: char_uv.x0,
                    y0: uv.y0,
                    x1: char_uv.x1,
                    y1: uv.y1,
                };
                let shadow_size = shadow_quad.x1 - shadow_quad.x0 + 1.0;
                if QuadCache::clip(
                    &mut shadow_quad.x0,
                    &mut shadow_quad.x1,
                    &mut shadow_uv.x0,
                    &mut shadow_uv.x1,
                    pane.left as f32,
                    pane.right as f32,
                    shadow_size,
                ) {
                    batch.add_quad_rect_uv_color(
                        shadow_quad,
                        shadow_uv,
                        Font::quad_color(self.shadow_color.get()),
                    );
                }
            }

            let char_quad = QuadRect {
                x0: char_left,
                y0: quad.y0,
                x1: pen_x,
                y1: quad.y1 - offset,
            };
            let clipped_uv = QuadRect {
                x0: char_uv.x0,
                y0: uv.y0,
                x1: char_uv.x1,
                y1: uv.y1,
            };
            if char_quad.y1 >= quad.y0 {
                batch.add_quad_rect_uv_color(
                    char_quad,
                    clipped_uv,
                    Font::quad_color(Font::text_color()),
                );
            }
        }
    }
}

impl FontNumberString for FontGlyphNumberString {
    fn font_number_string_base(&self) -> &FontNumberStringBase {
        &self.base
    }
    fn font_number_string_rc(&self) -> Rc<dyn FontNumberString> {
        self.rc()
    }
    fn print(&self, text: &str) {
        self.glyph_indices.borrow_mut().clear();

        if !FontGlyphNumberString::print_numbers_ready() {
            FontGlyphNumberString::set_print_numbers_ready(true);
            FontGlyphNumberString::with_print_number_index(|index| {
                let mut index = index.borrow_mut();
                for (char_index, character) in Font::NUMBER_CHARS.encode_utf16().enumerate() {
                    index[character as usize] = char_index as i8;
                }
            });
        }

        let indices: Vec<u8> = FontGlyphNumberString::with_print_number_index(|index| {
            let index = index.borrow();
            text.encode_utf16()
                .map(|character| index[usize::from(character as u8)] as u8)
                .collect()
        });
        self.glyph_indices.borrow_mut().extend(indices);

        self.size_generation.set(0);
    }
}

#[derive(Default)]
pub struct FontDescription {
    pub this: Weak<Self>,
    pub face: RefCell<Option<String>>,
    pub fixed_height: Cell<f32>,
    pub bold: bool,
    pub italic: bool,
    pub underline: bool,
}

impl FontDescription {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            face: RefCell::new(Default::default()),
            fixed_height: Cell::new(Default::default()),
            bold: Default::default(),
            italic: Default::default(),
            underline: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct FontGdiFont {
    pub this: Weak<Self>,
    pub nickname: RefCell<String>,
    pub name: RefCell<String>,
    pub face: RefCell<String>,
    pub fixed_height: Cell<f32>,
    pub pixel_height: Cell<i32>,
    pub device_context: Cell<isize>,
    pub logfont: Cell<Logfont>,
    pub font_handle: Cell<isize>,
    pub font_handle_height: Cell<i32>,
    pub metrics: Cell<TextMetric>,
    pub font_handle_generation: Cell<i32>,
    pub height_offsets_by_screen_width: RefCell<IndexMap<i32, i32>>,
    pub raster_scale: Cell<f32>,
}

impl FontGdiFont {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: RefCell::new("".to_string()),
            name: RefCell::new("".to_string()),
            face: RefCell::new("".to_string()),
            fixed_height: Cell::new(Default::default()),
            pixel_height: Cell::new(Default::default()),
            device_context: Cell::new(Default::default()),
            logfont: Cell::new(Default::default()),
            font_handle: Cell::new(Default::default()),
            font_handle_height: Cell::new(Default::default()),
            metrics: Cell::new(Default::default()),
            font_handle_generation: Cell::new(Default::default()),
            height_offsets_by_screen_width: RefCell::new(Default::default()),
            raster_scale: Cell::new(1.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.release();
    }
    pub fn release(&self) {
        self.font_handle.set(0);
        self.device_context.set(0);
        self.font_handle_generation.set(0);
    }
    pub fn set_nickname(&self, nickname: Option<&str>) {
        if self.name.borrow().is_empty() {
            *self.name.borrow_mut() = nickname.unwrap_or("").to_string();
        }

        *self.nickname.borrow_mut() = nickname.unwrap_or("").to_string();
    }
    pub fn char_width(&self, character: u32, width: &mut i32) {
        *width = 0;
        gdi::get_char_width(self.device_context.get(), character, width);
    }
    pub fn get_ratio(&self, pixel_height: i32, screen_width: i32) -> f32 {
        const SAMPLE: &str = "In the beginning the Earth was without form and void.";
        self.make_font(pixel_height);
        let size = self.raster_size(Some(SAMPLE), -1);
        size.width as f32 / screen_width as f32
    }
    pub fn validate(&self) {
        if self.font_handle_generation.get() != Font::generation() {
            self.font_handle_generation.set(Font::generation());
            self.raster_scale.set(1.0);
            let pixels = self.get_fixed_height() * DisplayManager::layout_height() as f32;
            let offset = self.get_offset();
            let mut height =
                FloatConversion::double_to_int((f64::from(offset as f32 + pixels) + 0.5).floor());
            self.make_font(height);
            let wanted = height;
            let limit = Font::BITMAP_SIZE as i32;
            loop {
                let size = self.raster_size(Some(Font::NUMBER_CHARS), -1);
                let largest = size.width.max(size.height) as i32;
                if largest <= limit || height <= 1 {
                    break;
                }
                height = (height * limit / largest).min(height - 1);
                self.make_font(height);
            }
            if height < wanted {
                self.raster_scale.set(wanted as f32 / height as f32);
            }
        }
    }
    fn raster_height(&self) -> i32 {
        self.validate();
        if self.font_handle.get() != 0 {
            return self.metrics.get().tm_height;
        }

        self.get_pixel_height()
    }
    fn raster_size(&self, text: Option<&str>, length: i32) -> TextSize {
        self.validate();
        let Some(text) = text else {
            return TextSize::new_width_height(0, 0);
        };
        if length == 0 {
            return TextSize::new_width_height(0, 0);
        }

        let context = self.device_context.get();
        let previous_object = gdi::select_object(context, self.font_handle.get());
        let mut length = length;
        if length == -1 {
            length = utf16_length(text) as i32;
        }

        let mut size = Size::default();
        let mut result = TextSize::new_width_height(0, 0);
        if gdi::get_text_extent_point32(self.device_context.get(), text, length, &mut size) {
            result = TextSize::new_width_height(size.cx as u32, size.cy as u32);
        }

        gdi::select_object(context, previous_object);
        result
    }
    fn scaled(&self, value: i32) -> i32 {
        (value as f32 * self.raster_scale.get()).round() as i32
    }
    pub fn init(&self, description: &Rc<FontDescription>) -> bool {
        self.release();

        let face = description.face.borrow().clone().unwrap_or_default();
        *self.face.borrow_mut() = face.clone();

        self.logfont.set(Logfont::antialiased(
            &face,
            0,
            description.bold,
            description.italic,
            description.underline,
        ));

        if self.device_context.get() == 0 {
            self.device_context.set(gdi::create_compatible_dc(0));
        }

        self.fixed_height.set(description.fixed_height.get());
        self.validate();
        self.pixel_height.set(self.metrics.get().tm_height);
        *self.name.borrow_mut() = format!(
            "{},{}",
            description.face.borrow().as_deref().unwrap_or(""),
            self.pixel_height.get()
        );
        true
    }
    pub fn make_font(&self, pixel_height: i32) {
        if self.font_handle.get() != 0 {
            if self.font_handle_height.get() == pixel_height
                || pixel_height == self.metrics.get().tm_height
            {
                return;
            }

            gdi::delete_object(self.font_handle.get());
            self.font_handle.set(0);
        }

        let mut logfont = self.logfont.get();
        logfont.lf_height = pixel_height;
        self.logfont.set(logfont);
        self.font_handle.set(gdi::create_font_indirect(&logfont));
        if self.font_handle.get() == 0 {
            Log::error(&format!(
                "failed to create font {} height={pixel_height}",
                self.nickname.borrow()
            ));
            return;
        }

        self.font_handle_height.set(pixel_height);
        gdi::select_object(self.device_context.get(), self.font_handle.get());
        let mut metrics = TextMetric::default();
        gdi::get_text_metrics(self.device_context.get(), &mut metrics);
        self.metrics.set(metrics);
        self.font_handle_generation.set(Font::generation());
    }
    pub fn find_offset(
        &self,
        fixed_height: f32,
        screen_width: i32,
        screen_height: i32,
        target_ratio: f32,
    ) -> i32 {
        let mut offset = 0i32;
        let pixels = FloatConversion::double_to_int(
            (f64::from(screen_height as f32 * fixed_height) + 0.5).floor(),
        );
        let mut ratio = self.get_ratio(pixels, screen_width);
        let step = if ratio > target_ratio { -1 } else { 1 };
        while f64::from(ratio - target_ratio).abs() > 0.001
            && (self.raster_height() as u32) <= (pixels + offset) as u32
        {
            ratio = self.get_ratio(pixels + step + offset, screen_width);
            if step > 0 {
                if ratio > target_ratio {
                    break;
                }

                offset += step;
                continue;
            }

            offset += step;
            if ratio <= target_ratio {
                break;
            }

            if pixels + offset <= 4 {
                break;
            }
        }

        offset
    }
    pub fn get_offset(&self) -> i32 {
        if self.fixed_height.get() == 0.0 {
            return 0;
        }

        let known = self
            .height_offsets_by_screen_width
            .borrow()
            .get(&DisplayManager::layout_width())
            .copied();
        if let Some(known) = known {
            return known;
        }

        let had_font = self.font_handle.get() != 0;
        let previous_height = self.font_handle_height.get();
        let pixels = FloatConversion::double_to_int(
            (f64::from(self.fixed_height.get() * 600.0) + 0.5).floor(),
        );
        let target = self.get_ratio(pixels, 800);
        let offset = self.find_offset(
            self.fixed_height.get(),
            DisplayManager::layout_width(),
            DisplayManager::layout_height(),
            target,
        );
        self.height_offsets_by_screen_width
            .borrow_mut()
            .insert(DisplayManager::layout_width(), offset);
        if had_font {
            self.make_font(previous_height);
        }

        offset
    }
}

impl IFont for FontGdiFont {
    fn get_nickname(&self) -> String {
        self.nickname.borrow().clone()
    }
    fn get_fixed_height(&self) -> f32 {
        self.fixed_height.get()
    }
    fn get_font_handle(&self) -> isize {
        self.validate();
        self.font_handle.get()
    }
    fn get_char_width(&self, character: u16) -> f32 {
        self.validate();
        let context = self.device_context.get();
        let previous_object = gdi::select_object(context, self.font_handle.get());
        let mut width = 0i32;
        self.char_width(u32::from(character), &mut width);
        gdi::select_object(context, previous_object);
        width as f32 * self.raster_scale.get()
    }
    fn get_height(&self) -> i32 {
        self.scaled(self.raster_height())
    }
    fn get_pixel_height(&self) -> i32 {
        self.pixel_height.get()
    }
    fn get_size(&self, text: Option<&str>, length: i32) -> TextSize {
        let size = self.raster_size(text, length);
        TextSize::new_width_height(
            self.scaled(size.width as i32) as u32,
            self.scaled(size.height as i32) as u32,
        )
    }
    fn get_raster_size(&self, text: Option<&str>, length: i32) -> TextSize {
        self.raster_size(text, length)
    }
    fn get_raster_scale(&self) -> f32 {
        self.validate();
        self.raster_scale.get()
    }
    fn count_fit(&self, width: u32, text: &str, length: i32) -> i32 {
        self.validate();
        let mut count = 0i32;
        let mut used = 0u32;
        let units: Vec<u16> = text.encode_utf16().collect();
        let chars = if length == -1 {
            units.len() as u32
        } else {
            length as u32
        };
        let context = self.device_context.get();
        let previous_object = gdi::select_object(context, self.font_handle.get());
        let mut char_index = 0u32;
        while char_index < chars && used < width {
            let mut char_width = 0i32;
            self.char_width(
                u32::from(units.get(char_index as usize).copied().unwrap_or(0)),
                &mut char_width,
            );
            let char_width = self.scaled(char_width);
            if used.wrapping_add(char_width as u32) > width {
                break;
            }

            count += 1;
            used = used.wrapping_add(char_width as u32);
            char_index += 1;
        }

        gdi::select_object(context, previous_object);
        count
    }
    fn get_widths(&self, text: &str, length: i32, widths: &mut [i32]) {
        self.validate();
        let context = self.device_context.get();
        let previous_object = gdi::select_object(context, self.font_handle.get());
        let units: Vec<u16> = text.encode_utf16().collect();
        let mut length = length;
        if length == -1 {
            length = units.len() as i32;
        }

        for (char_index, slot) in widths[..length as usize].iter_mut().enumerate() {
            let mut width = 0i32;
            self.char_width(
                u32::from(units.get(char_index).copied().unwrap_or(0)),
                &mut width,
            );
            *slot = self.scaled(width);
        }

        gdi::select_object(context, previous_object);
    }
}

pub(crate) fn same_font(left: Option<&Rc<dyn IFont>>, right: Option<&Rc<dyn IFont>>) -> bool {
    match (left, right) {
        (None, None) => true,
        (Some(left), Some(right)) => std::ptr::addr_eq(Rc::as_ptr(left), Rc::as_ptr(right)),
        _ => false,
    }
}
