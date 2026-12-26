use crate::common::RichTextLayout;
use crate::common::TextRenderContext;
use crate::common::TextRenderContextBase;
use crate::common::TextRenderContextFontDescription;
use crate::common::TextRenderContextImage;
use crate::common::TextRenderContextImageBase;
use crate::common::VisualSize;
use crate::common::rdl_node::utf16_length;
use liberty_files::file_systems::FileSystem;
use liberty_platform::BitmapFile;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::fonts::Font;
use liberty_platform::fonts::FontMetrics;
use liberty_platform::fonts::FontStyle;
use liberty_platform::fonts::utf16_prefix;
use liberty_platform::interop::Rect;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static RICH_TEXT_CONTEXT_DROP_SHADOW_X: Cell<i32> = const { Cell::new(2) };
    static RICH_TEXT_CONTEXT_DROP_SHADOW_Y: Cell<i32> = const { Cell::new(2) };
    static RICH_TEXT_CONTEXT_FONTS: RefCell<Vec<Rc<RichTextFont>>> = RefCell::new((0..256).map(|_| RichTextFont::new()).collect());
    static RICH_TEXT_CONTEXT_FONT_STYLES: RefCell<Vec<Rc<TextRenderContextFontDescription>>> = RefCell::new(RichTextContext::initial_font_styles());
    static RICH_TEXT_IMAGE_ROOT: RefCell<String> = RefCell::new("".to_string());
    static RICH_TEXT_IMAGE_NEXT_ID: Cell<u32> = const { Cell::new(1) };
}

pub enum RichTextItem {
    Text {
        font: Rc<Font>,
        x: i32,
        y: i32,
        color: u32,
        units: Vec<u16>,
        clip: Option<Rect>,
    },
    Image {
        image: Rc<RichTextImage>,
        area: Rect,
        clip: Option<Rect>,
    },
}

pub struct RichTextContext {
    pub this: Weak<Self>,
    pub base: TextRenderContextBase,
    bound: Cell<bool>,
    device_clip: Cell<Option<Rect>>,
    clip: Cell<Rect>,
    items: RefCell<Vec<RichTextItem>>,
}

impl RichTextContext {
    const FONT_STYLE_COUNT: i32 = 8;
    const DROP_SHADOW_COLOR: u32 = 657930;
    fn drop_shadow_x() -> i32 {
        RICH_TEXT_CONTEXT_DROP_SHADOW_X.with(Cell::get)
    }
    fn set_drop_shadow_x(value: i32) {
        RICH_TEXT_CONTEXT_DROP_SHADOW_X.with(|cell| cell.set(value));
    }
    fn drop_shadow_y() -> i32 {
        RICH_TEXT_CONTEXT_DROP_SHADOW_Y.with(Cell::get)
    }
    fn set_drop_shadow_y(value: i32) {
        RICH_TEXT_CONTEXT_DROP_SHADOW_Y.with(|cell| cell.set(value));
    }
    fn with_fonts<R>(f: impl FnOnce(&RefCell<Vec<Rc<RichTextFont>>>) -> R) -> R {
        RICH_TEXT_CONTEXT_FONTS.with(f)
    }
    pub fn with_font_styles<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<TextRenderContextFontDescription>>>) -> R,
    ) -> R {
        RICH_TEXT_CONTEXT_FONT_STYLES.with(f)
    }
    fn initial_font_styles() -> Vec<Rc<TextRenderContextFontDescription>> {
        let style = |bold: bool, italic: bool, underline: bool| {
            let description = TextRenderContextFontDescription::new();
            *description.name.borrow_mut() = Some("".to_string());
            description.height.set(0);
            description.bold.set(bold);
            description.italic.set(italic);
            description.underline.set(underline);
            description
        };
        vec![
            style(false, false, false),
            style(true, false, false),
            style(false, true, false),
            style(true, true, false),
            style(false, false, true),
            style(true, false, true),
            style(false, true, true),
            style(true, true, true),
        ]
    }
    fn font(index: i32) -> Rc<RichTextFont> {
        RichTextContext::with_fonts(|fonts| fonts.borrow()[index as usize].clone())
    }
    fn current_font(&self) -> Rc<RichTextFont> {
        RichTextContext::font(self.base.current_attributes.flags() as i32)
    }
    fn current_measure(&self) -> Option<Rc<Font>> {
        self.current_font()
            .font
            .borrow()
            .clone()
            .filter(|_| self.bound.get())
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TextRenderContextBase::new(),
            bound: Cell::new(false),
            device_clip: Cell::new(None),
            clip: Cell::new(Rect::default()),
            items: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_bound(&self, bound: bool) {
        self.bound.set(bound);
    }
    pub fn begin_items(&self) {
        self.device_clip.set(None);
        self.items.borrow_mut().clear();
    }
    pub fn take_items(&self) -> Vec<RichTextItem> {
        std::mem::take(&mut *self.items.borrow_mut())
    }
    pub fn set_font(index: i32, description: &Rc<TextRenderContextFontDescription>, scale: f32) {
        for style_index in 0..RichTextContext::FONT_STYLE_COUNT {
            let font =
                RichTextContext::font(index * RichTextContext::FONT_STYLE_COUNT + style_index);
            let style = RichTextContext::with_font_styles(|styles| {
                TextRenderContextFontDescription::duplicate(&styles.borrow()[style_index as usize])
            });
            *style.name.borrow_mut() = description.name.borrow().clone();
            style.height.set(description.height.get());
            font.set(&style);
            let made = Font::get(&FontStyle {
                height: FloatConversion::float_to_int(font.height.get() as f32 * scale),
                ..font.style.borrow().clone()
            });
            font.metrics.set(made.metrics());
            *font.font.borrow_mut() = Some(made);
        }
    }
    pub fn release_font(index: i32) {
        for style_index in 0..RichTextContext::FONT_STYLE_COUNT {
            let font =
                RichTextContext::font(index * RichTextContext::FONT_STYLE_COUNT + style_index);
            *font.font.borrow_mut() = None;
        }
    }
    pub fn set_image_root(path: String) {
        RichTextImage::with_image_root(|root| {
            let mut root = root.borrow_mut();
            *root = path;
            if root.is_empty() || !root.ends_with('\\') {
                root.push('\\');
            }
        });
    }
    pub fn set_drop_shadow_offset(x: i32, y: i32) {
        RichTextContext::set_drop_shadow_x(x);
        RichTextContext::set_drop_shadow_y(y);
    }
    fn push_text(&self, font: &Rc<Font>, x: i32, y: i32, color: u32, units: &[u16]) {
        self.items.borrow_mut().push(RichTextItem::Text {
            font: font.clone(),
            x,
            y,
            color,
            units: units.to_vec(),
            clip: self.device_clip.get(),
        });
    }
}

