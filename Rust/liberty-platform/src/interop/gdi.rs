mod fonts;
mod glyphs;

use std::cell::RefCell;
use std::collections::HashMap;
use std::collections::hash_map::Entry;
use std::rc::Rc;

use crate::interop::Rect;

#[cfg(not(target_arch = "wasm32"))]
pub use fonts::set_font_folder;
pub use fonts::{FontList, FontReader, set_font_source};
use glyphs::{FULL_COVERAGE, Glyph, ScaledFace};

crate::open_enum! {
    pub struct BackgroundMode(i32) {
        Transparent = 1,
        Opaque = 2,
    }
}

crate::open_enum! {
    pub struct TextAlign(u32) {
        TopLeft = 0,
    }
}

crate::open_flags! {
    pub struct TextOutOptions(u32) {
        None = 0,
        Opaque = 0x2,
    }
}

crate::open_enum! {
    pub struct RasterOperation(u32) {
        SourceCopy = 0x00CC0020,
    }
}

crate::open_enum! {
    pub struct BitmapCompression(u32) {
        Rgb = 0,
        BitFields = 3,
    }
}

pub const BLACK_BRUSH: i32 = 4;

const SYSTEM_FONT: i32 = 13;

const DEFAULT_BITMAP: i32 = 21;

const FONT_WEIGHT_NORMAL: i32 = 400;

const FONT_WEIGHT_BOLD: i32 = 700;

const DEFAULT_CHARACTER_SET: u8 = 1;

const TRUE_TYPE_PRECISION: u8 = 4;

const ANTIALIASED_QUALITY: u8 = 4;

const DEFAULT_HEIGHT: i32 = -20;

const NULL_REGION: i32 = 1;

const SIMPLE_REGION: i32 = 2;

const FIRST_HANDLE: isize = 0x10000;

const SMOOTHING: [u8; FULL_COVERAGE + 1] = [
    0, 77, 104, 124, 140, 154, 167, 178, 189, 199, 208, 217, 225, 233, 240, 248, 255,
];

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub struct Size {
    pub cx: i32,
    pub cy: i32,
}

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub struct Logfont {
    pub lf_height: i32,
    pub lf_width: i32,
    pub lf_escapement: i32,
    pub lf_orientation: i32,
    pub lf_weight: i32,
    pub lf_italic: u8,
    pub lf_underline: u8,
    pub lf_strike_out: u8,
    pub lf_char_set: u8,
    pub lf_out_precision: u8,
    pub lf_clip_precision: u8,
    pub lf_quality: u8,
    pub lf_pitch_and_family: u8,
    face_name: [u8; 32],
}

impl Logfont {
    pub fn antialiased(face: &str, height: i32, bold: bool, italic: bool, underline: bool) -> Self {
        let mut font = Self {
            lf_height: height,
            lf_weight: if bold {
                FONT_WEIGHT_BOLD
            } else {
                FONT_WEIGHT_NORMAL
            },
            lf_char_set: DEFAULT_CHARACTER_SET,
            lf_out_precision: TRUE_TYPE_PRECISION,
            lf_quality: ANTIALIASED_QUALITY,
            lf_italic: italic as u8,
            lf_underline: underline as u8,
            ..Self::default()
        };
        font.set_lf_face_name(face);
        font
    }

    pub fn lf_face_name(&self) -> String {
        let length = self
            .face_name
            .iter()
            .position(|&byte| byte == 0)
            .unwrap_or(self.face_name.len());
        self.face_name[..length]
            .iter()
            .map(|&byte| byte as char)
            .collect()
    }

    pub fn set_lf_face_name(&mut self, value: &str) {
        self.face_name = [0; 32];
        for (index, unit) in value
            .encode_utf16()
            .enumerate()
            .take(self.face_name.len() - 1)
        {
            self.face_name[index] = unit as u8;
        }
    }
}

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub struct TextMetric {
    pub tm_height: i32,
    pub tm_ascent: i32,
    pub tm_descent: i32,
    pub tm_internal_leading: i32,
    pub tm_external_leading: i32,
    pub tm_ave_char_width: i32,
    pub tm_max_char_width: i32,
    pub tm_weight: i32,
    pub tm_overhang: i32,
    pub tm_digitized_aspect_x: i32,
    pub tm_digitized_aspect_y: i32,
    pub tm_first_char: u8,
    pub tm_last_char: u8,
    pub tm_default_char: u8,
    pub tm_break_char: u8,
    pub tm_italic: u8,
    pub tm_underlined: u8,
    pub tm_struck_out: u8,
    pub tm_pitch_and_family: u8,
    pub tm_char_set: u8,
}

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub struct Bitmap {
    pub bm_type: i32,
    pub bm_width: i32,
    pub bm_height: i32,
    pub bm_width_bytes: i32,
    pub bm_planes: u16,
    pub bm_bits_pixel: u16,
    pub bm_bits: isize,
}

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub struct BitmapInfoHeader {
    pub bi_size: u32,
    pub bi_width: i32,
    pub bi_height: i32,
    pub bi_planes: u16,
    pub bi_bit_count: u16,
    pub bi_compression: BitmapCompression,
    pub bi_size_image: u32,
    pub bi_x_pels_per_meter: i32,
    pub bi_y_pels_per_meter: i32,
    pub bi_clr_used: u32,
    pub bi_clr_important: u32,
}

impl BitmapInfoHeader {
    pub const SIZE: u32 = 40;

