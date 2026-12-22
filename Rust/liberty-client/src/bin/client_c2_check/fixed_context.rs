use liberty_game::common::TextRenderContext;
use liberty_game::common::TextRenderContextBase;
use liberty_game::common::TextRenderContextImage;
use liberty_game::common::VisualSize;
use liberty_platform::interop::Rect;
use std::cell::Cell;
use std::cell::RefCell;
use std::fmt::Write;
use std::rc::Rc;
use std::rc::Weak;

pub struct FixedContext {
    this: Weak<Self>,
    base: TextRenderContextBase,
    clip: Cell<Rect>,
    pub log: RefCell<String>,
}

impl FixedContext {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| FixedContext {
            this: this.clone(),
            base: TextRenderContextBase::new(),
            clip: Cell::new(Rect::default()),
            log: RefCell::new(String::new()),
        })
    }
    fn flags(&self) -> i32 {
        self.base.current_attributes.flags() as i32
    }
    fn unit_width(&self, unit: u16) -> i32 {
        let flags = self.flags();
        3 + (unit as i32 % 7) + ((flags >> 3) & 3) + (flags & 1)
    }
    fn cell(&self) -> i32 {
        12 + ((self.flags() >> 3) & 3) * 2
    }
    fn ascent(&self) -> i32 {
        self.cell() - 3 - ((self.flags() >> 3) & 1)
    }
    fn width(&self, text: &str, length: i32) -> i32 {
        text.encode_utf16()
            .take(length.max(0) as usize)
            .map(|unit| self.unit_width(unit))
            .sum()
    }
}

impl TextRenderContext for FixedContext {
    fn text_render_context_base(&self) -> &TextRenderContextBase {
        &self.base
    }
    fn text_render_context_rc(&self) -> Rc<dyn TextRenderContext> {
        self.this.upgrade().expect("context")
    }
    fn get_cell_height(&self) -> i32 {
        self.cell()
    }
    fn get_text_visual_size(&self, text: Option<&str>, size: &Rc<VisualSize>, length: i32) {
        let Some(text) = text else {
            size.ascent.set(0);
            size.descent.set(0);
            return;
        };
        let length = if length == -1 {
            text.encode_utf16().count() as i32
        } else {
            length
        };
        size.width.set(self.width(text, length));
        size.height.set(self.cell());
        size.ascent.set(self.ascent());
        size.descent.set(self.cell() - self.ascent());
    }
    fn get_font_metrics(&self, ascent: &mut i32, descent: &mut i32) {
        *ascent = self.ascent();
        *descent = self.cell() - self.ascent();
    }
    fn get_text_fit(&self, text: Option<&str>, width: i32, fit: &mut i32, length: i32) {
        let text = match text {
            Some(text) if length != 0 => text,
            _ => {
                *fit = 0;
                return;
            }
        };
        let length = if length == -1 {
            text.encode_utf16().count() as i32
        } else {
            length
        };
        let mut used = 0;
        let mut count = 0;
        for unit in text.encode_utf16().take(length.max(0) as usize) {
            used += self.unit_width(unit);
            if used > width {
                break;
            }
            count += 1;
        }
        *fit = count;
    }
    fn execute_text(&self, text: Option<&str>, render: bool, length: i32) {
        let Some(text) = text else {
            return;
        };
        let length = if length == -1 {
            text.encode_utf16().count() as i32
        } else {
            length
        };
        if render {
            let units: Vec<u16> = text.encode_utf16().take(length.max(0) as usize).collect();
            let _ = write!(
                self.log.borrow_mut(),
                " X{},{}:{:06x}/{:02x}\"{}\"",
                self.base.position_x.get(),
                self.base.position_y.get(),
                self.base.current_attributes.color(),
                self.flags(),
                escape_units(&units)
            );
        }
        self.base
            .position_x
            .set(self.base.position_x.get() + self.width(text, length));
    }
    fn execute_image(&self, _image: &Rc<dyn TextRenderContextImage>, _render: bool) {}
    fn set_clip_rectangle(&self, rectangle: Rect) {
        let _ = write!(
            self.log.borrow_mut(),
            " C{},{},{},{}",
            rectangle.left,
            rectangle.top,
            rectangle.right,
            rectangle.bottom
        );
        self.clip.set(rectangle);
    }
    fn get_clip_rectangle(&self, rectangle: &mut Rect) {
        *rectangle = self.clip.get();
    }
    fn create_image(&self, _file_name: Option<&str>) -> Option<Rc<dyn TextRenderContextImage>> {
        None
    }
    fn destroy_image(&self, _image: Option<&Rc<dyn TextRenderContextImage>>) {}
}

fn escape_units(units: &[u16]) -> String {
    let mut out = String::new();
    for &unit in units {
        if (0x20..0x7F).contains(&unit) && unit != b'"' as u16 && unit != b'\\' as u16 {
            out.push(unit as u8 as char);
        } else {
            let _ = write!(out, "\\x{unit:04x}");
        }
    }
    out
}
