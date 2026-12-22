use crate::common::Font;
use crate::common::FontGlyphNumberString;
use crate::common::FontNumberString;
use crate::common::FontRenderedString;
use crate::common::FontString;
use crate::common::IFont;
use crate::common::TextSize;
use crate::common::WString;
use crate::common::WordEnd;
use crate::common::font::same_font;
use crate::interface::WindowManager;
use liberty_platform::FloatConversion;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;
use std::rc::Weak;

pub struct TextBlock {
    pub this: Weak<Self>,
    pub text: Rc<WString>,
    pub max_lines: Cell<u32>,
    pub lines: RefCell<Vec<Rc<TextBlockLine>>>,
    pub font: RefCell<Option<Rc<dyn IFont>>>,
    pub size: Cell<TextSize>,
    pub font_generation: Cell<i32>,
    pub max_width: Cell<u32>,
    pub wrap: Cell<bool>,
}

impl TextBlock {
    pub const MAX_LAYOUT_LINES: u32 = 1024;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            text: WString::new(),
            max_lines: Cell::new(0x7FFF),
            lines: RefCell::new(Vec::new()),
            font: RefCell::new(None),
            size: Cell::new(TextSize::new()),
            font_generation: Cell::new(0),
            max_width: Cell::new(0x7FFF),
            wrap: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.clear();
    }
    pub fn set_max_width(&self, width: u32) {
        if width != self.max_width.get() {
            self.max_width.set(width);
            self.font_generation.set(0);
        }
    }
    pub fn set_wrap(&self, value: bool) {
        if self.wrap.get() != value {
            self.wrap.set(value);
            self.font_generation.set(0);
        }
    }
    pub fn set_font(&self, font: Option<Rc<dyn IFont>>) {
        if !same_font(self.font.borrow().as_ref(), font.as_ref()) {
            *self.font.borrow_mut() = font.clone();
            let lines = self.lines.borrow().clone();
            for line in &lines {
                let string = line.string.borrow().clone();
                string.set_font(font.clone());
            }
            self.font_generation.set(0);
        }
    }
    pub fn wrap_text(
        font: &Rc<dyn IFont>,
        text: &str,
        width: f32,
        lines: &mut [String],
        count: &mut i32,
        max_lines: i32,
    ) {
        let text: Vec<u16> = text.encode_utf16().collect();
        let mut line: Vec<u16> = Vec::new();
        let mut position = 0usize;
        let mut left = text.len() as i32;
        let mut line_count = 0i32;
        while left > 0 {
            let mut full = false;
            let mut first = true;
            let mut room = width;
            line.clear();
            while !full {
                let mut word_length = 0usize;
                let mut word_width = 0.0f32;
                let mut end = false;
                let mut word_end = WordEnd::None;
                loop {
                    if position + word_length == text.len() {
                        word_end = WordEnd::TextEnd;
                        break;
                    }

                    let character = text[position + word_length];
                    let char_width = font.get_char_width(character);

                    if character == u16::from(b'\r') || character == u16::from(b'\n') {
                        word_end = WordEnd::LineFeed;
                        end = true;
                    } else if character == u16::from(b' ') || character == u16::from(b'\t') {
                        word_end = WordEnd::Space;
                        end = true;
                    } else if (word_width + char_width)
                        .partial_cmp(&room)
                        .is_none_or(Ordering::is_gt)
                        && !(first && word_length == 0)
                    {
                        word_end = WordEnd::TooWide;
                        break;
                    }

                    word_width += char_width;
                    word_length += 1;
                    if end {
                        break;
                    }
                }

                if first || word_end != WordEnd::TooWide {
                    for _ in 0..word_length {
                        if text[position] != u16::from(b'\r') && text[position] != u16::from(b'\n')
                        {
                            line.push(text[position]);
                        }
                        position += 1;
                    }

                    room -= word_width;
                    left -= word_length as i32;
                }

                if word_end != WordEnd::Space {
                    full = true;
                }

                first = false;
            }

            if line_count < max_lines {
                lines[line_count as usize] = String::from_utf16_lossy(&line);
                line_count += 1;
            }
        }

        *count = line_count;
    }
    pub fn clear(&self) {
        self.text.destroy();
        let lines = std::mem::take(&mut *self.lines.borrow_mut());
        for line in &lines {
            line.delete();
        }

        self.font_generation.set(0);
    }
    pub fn get_size(&self) -> TextSize {
        if self.font_generation.get() != Font::generation() {
            self.layout();
        }

        self.size.get()
    }
    pub fn get_line_count(&self) -> i32 {
        if self.font_generation.get() != Font::generation() {
            self.layout();
        }

        self.lines.borrow().len() as i32
    }
    pub fn set_size(&self, size: f32, distance: f32) {
        let mut depth = distance.abs();
        if depth < 0.001 {
            depth = 1.0;
        }

        let camera = WindowManager::camera();
        let base = camera.engine_camera_base();
        let width = base.pixels_per_unit_x.get() / base.near_clip.get()
            * (base.near_clip.get() / depth)
            * size;
        self.set_max_width(FloatConversion::double_to_int((f64::from(width) + 0.5).floor()) as u32);
    }
    pub fn get_line(&self, index: u32, number: bool) -> Rc<dyn FontString> {
        let mut line: Option<Rc<dyn FontString>> = None;
        let existing = self.lines.borrow().get(index as usize).cloned();
        if let Some(existing) = existing.as_ref() {
            let string = existing.string.borrow().clone();
            if existing.number.get() == number {
                line = Some(string);
            } else {
                string.release();
            }
        }

        let line = match line {
            Some(line) => line,
            None => {
                let line: Rc<dyn FontString> = if number {
                    FontGlyphNumberString::new()
                } else {
                    FontRenderedString::new()
                };
                let font = self.font.borrow().clone();
                line.set_font(font);
                line
            }
        };

        if let Some(existing) = existing {
            *existing.string.borrow_mut() = line.clone();
            existing.number.set(number);
        } else {
            let added = TextBlockLine::new(line.clone(), number);
            self.lines.borrow_mut().push(added);
            line.release();
        }

        line
    }
    pub fn measure(&self) {
        let mut size = TextSize::new();
        size.width = 0;
        size.height = 0;
        let lines = self.lines.borrow().clone();
        for line in &lines {
            let string = line.string.borrow().clone();
            let line_size = string.get_size();
            if line_size.width > size.width {
                size.width = line_size.width;
            }

            size.height = size.height.wrapping_add(line_size.height);
        }
        self.size.set(size);
    }
    pub fn layout(&self) {
        self.font_generation.set(Font::generation());
        let Some(value) = self
            .text
            .value
            .borrow()
            .clone()
            .filter(|value| !value.is_empty())
        else {
            return;
        };
        let Some(font) = self.font.borrow().clone() else {
            return;
        };

        let mut count = 0i32;
        if self.wrap.get() {
            let mut split = vec![String::new(); TextBlock::MAX_LAYOUT_LINES as usize];
            let max = if self.max_lines.get() < TextBlock::MAX_LAYOUT_LINES {
                self.max_lines.get() as i32
            } else {
                TextBlock::MAX_LAYOUT_LINES as i32
            };
            TextBlock::wrap_text(
                &font,
                &value,
                self.max_width.get() as f32,
                &mut split,
                &mut count,
                max,
            );
            for line_index in 0..count {
                let line = self.get_line(line_index as u32, false);
                let mut text: Vec<u16> = split[line_index as usize].encode_utf16().collect();
                let mut length = text.len();
                while length > 1 {
                    length -= 1;
                    if text[length] != u16::from(b' ') {
                        break;
                    }

                    text.truncate(length);
                }

                line.set_text(Some(&String::from_utf16_lossy(&text)));
            }
        } else if font.count_fit(self.max_width.get(), &value, -1) > 0 {
            count = 1;
            self.get_line(0, false).set_text(Some(&value));
        }

        let removed: Vec<Rc<TextBlockLine>> = {
            let lines = self.lines.borrow();
            lines[count as usize..].to_vec()
        };
        for line in &removed {
            line.delete();
        }

        self.lines.borrow_mut().truncate(count as usize);
        self.measure();
    }
    pub fn set_text(&self, text: Option<&str>) {
        if self.text.not_equal(text) {
            if !self.text.empty() {
                self.clear();
            }

            self.text.assign(text, !0u32);
            self.font_generation.set(0);
        }
    }
    pub fn set_number(&self, text: &str) {
        if !self.text.empty() {
            self.clear();
        }

        let line = self.get_line(0, true);
        let any: Rc<dyn Any> = line;
        let number = any
            .downcast::<FontGlyphNumberString>()
            .unwrap_or_else(|_| panic!("The line is not a number string."));
        number.print(text);
        self.measure();
    }
}

pub struct TextBlockLine {
    pub this: Weak<Self>,
    pub string: RefCell<Rc<dyn FontString>>,
    pub number: Cell<bool>,
}

impl TextBlockLine {
    pub fn new(line: Rc<dyn FontString>, number: bool) -> Rc<Self> {
        line.add_ref();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            string: RefCell::new(line),
            number: Cell::new(number),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        let string = self.string.borrow().clone();
        string.release();
    }
}