    pub fn to_bytes(&self) -> [u8; 40] {
        let mut bytes = [0u8; 40];
        bytes[0..4].copy_from_slice(&self.bi_size.to_le_bytes());
        bytes[4..8].copy_from_slice(&self.bi_width.to_le_bytes());
        bytes[8..12].copy_from_slice(&self.bi_height.to_le_bytes());
        bytes[12..14].copy_from_slice(&self.bi_planes.to_le_bytes());
        bytes[14..16].copy_from_slice(&self.bi_bit_count.to_le_bytes());
        bytes[16..20].copy_from_slice(&self.bi_compression.0.to_le_bytes());
        bytes[20..24].copy_from_slice(&self.bi_size_image.to_le_bytes());
        bytes[24..28].copy_from_slice(&self.bi_x_pels_per_meter.to_le_bytes());
        bytes[28..32].copy_from_slice(&self.bi_y_pels_per_meter.to_le_bytes());
        bytes[32..36].copy_from_slice(&self.bi_clr_used.to_le_bytes());
        bytes[36..40].copy_from_slice(&self.bi_clr_important.to_le_bytes());
        bytes
    }

    pub fn from_bytes(bytes: &[u8]) -> Option<Self> {
        if bytes.len() < 40 {
            return None;
        }
        let u32_at = |offset: usize| {
            u32::from_le_bytes([
                bytes[offset],
                bytes[offset + 1],
                bytes[offset + 2],
                bytes[offset + 3],
            ])
        };
        let u16_at = |offset: usize| u16::from_le_bytes([bytes[offset], bytes[offset + 1]]);
        Some(Self {
            bi_size: u32_at(0),
            bi_width: u32_at(4) as i32,
            bi_height: u32_at(8) as i32,
            bi_planes: u16_at(12),
            bi_bit_count: u16_at(14),
            bi_compression: BitmapCompression(u32_at(16)),
            bi_size_image: u32_at(20),
            bi_x_pels_per_meter: u32_at(24) as i32,
            bi_y_pels_per_meter: u32_at(28) as i32,
            bi_clr_used: u32_at(32),
            bi_clr_important: u32_at(36),
        })
    }
}

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub struct BitmapInfo {
    pub bmi_header: BitmapInfoHeader,
    pub bmi_colors: u32,
}

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub struct BitmapFileHeader {
    pub bf_type: u16,
    pub bf_size: u32,
    pub bf_reserved1: u16,
    pub bf_reserved2: u16,
    pub bf_off_bits: u32,
}

impl BitmapFileHeader {
    pub const SIZE: u32 = 14;

    pub fn to_bytes(&self) -> [u8; 14] {
        let mut bytes = [0u8; 14];
        bytes[0..2].copy_from_slice(&self.bf_type.to_le_bytes());
        bytes[2..6].copy_from_slice(&self.bf_size.to_le_bytes());
        bytes[6..8].copy_from_slice(&self.bf_reserved1.to_le_bytes());
        bytes[8..10].copy_from_slice(&self.bf_reserved2.to_le_bytes());
        bytes[10..14].copy_from_slice(&self.bf_off_bits.to_le_bytes());
        bytes
    }
}

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub struct DibSection {
    pub ds_bm: Bitmap,
    pub ds_bmih: BitmapInfoHeader,
    pub ds_bitfields: [u32; 3],
    pub dsh_section: isize,
    pub ds_offset: u32,
}

#[derive(Clone, PartialEq, Eq, Debug, Default)]
pub struct WindowCapture {
    pub width: i32,
    pub height: i32,
    pub pixels: Vec<u32>,
}

pub type WindowCaptureProvider = Box<dyn FnMut() -> Option<WindowCapture>>;

#[derive(Clone, Copy)]
struct DeviceContext {
    bitmap: isize,
    font: isize,
    brush: isize,
    text_color: u32,
    background_color: u32,
    background_mode: BackgroundMode,
    text_align: TextAlign,
    clip: Option<Rect>,
}

struct Dib {
    header: BitmapInfoHeader,
    bitfields: [u32; 3],
    bits: Option<Vec<u8>>,
}

struct BitmapObject {
    width: i32,
    height: i32,
    pixels: Vec<u32>,
    dib: Option<Dib>,
}

struct FontObject {
    face: Option<ScaledFace>,
    synthetic_bold: i32,
    synthetic_italic: bool,
    metrics: TextMetric,
    lines: Vec<fonts::Line>,
    advances: RefCell<HashMap<u16, i32>>,
    glyphs: RefCell<HashMap<u16, Rc<Glyph>>>,
}

enum Object {
    DeviceContext(DeviceContext),
    Bitmap(BitmapObject),
    Font(Rc<FontObject>),
    Region(Rect),
    Brush(u32),
}

#[derive(Default)]
struct Registry {
    objects: HashMap<isize, Object>,
    next: isize,
    capture: Option<WindowCaptureProvider>,
}

thread_local! {
    static REGISTRY: RefCell<Registry> = RefCell::new(Registry { next: FIRST_HANDLE, ..Registry::default() });
}

fn with<R>(action: impl FnOnce(&mut Registry) -> R) -> R {
    REGISTRY.with(|registry| action(&mut registry.borrow_mut()))
}

impl Registry {
    fn add(&mut self, object: Object) -> isize {
        let handle = self.next;
        self.next += 1;
        self.objects.insert(handle, object);
        handle
    }

