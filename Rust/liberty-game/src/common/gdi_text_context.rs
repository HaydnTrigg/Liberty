use crate::common::RichTextLayout;
use crate::common::TextRenderContext;
use crate::common::TextRenderContextBase;
use crate::common::TextRenderContextFontDescription;
use crate::common::TextRenderContextImage;
use crate::common::TextRenderContextImageBase;
use crate::common::VisualSize;
use crate::common::rdl_node::utf16_length;
use liberty_files::file_systems::FileSystem;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::interop::Rect;
use liberty_platform::interop::gdi;
use liberty_platform::interop::gdi::BackgroundMode;
use liberty_platform::interop::gdi::DibSection;
use liberty_platform::interop::gdi::Logfont;
use liberty_platform::interop::gdi::RasterOperation;
use liberty_platform::interop::gdi::Size;
use liberty_platform::interop::gdi::TextAlign;
use liberty_platform::interop::gdi::TextMetric;
use liberty_platform::interop::gdi::TextOutOptions;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static GDI_TEXT_CONTEXT_DROP_SHADOW_X: Cell<i32> = const { Cell::new(2) };
    static GDI_TEXT_CONTEXT_DROP_SHADOW_Y: Cell<i32> = const { Cell::new(2) };
    static GDI_TEXT_CONTEXT_FONTS: RefCell<Vec<Rc<GdiTextContextGdiFont>>> = RefCell::new((0..256).map(|_| GdiTextContextGdiFont::new()).collect());
    static GDI_TEXT_CONTEXT_FONT_STYLES: RefCell<Vec<Rc<TextRenderContextFontDescription>>> = RefCell::new(GdiTextContext::initial_font_styles());
    static GDI_TEXT_CONTEXT_BITMAP_IMAGE_IMAGE_ROOT: RefCell<String> = RefCell::new("".to_string());
}

pub struct GdiTextContext {
    pub this: Weak<Self>,
    pub base: TextRenderContextBase,
    device_context: Cell<isize>,
    clip: Cell<Rect>,
}