impl TextRenderContext for RichTextContext {
    fn text_render_context_base(&self) -> &TextRenderContextBase {
        &self.base
    }
    fn text_render_context_rc(&self) -> Rc<dyn TextRenderContext> {
        self.rc()
    }
    fn get_cell_height(&self) -> i32 {
        self.current_font().metrics.get().height
    }
    fn get_text_visual_size(&self, text: Option<&str>, size: &Rc<VisualSize>, length: i32) {
        let Some(text) = text else {
            size.ascent.set(0);
            size.descent.set(0);
            return;
        };
        let mut length = length;
        if length == -1 {
            length = utf16_length(text);
        }
        match self.current_measure() {
            Some(font) => {
                size.height.set(font.metrics().height);
                size.width.set(font.extent(&utf16_prefix(text, length)));
            }
            None => {
                size.width.set(0);
                size.height.set(0);
            }
        }
        let metrics = self.current_font().metrics.get();
        size.ascent.set(metrics.ascent);
        size.descent.set(metrics.descent);
    }
    fn get_font_metrics(&self, ascent: &mut i32, descent: &mut i32) {
        let metrics = self.current_font().metrics.get();
        *ascent = metrics.ascent;
        *descent = metrics.descent;
    }
    fn get_text_fit(&self, text: Option<&str>, width: i32, fit: &mut i32, length: i32) {
        let text = match text {
            Some(text) if length != 0 => text,
            _ => {
                *fit = 0;
                return;
            }
        };
        let mut length = length;
        if length == -1 {
            length = utf16_length(text);
        }
        *fit = self.current_measure().map_or(0, |font| {
            font.fit(&utf16_prefix(text, length), width) as i32
        });
    }
    fn execute_text(&self, text: Option<&str>, render: bool, length: i32) {
        let Some(text) = text else {
            return;
        };
        let Some(font) = self.current_measure() else {
            return;
        };
        let mut length = length;
        if length == -1 {
            length = utf16_length(text);
        }
        let units = utf16_prefix(text, length);
        let x = self.base.position_x.get() + self.base.origin_x.get();
        let y = self.base.position_y.get() + self.base.origin_y.get();
        if render {
            self.push_text(
                &font,
                x + RichTextContext::drop_shadow_x(),
                y + RichTextContext::drop_shadow_y(),
                RichTextContext::DROP_SHADOW_COLOR,
                &units,
            );
            self.push_text(&font, x, y, self.base.current_attributes.color(), &units);
        }
        self.base
            .position_x
            .set(self.base.position_x.get() + font.extent(&units));
    }
    fn execute_image(&self, image: &Rc<dyn TextRenderContextImage>, render: bool) {
        let base = image.text_render_context_image_base();
        let width = base.width.get();
        let height = base.height.get();
        if render && self.bound.get() {
            let image = (image.clone() as Rc<dyn Any>)
                .downcast::<RichTextImage>()
                .unwrap_or_else(|_| panic!("Unable to cast the image to RichTextImage."));
            let left = self.base.origin_x.get() + self.base.position_x.get();
            let top = self.base.origin_y.get() + self.base.position_y.get();
            let area = Rect {
                left,
                top,
                right: left + FloatConversion::float_to_int(RichTextLayout::image_scale() * width),
                bottom: top + FloatConversion::float_to_int(RichTextLayout::image_scale() * height),
            };
            if !image.pixels.is_empty() && area.right > area.left && area.bottom > area.top {
                self.items.borrow_mut().push(RichTextItem::Image {
                    image,
                    area,
                    clip: self.device_clip.get(),
                });
            }
        }
        self.base.position_x.set(FloatConversion::float_to_int(
            self.base.position_x.get() as f32 + RichTextLayout::image_scale() * width,
        ));
    }
    fn set_clip_rectangle(&self, rectangle: Rect) {
        if self.bound.get() {
            let origin_x = self.base.origin_x.get();
            let origin_y = self.base.origin_y.get();
            self.device_clip.set(
                (rectangle.bottom != rectangle.top && rectangle.left != rectangle.right).then(
                    || Rect {
                        left: rectangle.left.min(rectangle.right) + origin_x,
                        top: rectangle.top.min(rectangle.bottom) + origin_y,
                        right: rectangle.left.max(rectangle.right) + origin_x,
                        bottom: rectangle.top.max(rectangle.bottom) + origin_y,
                    },
                ),
            );
        }
        self.clip.set(rectangle);
    }
    fn get_clip_rectangle(&self, rectangle: &mut Rect) {
        if self.bound.get() {
            self.clip
                .set(self.device_clip.get().map_or(Rect::default(), |clip| Rect {
                    left: clip.left - self.base.origin_x.get(),
                    top: clip.top - self.base.origin_y.get(),
                    right: clip.right - self.base.origin_x.get(),
                    bottom: clip.bottom - self.base.origin_y.get(),
                }));
        }
        *rectangle = self.clip.get();
    }
    fn create_image(&self, file_name: Option<&str>) -> Option<Rc<dyn TextRenderContextImage>> {
        Some(RichTextImage::new(file_name))
    }
    fn destroy_image(&self, image: Option<&Rc<dyn TextRenderContextImage>>) {
        if let Some(image) = image {
            image.delete();
        }
    }
    fn destruct(&self) {}
}