    fn stock(&mut self, index: i32) -> isize {
        let handle = index as isize + 1;
        if let Entry::Vacant(entry) = self.objects.entry(handle) {
            let object = match index {
                0 => Object::Brush(0xFFFFFF),
                1 => Object::Brush(0xC0C0C0),
                2 => Object::Brush(0x808080),
                3 => Object::Brush(0x404040),
                BLACK_BRUSH => Object::Brush(0),
                SYSTEM_FONT => Object::Font(Rc::new(make_font(&Logfont::antialiased(
                    "Arial",
                    DEFAULT_HEIGHT,
                    true,
                    false,
                    false,
                )))),
                DEFAULT_BITMAP => Object::Bitmap(BitmapObject {
                    width: 1,
                    height: 1,
                    pixels: vec![0],
                    dib: None,
                }),
                _ => return 0,
            };
            entry.insert(object);
        }
        handle
    }

    fn device_context(&self, handle: isize) -> Option<DeviceContext> {
        match self.objects.get(&handle) {
            Some(Object::DeviceContext(context)) => Some(*context),
            _ => None,
        }
    }

    fn device_context_mut(&mut self, handle: isize) -> Option<&mut DeviceContext> {
        match self.objects.get_mut(&handle) {
            Some(Object::DeviceContext(context)) => Some(context),
            _ => None,
        }
    }

    fn font(&self, handle: isize) -> Option<Rc<FontObject>> {
        match self.objects.get(&handle) {
            Some(Object::Font(font)) => Some(font.clone()),
            _ => None,
        }
    }

    fn bitmap(&self, handle: isize) -> Option<&BitmapObject> {
        match self.objects.get(&handle) {
            Some(Object::Bitmap(bitmap)) => Some(bitmap),
            _ => None,
        }
    }

    fn bitmap_mut(&mut self, handle: isize) -> Option<&mut BitmapObject> {
        match self.objects.get_mut(&handle) {
            Some(Object::Bitmap(bitmap)) => Some(bitmap),
            _ => None,
        }
    }

    fn is_selected(&self, handle: isize) -> bool {
        self.objects.values().any(|object| match object {
            Object::DeviceContext(context) => {
                context.bitmap == handle || context.font == handle || context.brush == handle
            }
            _ => false,
        })
    }

    fn new_device_context(&mut self) -> isize {
        let bitmap = self.stock(DEFAULT_BITMAP);
        let font = self.stock(SYSTEM_FONT);
        let brush = self.stock(0);
        self.add(Object::DeviceContext(DeviceContext {
            bitmap,
            font,
            brush,
            text_color: 0,
            background_color: 0xFFFFFF,
            background_mode: BackgroundMode::Opaque,
            text_align: TextAlign::TopLeft,
            clip: None,
        }))
    }
}

fn color_to_pixel(color: u32) -> u32 {
    ((color & 0xFF) << 16) | (color & 0xFF00) | ((color >> 16) & 0xFF)
}

fn utf16_prefix(text: &str, count: i32) -> Vec<u16> {
    text.encode_utf16().take(count.max(0) as usize).collect()
}

fn make_font(logfont: &Logfont) -> FontObject {
    let bold = logfont.lf_weight >= 600;
    let selection = fonts::select(&logfont.lf_face_name(), bold, logfont.lf_italic != 0);
    let height = if logfont.lf_height == 0 {
        DEFAULT_HEIGHT
    } else {
        logfont.lf_height
    };
    let mut metrics = TextMetric {
        tm_weight: if logfont.lf_weight == 0 {
            FONT_WEIGHT_NORMAL
        } else {
            logfont.lf_weight
        },
        tm_digitized_aspect_x: 96,
        tm_digitized_aspect_y: 96,
        tm_first_char: 32,
        tm_last_char: 255,
        tm_default_char: 31,
        tm_break_char: 32,
        tm_italic: logfont.lf_italic,
        tm_underlined: logfont.lf_underline,
        tm_struck_out: logfont.lf_strike_out,
        tm_pitch_and_family: 0x27,
        tm_char_set: 0,
        ..TextMetric::default()
    };
    let Some(selection) = selection else {
        let height = height.abs();
        metrics.tm_height = height;
        metrics.tm_ascent = height * 4 / 5;
        metrics.tm_descent = height - metrics.tm_ascent;
        metrics.tm_ave_char_width = height / 2;
        metrics.tm_max_char_width = height;
        return FontObject {
            face: None,
            synthetic_bold: 0,
            synthetic_italic: false,
            metrics,
            lines: Vec::new(),
            advances: RefCell::default(),
            glyphs: RefCell::default(),
        };
    };
    let data = selection.face.clone();
    let face = ScaledFace::new(selection.face, height);
    let synthetic_bold = selection.synthetic_bold as i32;
    metrics.tm_ascent = face.ascent;
    metrics.tm_descent = face.descent;
    metrics.tm_height = face.ascent + face.descent;
    metrics.tm_internal_leading = metrics.tm_height - face.pixels_per_em;
    metrics.tm_external_leading = face.scaled(data.external_leading).max(0);
    metrics.tm_ave_char_width = face.scaled(data.average_char_width) + synthetic_bold;
    metrics.tm_max_char_width = face.scaled(data.max_char_width) + synthetic_bold;
    let line = |line: fonts::Line| fonts::Line {
        position: face.scaled(line.position),
        thickness: face.scaled(line.thickness).max(1),
    };
    let underline = (logfont.lf_underline != 0).then(|| line(data.underline));
    let strikeout = (logfont.lf_strike_out != 0).then(|| line(data.strikeout));
    FontObject {
        lines: underline.into_iter().chain(strikeout).collect(),
        face: Some(face),
        synthetic_bold,
        synthetic_italic: selection.synthetic_italic,
        metrics,
        advances: RefCell::default(),
        glyphs: RefCell::default(),
    }
}