impl GdiTextContext {
    const FONT_STYLE_COUNT: i32 = 8;
    const DROP_SHADOW_COLOR: i32 = 657930;
    const REGION_ERROR: i32 = 0;
    fn drop_shadow_x() -> i32 {
        GDI_TEXT_CONTEXT_DROP_SHADOW_X.with(Cell::get)
    }
    fn set_drop_shadow_x(value: i32) {
        GDI_TEXT_CONTEXT_DROP_SHADOW_X.with(|cell| cell.set(value));
    }
    fn drop_shadow_y() -> i32 {
        GDI_TEXT_CONTEXT_DROP_SHADOW_Y.with(Cell::get)
    }
    fn set_drop_shadow_y(value: i32) {
        GDI_TEXT_CONTEXT_DROP_SHADOW_Y.with(|cell| cell.set(value));
    }
    fn with_fonts<R>(f: impl FnOnce(&RefCell<Vec<Rc<GdiTextContextGdiFont>>>) -> R) -> R {
        GDI_TEXT_CONTEXT_FONTS.with(f)
    }
    pub fn with_font_styles<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<TextRenderContextFontDescription>>>) -> R,
    ) -> R {
        GDI_TEXT_CONTEXT_FONT_STYLES.with(f)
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
    fn font(index: i32) -> Rc<GdiTextContextGdiFont> {
        GdiTextContext::with_fonts(|fonts| fonts.borrow()[index as usize].clone())
    }
    fn current_font(&self) -> Rc<GdiTextContextGdiFont> {
        GdiTextContext::font(self.base.current_attributes.flags() as i32)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TextRenderContextBase::new(),
            device_context: Cell::new(0),
            clip: Cell::new(Rect::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn bind_to_dc(&self, new_dc: isize) {
        self.device_context.set(new_dc);
    }
    pub fn set_font(index: i32, description: &Rc<TextRenderContextFontDescription>, scale: f32) {
        for style_index in 0..GdiTextContext::FONT_STYLE_COUNT {
            let font = GdiTextContext::font(index * GdiTextContext::FONT_STYLE_COUNT + style_index);
            let style = GdiTextContext::with_font_styles(|styles| {
                TextRenderContextFontDescription::duplicate(&styles.borrow()[style_index as usize])
            });
            *style.name.borrow_mut() = description.name.borrow().clone();
            style.height.set(description.height.get());
            font.set(&style);
            if font.font.get() != 0 {
                gdi::delete_object(font.font.get());
                font.font.set(0);
            }
            let mut logfont = font.logfont.get();
            logfont.lf_height = FloatConversion::float_to_int(font.height.get() as f32 * scale);
            font.logfont.set(logfont);
            font.font.set(gdi::create_font_indirect(&logfont));
            if font.font.get() != 0 {
                let measure = gdi::create_compatible_dc(0);
                let old = gdi::select_object(measure, font.font.get());
                let mut metrics = TextMetric::default();
                gdi::get_text_metrics(measure, &mut metrics);
                font.metrics.set(metrics);
                gdi::select_object(measure, old);
                gdi::delete_dc(measure);
            } else {
                Log::notice("Failed to create font.");
            }
        }
    }
    pub fn release_font(index: i32) {
        for style_index in 0..GdiTextContext::FONT_STYLE_COUNT {
            let font = GdiTextContext::font(index * GdiTextContext::FONT_STYLE_COUNT + style_index);
            if font.font.get() != 0 {
                gdi::delete_object(font.font.get());
                font.font.set(0);
            }
        }
    }
    pub fn set_image_root(path: String) {
        GdiTextContextBitmapImage::with_image_root(|root| {
            let mut root = root.borrow_mut();
            *root = path;
            if root.is_empty() || !root.ends_with('\\') {
                root.push('\\');
            }
        });
    }
    pub fn set_drop_shadow_offset(x: i32, y: i32) {
        GdiTextContext::set_drop_shadow_x(x);
        GdiTextContext::set_drop_shadow_y(y);
    }
}

impl TextRenderContext for GdiTextContext {
    fn text_render_context_base(&self) -> &TextRenderContextBase {
        &self.base
    }
    fn text_render_context_rc(&self) -> Rc<dyn TextRenderContext> {
        self.rc()
    }
    fn get_cell_height(&self) -> i32 {
        self.current_font().metrics.get().tm_height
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
        let font = self.current_font();
        let selected = GdiTextContextSelectedFont::new(self.device_context.get(), font.font.get());
        let mut extent = Size::default();
        if gdi::get_text_extent_point32(self.device_context.get(), text, length, &mut extent) {
            size.height.set(extent.cy);
            size.width.set(extent.cx);
        } else {
            size.width.set(0);
            size.height.set(0);
        }
        size.ascent.set(font.metrics.get().tm_ascent);
        size.descent.set(font.metrics.get().tm_descent);
        selected.delete();
    }
    fn get_font_metrics(&self, ascent: &mut i32, descent: &mut i32) {
        let font = self.current_font();
        *ascent = font.metrics.get().tm_ascent;
        *descent = font.metrics.get().tm_descent;
    }
    fn get_text_fit(&self, text: Option<&str>, width: i32, fit: &mut i32, length: i32) {
        let text = match text {
            Some(text) if length != 0 => text,
            _ => {
                *fit = 0;
                return;
            }
        };
        let selected = GdiTextContextSelectedFont::new(
            self.device_context.get(),
            self.current_font().font.get(),
        );
        let mut length = length;
        if length == -1 {
            length = utf16_length(text);
        }
        if !gdi::get_text_extent_ex_point(self.device_context.get(), text, length, width, fit) {
            *fit = 0;
        }
        selected.delete();
    }
    fn execute_text(&self, text: Option<&str>, render: bool, length: i32) {
        let Some(text) = text else {
            return;
        };
        let device_context = self.device_context.get();
        let selected =
            GdiTextContextSelectedFont::new(device_context, self.current_font().font.get());
        let mut length = length;
        if length == -1 {
            length = utf16_length(text);
        }
        let x = self.base.position_x.get() + self.base.origin_x.get();
        let y = self.base.position_y.get() + self.base.origin_y.get();
        if render {
            gdi::set_text_align(device_context, TextAlign::TopLeft);
            gdi::set_bk_color(device_context, 0);
            gdi::set_bk_mode(device_context, BackgroundMode::Transparent);
            gdi::set_text_color(device_context, GdiTextContext::DROP_SHADOW_COLOR as u32);
            gdi::ext_text_out(
                device_context,
                x + GdiTextContext::drop_shadow_x(),
                y + GdiTextContext::drop_shadow_y(),
                TextOutOptions::Opaque,
                text,
                length,
            );
            gdi::set_text_color(device_context, self.base.current_attributes.color());
            gdi::ext_text_out(device_context, x, y, TextOutOptions::Opaque, text, length);
        }
        let mut extent = Size::default();
        gdi::get_text_extent_point32(device_context, text, length, &mut extent);
        self.base
            .position_x
            .set(self.base.position_x.get() + extent.cx);
        selected.delete();
    }
    fn execute_image(&self, image: &Rc<dyn TextRenderContextImage>, render: bool) {
        let base = image.text_render_context_image_base();
        let width = base.width.get();
        let height = base.height.get();
        if render {
            let bitmap = (image.clone() as Rc<dyn Any>)
                .downcast::<GdiTextContextBitmapImage>()
                .unwrap_or_else(|_| {
                    panic!("Unable to cast the image to GdiTextContext.BitmapImage.")
                });
            gdi::stretch_blt(
                self.device_context.get(),
                self.base.origin_x.get() + self.base.position_x.get(),
                self.base.origin_y.get() + self.base.position_y.get(),
                FloatConversion::float_to_int(RichTextLayout::image_scale() * width),
                FloatConversion::float_to_int(RichTextLayout::image_scale() * height),
                bitmap.device_context.get(),
                0,
                0,
                FloatConversion::float_to_int(width),
                FloatConversion::float_to_int(height),
                RasterOperation::SourceCopy,
            );
        }
        self.base.position_x.set(FloatConversion::float_to_int(
            self.base.position_x.get() as f32 + RichTextLayout::image_scale() * width,
        ));
    }
    fn set_clip_rectangle(&self, rectangle: Rect) {
        let device_context = self.device_context.get();
        if device_context != 0 {
            if rectangle.bottom != rectangle.top && rectangle.left != rectangle.right {
                let mut box_rectangle = rectangle;
                box_rectangle.left += self.base.origin_x.get();
                box_rectangle.right += self.base.origin_x.get();
                box_rectangle.top += self.base.origin_y.get();
                box_rectangle.bottom += self.base.origin_y.get();
                let region = gdi::create_rect_rgn_indirect(&box_rectangle);
                if region != 0 {
                    if gdi::select_clip_rgn(device_context, region) == GdiTextContext::REGION_ERROR
                    {
                        Log::notice("Failed to select clipping region into DC");
                    }
                    gdi::delete_object(region);
                }
            } else {
                gdi::select_clip_rgn(device_context, 0);
            }
        }
        self.clip.set(rectangle);
    }
    fn get_clip_rectangle(&self, rectangle: &mut Rect) {
        let device_context = self.device_context.get();
        if device_context != 0 {
            let region = gdi::create_rect_rgn(0, 0, 10, 10);
            let result = gdi::get_clip_rgn(device_context, region);
            if result == 0 {
                self.clip.set(Rect::default());
            } else if result != -1 {
                let mut box_rectangle = Rect::default();
                gdi::get_rgn_box(region, &mut box_rectangle);
                box_rectangle.left += -self.base.origin_x.get();
                box_rectangle.right += -self.base.origin_x.get();
                box_rectangle.top += -self.base.origin_y.get();
                box_rectangle.bottom += -self.base.origin_y.get();
                self.clip.set(box_rectangle);
            }
            gdi::delete_object(region);
        }
        *rectangle = self.clip.get();
    }
    fn create_image(&self, file_name: Option<&str>) -> Option<Rc<dyn TextRenderContextImage>> {
        Some(GdiTextContextBitmapImage::new(file_name))
    }
    fn destroy_image(&self, image: Option<&Rc<dyn TextRenderContextImage>>) {
        if let Some(image) = image {
            image.delete();
        }
    }
    fn destruct(&self) {}
}

#[derive(Default)]
pub struct GdiTextContextBitmapImage {
    pub this: Weak<Self>,
    pub base: TextRenderContextImageBase,
    pub device_context: Cell<isize>,
    pub bitmap: Cell<isize>,
    pub replaced_object: Cell<isize>,
}

impl GdiTextContextBitmapImage {
    pub fn with_image_root<R>(f: impl FnOnce(&RefCell<String>) -> R) -> R {
        GDI_TEXT_CONTEXT_BITMAP_IMAGE_IMAGE_ROOT.with(f)
    }
    pub fn new(name: Option<&str>) -> Rc<Self> {
        let image = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TextRenderContextImageBase::new(),
            device_context: Cell::new(0),
            bitmap: Cell::new(0),
            replaced_object: Cell::new(0),
        });
        image.base.width.set(0.0);
        image.base.height.set(0.0);
        let Some(name) = name else {
            return image;
        };
        let mut file = name.to_string();
        let units: Vec<u16> = name.encode_utf16().collect();
        if !name.starts_with("\\\\") && !(units.len() > 1 && units[1] == b':' as u16) {
            let path =
                GdiTextContextBitmapImage::with_image_root(|root| root.borrow().clone()) + name;
            file = path;
        }
        image.bitmap.set(
            FileSystem::read_all_bytes(&file).map_or(0, |bytes| gdi::load_bitmap_memory(&bytes)),
        );
        if image.bitmap.get() == 0 {
            Log::notice(&format!("Failed to load image from \"{file}\""));
            return image;
        }
        let screen = gdi::get_dc(0);
        image.device_context.set(gdi::create_compatible_dc(screen));
        if image.device_context.get() != 0 {
            let mut section = DibSection::default();
            gdi::get_object(image.bitmap.get(), &mut section);
            image.base.width.set(section.ds_bm.bm_width as f32);
            image.base.height.set(section.ds_bm.bm_height as f32);
            image.replaced_object.set(gdi::select_object(
                image.device_context.get(),
                image.bitmap.get(),
            ));
        }
        gdi::release_dc(0, screen);
        image
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TextRenderContextImage for GdiTextContextBitmapImage {
    fn text_render_context_image_base(&self) -> &TextRenderContextImageBase {
        &self.base
    }
    fn text_render_context_image_rc(&self) -> Rc<dyn TextRenderContextImage> {
        self.rc()
    }
    fn destruct(&self) {
        if self.device_context.get() != 0 {
            gdi::select_object(self.device_context.get(), self.replaced_object.get());
            gdi::delete_dc(self.device_context.get());
            self.device_context.set(0);
            self.replaced_object.set(0);
        }
        if self.bitmap.get() != 0 {
            gdi::delete_object(self.bitmap.get());
            self.bitmap.set(0);
        }
        crate::common::text_render_context_image_destruct(self);
    }
}

#[derive(Default)]
pub struct GdiTextContextGdiFont {
    pub this: Weak<Self>,
    pub logfont: Cell<Logfont>,
    pub height: Cell<i32>,
    pub font: Cell<isize>,
    pub metrics: Cell<TextMetric>,
}

impl GdiTextContextGdiFont {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            logfont: Cell::new(Default::default()),
            height: Cell::new(Default::default()),
            font: Cell::new(Default::default()),
            metrics: Cell::new(Default::default()),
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
        self.logfont.set(Logfont::antialiased(
            &name,
            self.height.get(),
            description.bold.get(),
            description.italic.get(),
            description.underline.get(),
        ));
    }
}

#[derive(Default)]
pub struct GdiTextContextSelectedFont {
    pub this: Weak<Self>,
    device_context: isize,
    old: isize,
}

impl GdiTextContextSelectedFont {
    pub fn new(device_context: isize, font: isize) -> Rc<Self> {
        let old = gdi::select_object(device_context, font);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            device_context,
            old,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        gdi::select_object(self.device_context, self.old);
    }
    pub fn delete(&self) {
        self.destruct()
    }
}
