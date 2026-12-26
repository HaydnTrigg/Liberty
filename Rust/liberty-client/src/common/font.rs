use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::DisplayManager;
use crate::common::IFont;
use crate::common::OpenGl;
use crate::common::QuadCache;
use crate::common::QuadGroup;
use crate::common::Rgba;
use crate::common::TextMesh;
use crate::common::TextSize;
use crate::common::WString;
use crate::common::clear_text_atlas;
use crate::common::text_color;
use crate::common::w_string::utf16_length;
use crate::interface::WindowManager;
use glam::{Vec2, Vec3};
use indexmap::IndexMap;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_graphics::CompareFunction;
use liberty_graphics::ScopedState;
use liberty_graphics::TextBlend;
use liberty_graphics::TextureFilter;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use liberty_platform::fonts;
use liberty_platform::fonts::FontMetrics;
use liberty_platform::fonts::FontStyle;
use liberty_platform::interop::Rect;
use liberty_rendering::interop::RenderHost;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static FONT_SHADOW_COLOR: Cell<Rgba> = Cell::new(Rgba::new_u8_u8_u8_u8(8, 8, 8, 255));
    static FONT_GENERATION: Cell<i32> = const { Cell::new(1) };
    static FONT_TEXT_COLOR: Cell<Rgba> = Cell::new(Rgba::new());
    static FONT_QUAD_GROUP: Cell<QuadGroup> = Cell::new(QuadGroup::new_name("font"));
    static FONT_NUMBER_TEXT: Rc<WString> = Font::initial_number_text();
    static FONT_FONTS: RefCell<Vec<Rc<TrueTypeFont>>> = RefCell::new(Default::default());
    static FONT_TEXT: RefCell<TextMesh> = RefCell::new(TextMesh::default());
    static FONT_GLYPH_NUMBER_STRING_PRINT_NUMBERS_READY: Cell<bool> = Cell::new(Default::default());
    static FONT_GLYPH_NUMBER_STRING_PRINT_NUMBER_INDEX: RefCell<Vec<i8>> = RefCell::new(vec![0; 256]);
}

pub struct Font;