#[derive(Default)]
pub struct RichTextImage {
    pub this: Weak<Self>,
    pub base: TextRenderContextImageBase,
    pub id: u32,
    pub pixels: Vec<u32>,
}

impl RichTextImage {
    pub fn with_image_root<R>(f: impl FnOnce(&RefCell<String>) -> R) -> R {
        RICH_TEXT_IMAGE_ROOT.with(f)
    }
    fn load(name: Option<&str>) -> Option<(i32, i32, Vec<u32>)> {
        let name = name?;
        let mut file = name.to_string();
        let units: Vec<u16> = name.encode_utf16().collect();
        if !name.starts_with("\\\\") && !(units.len() > 1 && units[1] == b':' as u16) {
            file = RichTextImage::with_image_root(|root| root.borrow().clone()) + name;
        }
        let pixels = FileSystem::read_all_bytes(&file).ok().and_then(|bytes| {
            let bitmap = BitmapFile::parse(&bytes)?;
            Some((bitmap.width, bitmap.height, bitmap.pixels()?))
        });
        if pixels.is_none() {
            Log::notice(&format!("Failed to load image from \"{file}\""));
        }
        pixels
    }
    pub fn new(name: Option<&str>) -> Rc<Self> {
        let (width, height, pixels) = Self::load(name).unwrap_or_default();
        let image = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TextRenderContextImageBase::new(),
            id: RICH_TEXT_IMAGE_NEXT_ID.with(|next| next.replace(next.get() + 1)),
            pixels,
        });
        image.base.width.set(width as f32);
        image.base.height.set(height as f32);
        image
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TextRenderContextImage for RichTextImage {
    fn text_render_context_image_base(&self) -> &TextRenderContextImageBase {
        &self.base
    }
    fn text_render_context_image_rc(&self) -> Rc<dyn TextRenderContextImage> {
        self.rc()
    }
}

#[derive(Default)]
pub struct RichTextFont {
    pub this: Weak<Self>,
    pub style: RefCell<FontStyle>,
    pub height: Cell<i32>,
    pub font: RefCell<Option<Rc<Font>>>,
    pub metrics: Cell<FontMetrics>,
}

impl RichTextFont {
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
    pub fn set(&self, description: &Rc<TextRenderContextFontDescription>) {
        self.height.set(description.height.get());
        let name = description
            .name
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The font has no face name."));
        *self.style.borrow_mut() = FontStyle {
            face: name,
            height: self.height.get(),
            bold: description.bold.get(),
            italic: description.italic.get(),
            underline: description.underline.get(),
        };
    }
}
