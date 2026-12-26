mod faces;
mod glyphs;

use std::cell::{Cell, RefCell};
use std::collections::HashMap;
use std::rc::{Rc, Weak};

#[cfg(not(target_arch = "wasm32"))]
pub use faces::set_font_folder;
pub use faces::{FontLine, FontList, FontReader, set_font_source};
use glyphs::ScaledFace;
pub use glyphs::{FULL_COVERAGE, Glyph};

pub const GRAY_LEVELS: [u8; FULL_COVERAGE + 1] = [
    0, 77, 104, 124, 140, 154, 167, 178, 189, 199, 208, 217, 225, 233, 240, 248, 255,
];

const DEFAULT_HEIGHT: i32 = -20;

#[derive(Clone, PartialEq, Eq, Hash, Debug, Default)]
pub struct FontStyle {
    pub face: String,
    pub height: i32,
    pub bold: bool,
    pub italic: bool,
    pub underline: bool,
}

#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub struct FontMetrics {
    pub height: i32,
    pub ascent: i32,
    pub descent: i32,
}

pub struct Font {
    id: u32,
    face: Option<ScaledFace>,
    synthetic_bold: i32,
    synthetic_italic: bool,
    metrics: FontMetrics,
    underline: Option<FontLine>,
    advances: RefCell<HashMap<u16, i32>>,
    glyphs: RefCell<HashMap<u16, Rc<Glyph>>>,
}

thread_local! {
    static FONTS: RefCell<HashMap<FontStyle, Weak<Font>>> = RefCell::new(HashMap::new());
    static NEXT_FONT_ID: Cell<u32> = const { Cell::new(1) };
}

fn forget_fonts() {
    FONTS.with(|fonts| fonts.borrow_mut().clear());
}

impl Font {
    pub fn get(style: &FontStyle) -> Rc<Font> {
        if let Some(font) = FONTS.with(|fonts| fonts.borrow().get(style).and_then(Weak::upgrade)) {
            return font;
        }
        let font = Rc::new(Self::make(style));
        FONTS.with(|fonts| {
            let mut fonts = fonts.borrow_mut();
            fonts.retain(|_, font| font.strong_count() > 0);
            fonts.insert(style.clone(), Rc::downgrade(&font));
        });
        font
    }

    fn make(style: &FontStyle) -> Font {
        let id = NEXT_FONT_ID.with(|next| next.replace(next.get() + 1));
        let height = if style.height == 0 {
            DEFAULT_HEIGHT
        } else {
            style.height
        };
        let font = Font {
            id,
            face: None,
            synthetic_bold: 0,
            synthetic_italic: false,
            metrics: FontMetrics::default(),
            underline: None,
            advances: RefCell::default(),
            glyphs: RefCell::default(),
        };
        let Some(selection) = faces::select(&style.face, style.bold, style.italic) else {
            let height = height.abs();
            let ascent = height * 4 / 5;
            return Font {
                metrics: FontMetrics {
                    height,
                    ascent,
                    descent: height - ascent,
                },
                ..font
            };
        };
        let line = selection.face.underline;
        let face = ScaledFace::new(selection.face, height);
        Font {
            metrics: FontMetrics {
                height: face.ascent + face.descent,
                ascent: face.ascent,
                descent: face.descent,
            },
            underline: style.underline.then(|| FontLine {
                position: face.scaled(line.position),
                thickness: face.scaled(line.thickness).max(1),
            }),
            synthetic_bold: selection.synthetic_bold as i32,
            synthetic_italic: selection.synthetic_italic,
            face: Some(face),
            ..font
        }
    }

    pub fn id(&self) -> u32 {
        self.id
    }

    pub fn metrics(&self) -> FontMetrics {
        self.metrics
    }

    pub fn underline(&self) -> Option<FontLine> {
        self.underline
    }

    pub fn advance(&self, unit: u16) -> i32 {
        *self
            .advances
            .borrow_mut()
            .entry(unit)
            .or_insert_with(|| match &self.face {
                Some(face) => match face.advance(unit) {
                    0 => 0,
                    advance => advance + self.synthetic_bold,
                },
                None => self.metrics.height / 2,
            })
    }

    pub fn extent(&self, units: &[u16]) -> i32 {
        units.iter().map(|&unit| self.advance(unit)).sum()
    }

    pub fn fit(&self, units: &[u16], max_extent: i32) -> usize {
        let mut used = 0;
        units
            .iter()
            .take_while(|&&unit| {
                used += self.advance(unit);
                used <= max_extent
            })
            .count()
    }

    pub fn glyph(&self, unit: u16) -> Rc<Glyph> {
        self.glyphs
            .borrow_mut()
            .entry(unit)
            .or_insert_with(|| {
                Rc::new(
                    self.face
                        .as_ref()
                        .map(|face| {
                            face.render(unit, self.synthetic_bold != 0, self.synthetic_italic)
                        })
                        .unwrap_or_default(),
                )
            })
            .clone()
    }
}

pub fn utf16_prefix(text: &str, count: i32) -> Vec<u16> {
    text.encode_utf16().take(count.max(0) as usize).collect()
}
