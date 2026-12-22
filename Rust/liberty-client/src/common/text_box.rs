use crate::common::Font;
use crate::common::FontString;
use crate::common::TextAlignment;
use crate::common::TextBlock;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TextBox {
    pub this: Weak<Self>,
    pub x: Cell<f32>,
    pub y: Cell<f32>,
    pub width: Cell<f32>,
    pub height: Cell<f32>,
    pub horizontal_align: Cell<TextAlignment>,
    pub vertical_align: Cell<TextAlignment>,
}

impl TextBox {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            x: Cell::new(Default::default()),
            y: Cell::new(Default::default()),
            width: Cell::new(Default::default()),
            height: Cell::new(Default::default()),
            horizontal_align: Cell::new(Default::default()),
            vertical_align: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn draw(&self, line: &Rc<dyn FontString>, left: f32, right: f32) {
        let size = line.get_size();
        let mut position = [0.0f32; 2];
        position[0] = match self.horizontal_align.get() {
            TextAlignment::Center => (self.width.get() - size.width as f32) * 0.5 + self.x.get(),
            TextAlignment::Far => self.width.get() + self.x.get() - size.width as f32,
            _ => self.x.get(),
        };

        position[1] = match self.vertical_align.get() {
            TextAlignment::Center => (self.height.get() - size.height as f32) * 0.5 + self.y.get(),
            TextAlignment::Far => self.height.get() + self.y.get() - size.height as f32,
            _ => self.y.get(),
        };

        line.draw(&position, left, right);
    }
    pub fn draw_text(&self, text: Option<&Rc<TextBlock>>, left: f32, right: f32) {
        let Some(text) = text else {
            return;
        };

        let start_x = self.x.get();
        let start_y = self.y.get();
        text.set_max_width(FloatConversion::float_to_int(self.width.get()) as u32);
        if text.font_generation.get() != Font::generation() {
            text.layout();
        }

        let count = text.lines.borrow().len() as u32;
        for line_index in 0..count {
            let line = text.lines.borrow()[line_index as usize]
                .string
                .borrow()
                .clone();
            let size = line.get_size();
            self.x.set(start_x);
            self.y
                .set(line_index.wrapping_mul(size.height) as f32 + start_y);
            self.draw(&line, left, right);
        }
    }
}