impl FontObject {
    fn advance(&self, character: u16) -> i32 {
        *self
            .advances
            .borrow_mut()
            .entry(character)
            .or_insert_with(|| match &self.face {
                Some(face) => match face.advance(character) {
                    0 => 0,
                    advance => advance + self.synthetic_bold,
                },
                None => self.metrics.tm_ave_char_width,
            })
    }

    fn glyph(&self, character: u16) -> Rc<Glyph> {
        let render = || {
            Rc::new(
                self.face
                    .as_ref()
                    .map(|face| {
                        face.render(character, self.synthetic_bold != 0, self.synthetic_italic)
                    })
                    .unwrap_or_default(),
            )
        };
        self.glyphs
            .borrow_mut()
            .entry(character)
            .or_insert_with(render)
            .clone()
    }

    fn extent(&self, units: &[u16]) -> i32 {
        units.iter().map(|&character| self.advance(character)).sum()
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

fn drawable(context: &DeviceContext, bitmap: &BitmapObject) -> Rect {
    let bounds = Rect {
        left: 0,
        top: 0,
        right: bitmap.width,
        bottom: bitmap.height,
    };
    match context.clip {
        Some(clip) => intersect(bounds, clip),
        None => bounds,
    }
}

fn fill(bitmap: &mut BitmapObject, area: Rect, pixel: u32) {
    for y in area.top.max(0)..area.bottom.min(bitmap.height) {
        for x in area.left.max(0)..area.right.min(bitmap.width) {
            bitmap.pixels[(y * bitmap.width + x) as usize] = pixel;
        }
    }
}

fn blend(destination: u32, source: u32, coverage: usize) -> u32 {
    let mut result = 0;
    for shift in [0, 8, 16] {
        let to = ((destination >> shift) & 0xFF) as i32;
        let from = ((source >> shift) & 0xFF) as i32;
        let weight = if from > to {
            SMOOTHING[coverage]
        } else {
            255 - SMOOTHING[FULL_COVERAGE - coverage]
        };
        let value = to + (from - to) * weight as i32 / 255;
        result |= (value as u32 & 0xFF) << shift;
    }
    result
}

fn draw_glyph(bitmap: &mut BitmapObject, area: Rect, glyph: &Glyph, x: i32, y: i32, pixel: u32) {
    for row in 0..glyph.height {
        let target_y = y + row;
        if target_y < area.top || target_y >= area.bottom {
            continue;
        }
        for column in 0..glyph.width {
            let target_x = x + column;
            if target_x < area.left || target_x >= area.right {
                continue;
            }
            let coverage = glyph.coverage[(row * glyph.width + column) as usize] as usize;
            if coverage == 0 {
                continue;
            }
            let index = (target_y * bitmap.width + target_x) as usize;
            bitmap.pixels[index] = blend(bitmap.pixels[index], pixel, coverage);
        }
    }
}

fn text_out(
    registry: &mut Registry,
    device_context: isize,
    x: i32,
    y: i32,
    options: TextOutOptions,
    rect: Option<&Rect>,
    units: &[u16],
) -> bool {
    let Some(context) = registry.device_context(device_context) else {
        return false;
    };
    let Some(font) = registry.font(context.font) else {
        return false;
    };
    let Some(bitmap) = registry.bitmap_mut(context.bitmap) else {
        return false;
    };
    let area = drawable(&context, bitmap);
    if let Some(rect) = rect
        && options.contains(TextOutOptions::Opaque)
    {
        fill(
            bitmap,
            intersect(area, *rect),
            color_to_pixel(context.background_color),
        );
    }
    let width = font.extent(units);
    if context.background_mode == BackgroundMode::Opaque {
        let cell = Rect {
            left: x,
            top: y,
            right: x + width,
            bottom: y + font.metrics.tm_height,
        };
        fill(
            bitmap,
            intersect(area, cell),
            color_to_pixel(context.background_color),
        );
    }
    let pixel = color_to_pixel(context.text_color);
    let baseline = y + font.metrics.tm_ascent;
    let mut pen = x;
    for &character in units {
        let glyph = font.glyph(character);
        draw_glyph(
            bitmap,
            area,
            &glyph,
            pen + glyph.left,
            baseline + glyph.top,
            pixel,
        );
        pen += font.advance(character);
    }
    for line in &font.lines {
        let top = baseline - line.position;
        fill(
            bitmap,
            intersect(
                area,
                Rect {
                    left: x,
                    top,
                    right: x + width,
                    bottom: top + line.thickness,
                },
            ),
            pixel,
        );
    }
    true
}

pub fn set_window_capture(provider: Option<WindowCaptureProvider>) {
    with(|registry| registry.capture = provider);
}

pub fn get_stock_object(index: i32) -> isize {
    with(|registry| registry.stock(index))
}

pub fn get_dc(_window: isize) -> isize {
    with(|registry| registry.new_device_context())
}

pub fn release_dc(_window: isize, device_context: isize) -> i32 {
    with(|registry| match registry.objects.get(&device_context) {
        Some(Object::DeviceContext(_)) => {
            registry.objects.remove(&device_context);
            1
        }
        _ => 0,
    })
}

pub fn create_compatible_dc(_device_context: isize) -> isize {
    with(|registry| registry.new_device_context())
}

pub fn delete_dc(device_context: isize) -> bool {
    with(|registry| match registry.objects.get(&device_context) {
        Some(Object::DeviceContext(_)) => {
            registry.objects.remove(&device_context);
            true
        }
        _ => false,
    })
}

pub fn select_object(device_context: isize, handle: isize) -> isize {
    with(|registry| {
        let kind = match registry.objects.get(&handle) {
            Some(Object::Bitmap(_)) => 0,
            Some(Object::Font(_)) => 1,
            Some(Object::Brush(_)) => 2,
            Some(Object::Region(rect)) => {
                let rect = *rect;
                return match registry.device_context_mut(device_context) {
                    Some(context) => {
                        context.clip = Some(rect);
                        SIMPLE_REGION as isize
                    }
                    None => 0,
                };
            }
            _ => return 0,
        };
        let Some(context) = registry.device_context_mut(device_context) else {
            return 0;
        };
        let slot = match kind {
            0 => &mut context.bitmap,
            1 => &mut context.font,
            _ => &mut context.brush,
        };
        std::mem::replace(slot, handle)
    })
}

pub fn delete_object(handle: isize) -> bool {
    with(|registry| {
        if handle < FIRST_HANDLE {
            return registry.objects.contains_key(&handle);
        }
        match registry.objects.get(&handle) {
            None | Some(Object::DeviceContext(_)) => false,
            Some(_) if registry.is_selected(handle) => false,
            Some(_) => {
                registry.objects.remove(&handle);
                true
            }
        }
    })
}

pub fn create_solid_brush(color: u32) -> isize {
    with(|registry| registry.add(Object::Brush(color)))
}

pub fn fill_rect(device_context: isize, rect: &Rect, brush: isize) -> i32 {
    with(|registry| {
        let color = match registry.objects.get(&brush) {
            Some(Object::Brush(color)) => *color,
            _ => return 0,
        };
        let Some(context) = registry.device_context(device_context) else {
            return 0;
        };
        let Some(bitmap) = registry.bitmap_mut(context.bitmap) else {
            return 0;
        };
        let area = drawable(&context, bitmap);
        fill(bitmap, intersect(area, *rect), color_to_pixel(color));
        1
    })
}

fn default_bitfields(bit_count: u16) -> [u32; 3] {
    match bit_count {
        16 => [0x7C00, 0x03E0, 0x001F],
        32 => [0xFF0000, 0x00FF00, 0x0000FF],
        _ => [0; 3],
    }
}

fn stride(width: i32, bit_count: u16) -> i32 {
    (width * bit_count as i32 + 31) / 32 * 4
}

pub fn get_object(handle: isize, section: &mut DibSection) -> i32 {
    with(|registry| {
        let Some(bitmap) = registry.bitmap(handle) else {
            return 0;
        };
        let bit_count = bitmap
            .dib
            .as_ref()
            .map(|dib| dib.header.bi_bit_count)
            .unwrap_or(32);
        *section = DibSection::default();
        section.ds_bm = Bitmap {
            bm_type: 0,
            bm_width: bitmap.width,
            bm_height: bitmap.height,
            bm_width_bytes: stride(bitmap.width, bit_count),
            bm_planes: 1,
            bm_bits_pixel: bit_count,
            bm_bits: 0,
        };
        let Some(dib) = &bitmap.dib else {
            return size_of::<Bitmap>() as i32;
        };
        section.ds_bmih = dib.header;
        section.ds_bitfields = dib.bitfields;
        size_of::<DibSection>() as i32
    })
}

pub fn get_bitmap_bits(bitmap: isize, bits: &mut [u8]) -> i32 {
    with(|registry| {
        let Some(bitmap) = registry.bitmap(bitmap) else {
            return 0;
        };
        let data = match &bitmap.dib {
            Some(Dib {
                bits: Some(bits), ..
            }) => bits.clone(),
            Some(dib) => convert(
                bitmap,
                dib.header.bi_bit_count,
                dib.header.bi_compression,
                dib.header.bi_height < 0,
                0,
                bitmap.height,
            ),
            None => convert(bitmap, 32, BitmapCompression::Rgb, true, 0, bitmap.height),
        };
        let length = data.len().min(bits.len());
        bits[..length].copy_from_slice(&data[..length]);
        length as i32
    })
}

pub fn create_compatible_bitmap(_device_context: isize, width: i32, height: i32) -> isize {
    if width <= 0 || height <= 0 {
        return 0;
    }
    with(|registry| {
        registry.add(Object::Bitmap(BitmapObject {
            width,
            height,
            pixels: vec![0; (width * height) as usize],
            dib: None,
        }))
    })
}

pub fn create_dib_section(
    _device_context: isize,
    header: &BitmapInfoHeader,
    bits: &mut isize,
) -> isize {
    *bits = 0;
    let (width, height) = (header.bi_width, header.bi_height.abs());
    if width <= 0 || height == 0 || !matches!(header.bi_bit_count, 16 | 24 | 32) {
        return 0;
    }
    let mut stored = *header;
    stored.bi_size_image = (stride(width, header.bi_bit_count) * height) as u32;
    let bitfields = default_bitfields(header.bi_bit_count);
    with(|registry| {
        registry.add(Object::Bitmap(BitmapObject {
            width,
            height,
            pixels: vec![0; (width * height) as usize],
            dib: Some(Dib {
                header: stored,
                bitfields,
                bits: None,
            }),
        }))
    })
}

fn convert(
    bitmap: &BitmapObject,
    bit_count: u16,
    compression: BitmapCompression,
    top_down: bool,
    start: i32,
    lines: i32,
) -> Vec<u8> {
    let row_bytes = stride(bitmap.width, bit_count) as usize;
    let mut data = vec![0u8; row_bytes * lines.max(0) as usize];
    for line in 0..lines.max(0) {
        let scan = start + line;
        let y = if top_down {
            scan
        } else {
            bitmap.height - 1 - scan
        };
        if y < 0 || y >= bitmap.height {
            continue;
        }
        let row = &mut data[line as usize * row_bytes..(line as usize + 1) * row_bytes];
        for x in 0..bitmap.width as usize {
            let pixel = bitmap.pixels[y as usize * bitmap.width as usize + x];
            let (red, green, blue) = ((pixel >> 16) & 0xFF, (pixel >> 8) & 0xFF, pixel & 0xFF);
            match bit_count {
                32 => {
                    row[x * 4..x * 4 + 4].copy_from_slice(&[blue as u8, green as u8, red as u8, 0])
                }
                24 => row[x * 3..x * 3 + 3].copy_from_slice(&[blue as u8, green as u8, red as u8]),
                16 => {
                    let value = if compression == BitmapCompression::BitFields {
                        ((red >> 3) << 11) | ((green >> 2) << 5) | (blue >> 3)
                    } else {
                        ((red >> 3) << 10) | ((green >> 3) << 5) | (blue >> 3)
                    } as u16;
                    row[x * 2..x * 2 + 2].copy_from_slice(&value.to_le_bytes());
                }
                _ => {}
            }
        }
    }
    data
}

pub fn get_dib_bits(
    _device_context: isize,
    bitmap: isize,
    start: u32,
    lines: u32,
    bits: &mut [u8],
    info: &mut BitmapInfo,
) -> i32 {
    with(|registry| {
        let Some(bitmap) = registry.bitmap(bitmap) else {
            return 0;
        };
        let header = &mut info.bmi_header;
        if bits.is_empty() {
            if header.bi_bit_count == 0 {
                *header = BitmapInfoHeader {
                    bi_size: BitmapInfoHeader::SIZE,
                    bi_width: bitmap.width,
                    bi_height: bitmap.height,
                    bi_planes: 1,
                    bi_bit_count: 32,
                    bi_compression: BitmapCompression::Rgb,
                    bi_size_image: (stride(bitmap.width, 32) * bitmap.height) as u32,
                    ..BitmapInfoHeader::default()
                };
            } else {
                header.bi_size_image =
                    (stride(bitmap.width, header.bi_bit_count) * bitmap.height) as u32;
            }
            return bitmap.height;
        }
        if !matches!(header.bi_bit_count, 16 | 24 | 32) {
            return 0;
        }
        let available = (bitmap.height - start as i32).max(0);
        let copied = (lines as i32).min(available);
        let data = convert(
            bitmap,
            header.bi_bit_count,
            header.bi_compression,
            header.bi_height < 0,
            start as i32,
            copied,
        );
        let length = data.len().min(bits.len());
        bits[..length].copy_from_slice(&data[..length]);
        copied
    })
}

pub fn get_dib_bits_info(
    device_context: isize,
    bitmap: isize,
    start: u32,
    lines: u32,
    info: &mut BitmapInfo,
) {
    get_dib_bits(device_context, bitmap, start, lines, &mut [], info);
}

#[allow(clippy::too_many_arguments)]
pub fn stretch_blt(
    device_context: isize,
    x: i32,
    y: i32,
    width: i32,
    height: i32,
    source: isize,
    source_x: i32,
    source_y: i32,
    source_width: i32,
    source_height: i32,
    operation: RasterOperation,
) -> bool {
    if operation != RasterOperation::SourceCopy
        || width <= 0
        || height <= 0
        || source_width <= 0
        || source_height <= 0
    {
        return false;
    }
    with(|registry| {
        let (Some(context), Some(source_context)) = (
            registry.device_context(device_context),
            registry.device_context(source),
        ) else {
            return false;
        };
        let Some(source_bitmap) = registry.bitmap(source_context.bitmap) else {
            return false;
        };
        let mut sampled = Vec::with_capacity((width * height) as usize);
        for row in 0..height {
            for column in 0..width {
                let sample_x =
                    source_x + ((column as i64 * source_width as i64) / width as i64) as i32;
                let sample_y =
                    source_y + ((row as i64 * source_height as i64) / height as i64) as i32;
                let inside = sample_x >= 0
                    && sample_y >= 0
                    && sample_x < source_bitmap.width
                    && sample_y < source_bitmap.height;
                sampled.push(inside.then(|| {
                    source_bitmap.pixels[(sample_y * source_bitmap.width + sample_x) as usize]
                }));
            }
        }
        let Some(bitmap) = registry.bitmap_mut(context.bitmap) else {
            return false;
        };
        let area = drawable(&context, bitmap);
        for row in 0..height {
            for column in 0..width {
                let (target_x, target_y) = (x + column, y + row);
                if target_x < area.left
                    || target_x >= area.right
                    || target_y < area.top
                    || target_y >= area.bottom
                {
                    continue;
                }
                if let Some(pixel) = sampled[(row * width + column) as usize] {
                    bitmap.pixels[(target_y * bitmap.width + target_x) as usize] = pixel;
                }
            }
        }
        true
    })
}

pub fn print_window(_window: isize, device_context: isize, _flags: u32) -> bool {
    let provider = with(|registry| registry.capture.take());
    let Some(mut provider) = provider else {
        return false;
    };
    let capture = provider();
    with(|registry| {
        if registry.capture.is_none() {
            registry.capture = Some(provider);
        }
        let Some(capture) = capture else {
            return false;
        };
        let Some(context) = registry.device_context(device_context) else {
            return false;
        };
        let Some(bitmap) = registry.bitmap_mut(context.bitmap) else {
            return false;
        };
        for y in 0..capture.height.min(bitmap.height) {
            for x in 0..capture.width.min(bitmap.width) {
                bitmap.pixels[(y * bitmap.width + x) as usize] =
                    capture.pixels[(y * capture.width + x) as usize] & 0xFFFFFF;
            }
        }
        true
    })
}

pub fn load_bitmap_memory(bytes: &[u8]) -> isize {
    let Some(bitmap) = decode_bitmap(bytes) else {
        return 0;
    };
    with(|registry| registry.add(Object::Bitmap(bitmap)))
}

fn channel(value: u32, mask: u32) -> u32 {
    if mask == 0 {
        return 0;
    }
    let shift = mask.trailing_zeros();
    let maximum = mask >> shift;
    ((value & mask) >> shift) * 255 / maximum
}

fn decode_bitmap(bytes: &[u8]) -> Option<BitmapObject> {
    if bytes.len() < 14 + 40 || bytes[0] != b'B' || bytes[1] != b'M' {
        return None;
    }
    let u32_at = |offset: usize| -> Option<u32> {
        Some(u32::from_le_bytes(
            bytes.get(offset..offset + 4)?.try_into().ok()?,
        ))
    };
    let offset_bits = u32_at(10)? as usize;
    let header = BitmapInfoHeader::from_bytes(&bytes[14..])?;
    let (width, height) = (header.bi_width, header.bi_height.abs());
    if width <= 0 || height == 0 || header.bi_size < 40 {
        return None;
    }
    let bit_count = header.bi_bit_count;
    let mut bitfields = default_bitfields(bit_count);
    let mut masks_size = 0;
    if header.bi_compression == BitmapCompression::BitFields {
        bitfields = [u32_at(14 + 40)?, u32_at(14 + 44)?, u32_at(14 + 48)?];
        if header.bi_size == 40 {
            masks_size = 12;
        }
    } else if header.bi_compression != BitmapCompression::Rgb {
        return None;
    }
    let palette_start = 14 + header.bi_size as usize + masks_size;
    let palette_count = match bit_count {
        1 | 4 | 8 if header.bi_clr_used != 0 => header.bi_clr_used as usize,
        1 | 4 | 8 => 1 << bit_count,
        _ => 0,
    };
    let palette: Vec<u32> = (0..palette_count)
        .map(|index| u32_at(palette_start + index * 4).unwrap_or(0) & 0xFFFFFF)
        .collect();
    let row_bytes = stride(width, bit_count) as usize;
    let bits = bytes
        .get(offset_bits..offset_bits + row_bytes * height as usize)?
        .to_vec();
    let top_down = header.bi_height < 0;
    let mut pixels = vec![0u32; (width * height) as usize];
    for scan in 0..height as usize {
        let y = if top_down {
            scan
        } else {
            height as usize - 1 - scan
        };
        let row = &bits[scan * row_bytes..(scan + 1) * row_bytes];
        for x in 0..width as usize {
            let pixel = match bit_count {
                1 | 4 | 8 => {
                    let bit = x * bit_count as usize;
                    let index = (row[bit / 8] >> (8 - bit_count as usize - bit % 8))
                        & ((1u16 << bit_count) - 1) as u8;
                    palette.get(index as usize).copied().unwrap_or(0)
                }
                16 => {
                    let value = u16::from_le_bytes([row[x * 2], row[x * 2 + 1]]) as u32;
                    (channel(value, bitfields[0]) << 16)
                        | (channel(value, bitfields[1]) << 8)
                        | channel(value, bitfields[2])
                }
                24 => {
                    ((row[x * 3 + 2] as u32) << 16)
                        | ((row[x * 3 + 1] as u32) << 8)
                        | row[x * 3] as u32
                }
                32 => {
                    let value = u32::from_le_bytes([
                        row[x * 4],
                        row[x * 4 + 1],
                        row[x * 4 + 2],
                        row[x * 4 + 3],
                    ]);
                    if header.bi_compression == BitmapCompression::BitFields {
                        (channel(value, bitfields[0]) << 16)
                            | (channel(value, bitfields[1]) << 8)
                            | channel(value, bitfields[2])
                    } else {
                        value & 0xFFFFFF
                    }
                }
                _ => return None,
            };
            pixels[y * width as usize + x] = pixel;
        }
    }
    let mut stored = header;
    stored.bi_size = BitmapInfoHeader::SIZE;
    stored.bi_size_image = (row_bytes * height as usize) as u32;
    Some(BitmapObject {
        width,
        height,
        pixels,
        dib: Some(Dib {
            header: stored,
            bitfields,
            bits: Some(bits),
        }),
    })
}

pub fn create_font_indirect(font: &Logfont) -> isize {
    let font = make_font(font);
    with(|registry| registry.add(Object::Font(Rc::new(font))))
}

fn selected_font(device_context: isize) -> Option<Rc<FontObject>> {
    with(|registry| {
        let context = registry.device_context(device_context)?;
        registry.font(context.font)
    })
}

pub fn get_text_metrics(device_context: isize, metrics: &mut TextMetric) -> i32 {
    match selected_font(device_context) {
        Some(font) => {
            *metrics = font.metrics;
            1
        }
        None => 0,
    }
}

pub fn get_char_width(device_context: isize, character: u32, width: &mut i32) -> i32 {
    let Some(font) = selected_font(device_context) else {
        return 0;
    };
    *width = font.advance(character as u16);
    1
}

pub fn get_text_extent_point32(
    device_context: isize,
    text: &str,
    count: i32,
    size: &mut Size,
) -> bool {
    let Some(font) = selected_font(device_context) else {
        return false;
    };
    let units = utf16_prefix(text, count);
    *size = Size {
        cx: font.extent(&units),
        cy: font.metrics.tm_height,
    };
    true
}

pub fn get_text_extent_ex_point(
    device_context: isize,
    text: &str,
    count: i32,
    max_extent: i32,
    fit: &mut i32,
) -> bool {
    let Some(font) = selected_font(device_context) else {
        return false;
    };
    let units = utf16_prefix(text, count);
    let mut used = 0;
    let fits = |&&character: &&u16| {
        used += font.advance(character);
        used <= max_extent
    };
    *fit = units.iter().take_while(fits).count() as i32;
    true
}

pub fn ext_text_out(
    device_context: isize,
    x: i32,
    y: i32,
    options: TextOutOptions,
    text: &str,
    count: i32,
) {
    let units = utf16_prefix(text, count);
    with(|registry| text_out(registry, device_context, x, y, options, None, &units));
}

pub fn ext_text_out_rect(
    device_context: isize,
    x: i32,
    y: i32,
    options: TextOutOptions,
    rect: &Rect,
    text: &str,
    count: i32,
) -> bool {
    let units = utf16_prefix(text, count);
    with(|registry| text_out(registry, device_context, x, y, options, Some(rect), &units))
}

pub fn set_text_align(device_context: isize, align: TextAlign) -> u32 {
    with(
        |registry| match registry.device_context_mut(device_context) {
            Some(context) => std::mem::replace(&mut context.text_align, align).0,
            None => 0xFFFFFFFF,
        },
    )
}

pub fn set_text_color(device_context: isize, color: u32) -> u32 {
    with(
        |registry| match registry.device_context_mut(device_context) {
            Some(context) => std::mem::replace(&mut context.text_color, color),
            None => 0xFFFFFFFF,
        },
    )
}

pub fn set_bk_color(device_context: isize, color: u32) -> u32 {
    with(
        |registry| match registry.device_context_mut(device_context) {
            Some(context) => std::mem::replace(&mut context.background_color, color),
            None => 0xFFFFFFFF,
        },
    )
}

pub fn set_bk_mode(device_context: isize, mode: BackgroundMode) -> i32 {
    with(
        |registry| match registry.device_context_mut(device_context) {
            Some(context) => std::mem::replace(&mut context.background_mode, mode).0,
            None => 0,
        },
    )
}

pub fn create_rect_rgn(left: i32, top: i32, right: i32, bottom: i32) -> isize {
    create_rect_rgn_indirect(&Rect {
        left,
        top,
        right,
        bottom,
    })
}

pub fn create_rect_rgn_indirect(rect: &Rect) -> isize {
    let normalized = Rect {
        left: rect.left.min(rect.right),
        top: rect.top.min(rect.bottom),
        right: rect.left.max(rect.right),
        bottom: rect.top.max(rect.bottom),
    };
    with(|registry| registry.add(Object::Region(normalized)))
}

pub fn select_clip_rgn(device_context: isize, region: isize) -> i32 {
    with(|registry| {
        let clip = match registry.objects.get(&region) {
            Some(Object::Region(rect)) => Some(*rect),
            _ if region == 0 => None,
            _ => return 0,
        };
        let Some(context) = registry.device_context_mut(device_context) else {
            return 0;
        };
        context.clip = clip;
        match clip {
            Some(rect) if rect.right <= rect.left || rect.bottom <= rect.top => NULL_REGION,
            _ => SIMPLE_REGION,
        }
    })
}

pub fn get_clip_rgn(device_context: isize, region: isize) -> i32 {
    with(|registry| {
        let Some(context) = registry.device_context(device_context) else {
            return -1;
        };
        let Some(clip) = context.clip else {
            return 0;
        };
        match registry.objects.get_mut(&region) {
            Some(Object::Region(rect)) => {
                *rect = clip;
                1
            }
            _ => -1,
        }
    })
}

pub fn get_rgn_box(region: isize, rect: &mut Rect) -> i32 {
    with(|registry| match registry.objects.get(&region) {
        Some(Object::Region(region)) => {
            *rect = *region;
            if region.right > region.left && region.bottom > region.top {
                SIMPLE_REGION
            } else {
                NULL_REGION
            }
        }
        _ => 0,
    })
}