impl Font {
    pub const NUMBER_CHARS: &str = "-.0123456789MK%/";
    pub const NUMBER_CHAR_COUNT: i32 = 17;
    pub fn shadow_color() -> Rgba {
        FONT_SHADOW_COLOR.with(Cell::get)
    }
    pub fn set_shadow_color(value: Rgba) {
        FONT_SHADOW_COLOR.with(|cell| cell.set(value));
    }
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
    fn initial_number_text() -> Rc<WString> {
        WString::new_text(Some("-.0123456789MK%/"))
    }
    pub fn number_text() -> Rc<WString> {
        FONT_NUMBER_TEXT.with(Clone::clone)
    }
    pub fn with_fonts<R>(f: impl FnOnce(&RefCell<Vec<Rc<TrueTypeFont>>>) -> R) -> R {
        FONT_FONTS.with(f)
    }
    fn with_text<R>(f: impl FnOnce(&mut TextMesh) -> R) -> R {
        FONT_TEXT.with(|text| f(&mut text.borrow_mut()))
    }
    pub fn create_string() -> Rc<dyn FontString> {
        FontRenderedString::new()
    }
    pub fn size_to_screen(width: f32, height: f32, distance: f32) -> Vec2 {
        let mut depth = distance.abs();
        if depth < 0.001 {
            depth = 1.0;
        }

        let camera = WindowManager::camera();
        let base = camera.engine_camera_base();
        let scale = base.near_clip.get() / depth;
        let size =
            base.pixels_per_unit.get() / base.near_clip.get() * scale * Vec2::new(width, height);
        Vec2::new(size.x, -size.y)
    }
    pub fn to_screen(point: Vec3) -> Vec2 {
        let mut screen = Vec2::ZERO;
        let mut depth = 0.0f32;
        if !WindowManager::camera().point_to_screen(&mut screen.x, &mut screen.y, &mut depth, point)
        {
            screen = Vec2::ZERO;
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

            let new_font = TrueTypeFont::new();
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
        let fonts = Font::with_fonts(|fonts| fonts.borrow().clone());
        for font in &fonts {
            font.delete();
        }

        Font::with_fonts(|fonts| fonts.borrow_mut().clear());
        Font::with_text(TextMesh::clear);
        clear_text_atlas();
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
        Font::with_text(|text| {
            text.draw(TextBlend::Tile);
            text.clear();
        });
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

        Font::with_text(TextMesh::clear);
        clear_text_atlas();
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
    fn shadow_offset() -> i32 {
        if DisplayManager::layout_width() > 800 {
            2
        } else {
            1
        }
    }
    fn quad_color(color: Rgba) -> epaint::Color32 {
        text_color(color.r, color.g, color.b, Font::text_color().a)
    }
    fn draw_text(font: &fonts::Font, x: i32, y: i32, units: &[u16], color: Rgba, clip: Rect) {
        Font::with_text(|text| text.text(font, x, y, units, Font::quad_color(color), clip));
    }
}

fn intersect(left: Rect, right: Rect) -> Rect {
    Rect {
        left: left.left.max(right.left),
        top: left.top.max(right.top),
        right: left.right.min(right.right),
        bottom: left.bottom.min(right.bottom),
    }
}

fn cell(x: i32, y: i32, size: TextSize) -> Rect {
    Rect {
        left: x,
        top: y,
        right: x + size.width as i32,
        bottom: y + size.height as i32,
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

pub struct FontRenderedString {
    pub this: Weak<Self>,
    pub base: FontStringBase,
    pub text: Rc<WString>,
    pub font: RefCell<Option<Rc<dyn IFont>>>,
    pub reference_count: Cell<i32>,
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
        self.text.destroy();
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
            self.text.assign(text, !0u32);
            self.size_generation.set(0);
        }
    }
    fn get_size(&self) -> TextSize {
        if self.size_generation.get() != Font::generation() {
            self.size_generation.set(Font::generation());
            let font = self.font.borrow().clone();
            if let Some(font) = font {
                let value = self.text.value.borrow().clone();
                self.size.set(font.get_size(value.as_deref(), -1));
            }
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
        if !ClientConfig::is_option_on(ConfigOption::Text) {
            return;
        }

        let Some(units) = self
            .text
            .value
            .borrow()
            .as_ref()
            .filter(|value| !value.is_empty())
            .map(|value| value.encode_utf16().collect::<Vec<u16>>())
        else {
            return;
        };

        let offset = Font::shadow_offset();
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
        let Some(font) = self
            .font
            .borrow()
            .as_ref()
            .and_then(|font| font.get_raster_font())
        else {
            return;
        };
        let clip = Rect {
            left: clip_left,
            top: pane.top,
            right: clip_right,
            bottom: pane.bottom,
        };
        let (x, y) = (origin[0] as i32, origin[1] as i32);
        if self.shadow.get() {
            let (x, y) = (x + offset, y + offset);
            let tile = intersect(clip, cell(x, y, text_size));
            Font::draw_text(&font, x, y, &units, self.shadow_color.get(), tile);
        }
        let tile = intersect(clip, cell(x, y, text_size));
        Font::draw_text(&font, x, y, &units, Font::text_color(), tile);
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
        });
        string.set_shadow_color(Font::shadow_color());
        string
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn unit(index: u8) -> u16 {
        Font::NUMBER_CHARS
            .encode_utf16()
            .nth(usize::from(index))
            .unwrap_or(0)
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
    }
    fn set_font(&self, font: Option<Rc<dyn IFont>>) {
        if !same_font(self.font.borrow().as_ref(), font.as_ref()) {
            *self.font.borrow_mut() = font;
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
            let font = self.font.borrow().clone();
            if let Some(font) = font {
                size.height = font.get_size(Some(Font::NUMBER_CHARS), -1).height;
                let indices = self.glyph_indices.borrow().clone();
                for char_index in indices {
                    size.width = size
                        .width
                        .wrapping_add(font.get_char_width(Self::unit(char_index)) as u32);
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

        let Some(font) = self.font.borrow().clone() else {
            return;
        };
        let Some(raster) = font.get_raster_font() else {
            return;
        };

        QuadCache::set_group(Font::quad_group());
        let pane = DisplayManager::window_pane();
        let offset = Font::shadow_offset();
        let start_x = (f64::from(position[0]).floor() - 0.5) as f32;
        let y = f64::from(position[1]).floor() as i32;
        let text_size = self.get_size();
        let clip = Rect {
            left: pane.left,
            top: pane.top,
            right: pane.right,
            bottom: pane.bottom,
        };
        let left = start_x.max(pane.left as f32);
        let right = (text_size.width as f32 + start_x + offset as f32).min(pane.right as f32);

        let mut pen_x = start_x;
        let indices = self.glyph_indices.borrow().clone();
        for index in indices {
            let unit = Self::unit(index);
            let char_width = font.get_char_width(unit);
            let char_left = pen_x;
            pen_x += char_width;
            if char_left < left {
                continue;
            }

            if pen_x >= right {
                return;
            }

            let x = (char_left + 0.5) as i32;
            let width = TextSize::new_width_height(char_width as u32, text_size.height);
            if self.shadow.get() {
                let (x, y) = (x + offset, y + offset);
                let tile = intersect(clip, cell(x, y, width));
                Font::draw_text(&raster, x, y, &[unit], self.shadow_color.get(), tile);
            }

            let tile = intersect(clip, cell(x, y, width));
            Font::draw_text(&raster, x, y, &[unit], Font::text_color(), tile);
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
pub struct TrueTypeFont {
    pub this: Weak<Self>,
    pub nickname: RefCell<String>,
    pub name: RefCell<String>,
    pub face: RefCell<String>,
    pub fixed_height: Cell<f32>,
    pub pixel_height: Cell<i32>,
    pub style: RefCell<FontStyle>,
    pub font: RefCell<Option<Rc<fonts::Font>>>,
    pub font_height: Cell<i32>,
    pub metrics: Cell<FontMetrics>,
    pub font_generation: Cell<i32>,
    pub height_offsets_by_screen_width: RefCell<IndexMap<i32, i32>>,
}

impl TrueTypeFont {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..Self::default()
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
        *self.font.borrow_mut() = None;
        self.font_generation.set(0);
    }
    pub fn set_nickname(&self, nickname: Option<&str>) {
        if self.name.borrow().is_empty() {
            *self.name.borrow_mut() = nickname.unwrap_or("").to_string();
        }

        *self.nickname.borrow_mut() = nickname.unwrap_or("").to_string();
    }
    fn char_width(&self, character: u32) -> i32 {
        self.font
            .borrow()
            .as_ref()
            .map_or(0, |font| font.advance(character as u16))
    }
    pub fn get_ratio(&self, pixel_height: i32, screen_width: i32) -> f32 {
        const SAMPLE: &str = "In the beginning the Earth was without form and void.";
        self.make_font(pixel_height);
        let size = self.raster_size(Some(SAMPLE), -1);
        size.width as f32 / screen_width as f32
    }
    pub fn validate(&self) {
        if self.font_generation.get() != Font::generation() {
            self.font_generation.set(Font::generation());
            let pixels = self.get_fixed_height() * DisplayManager::layout_height() as f32;
            let offset = self.get_offset();
            let height =
                FloatConversion::double_to_int((f64::from(offset as f32 + pixels) + 0.5).floor());
            self.make_font(height);
        }
    }
    fn raster_height(&self) -> i32 {
        self.validate();
        if self.font.borrow().is_some() {
            return self.metrics.get().height;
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

        let mut length = length;
        if length == -1 {
            length = utf16_length(text) as i32;
        }

        self.font
            .borrow()
            .as_ref()
            .map_or(TextSize::new_width_height(0, 0), |font| {
                TextSize::new_width_height(
                    font.extent(&fonts::utf16_prefix(text, length)) as u32,
                    font.metrics().height as u32,
                )
            })
    }
    pub fn init(&self, description: &Rc<FontDescription>) -> bool {
        self.release();

        let face = description.face.borrow().clone().unwrap_or_default();
        *self.face.borrow_mut() = face.clone();

        *self.style.borrow_mut() = FontStyle {
            face,
            height: 0,
            bold: description.bold,
            italic: description.italic,
            underline: description.underline,
        };

        self.fixed_height.set(description.fixed_height.get());
        self.validate();
        self.pixel_height.set(self.metrics.get().height);
        *self.name.borrow_mut() = format!(
            "{},{}",
            description.face.borrow().as_deref().unwrap_or(""),
            self.pixel_height.get()
        );
        true
    }
    pub fn make_font(&self, pixel_height: i32) {
        if self.font.borrow().is_some()
            && (self.font_height.get() == pixel_height || pixel_height == self.metrics.get().height)
        {
            return;
        }

        let style = FontStyle {
            height: pixel_height,
            ..self.style.borrow().clone()
        };
        let font = fonts::Font::get(&style);
        *self.style.borrow_mut() = style;
        self.font_height.set(pixel_height);
        self.metrics.set(font.metrics());
        *self.font.borrow_mut() = Some(font);
        self.font_generation.set(Font::generation());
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

        let had_font = self.font.borrow().is_some();
        let previous_height = self.font_height.get();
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

impl IFont for TrueTypeFont {
    fn get_nickname(&self) -> String {
        self.nickname.borrow().clone()
    }
    fn get_fixed_height(&self) -> f32 {
        self.fixed_height.get()
    }
    fn get_raster_font(&self) -> Option<Rc<fonts::Font>> {
        self.validate();
        self.font.borrow().clone()
    }
    fn get_char_width(&self, character: u16) -> f32 {
        self.validate();
        self.char_width(u32::from(character)) as f32
    }
    fn get_height(&self) -> i32 {
        self.raster_height()
    }
    fn get_pixel_height(&self) -> i32 {
        self.pixel_height.get()
    }
    fn get_size(&self, text: Option<&str>, length: i32) -> TextSize {
        self.raster_size(text, length)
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
        let mut char_index = 0u32;
        while char_index < chars && used < width {
            let char_width = self.char_width(u32::from(
                units.get(char_index as usize).copied().unwrap_or(0),
            ));
            if used.wrapping_add(char_width as u32) > width {
                break;
            }

            count += 1;
            used = used.wrapping_add(char_width as u32);
            char_index += 1;
        }

        count
    }
    fn get_widths(&self, text: &str, length: i32, widths: &mut [i32]) {
        self.validate();
        let units: Vec<u16> = text.encode_utf16().collect();
        let mut length = length;
        if length == -1 {
            length = units.len() as i32;
        }

        for (char_index, slot) in widths[..length as usize].iter_mut().enumerate() {
            *slot = self.char_width(u32::from(units.get(char_index).copied().unwrap_or(0)));
        }
    }
}

pub(crate) fn same_font(left: Option<&Rc<dyn IFont>>, right: Option<&Rc<dyn IFont>>) -> bool {
    match (left, right) {
        (None, None) => true,
        (Some(left), Some(right)) => std::ptr::addr_eq(Rc::as_ptr(left), Rc::as_ptr(right)),
        _ => false,
    }
}
