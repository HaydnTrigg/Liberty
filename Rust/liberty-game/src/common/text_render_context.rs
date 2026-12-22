use crate::common::TextRenderAttributes;
use crate::common::VisualSize;
use liberty_platform::interop::Rect;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct TextRenderContextBase {
    pub states: RefCell<Vec<Rc<TextRenderContextState>>>,
    pub default_attributes_stack: RefCell<Vec<Rc<TextRenderAttributes>>>,
    pub current_attributes: Rc<TextRenderAttributes>,
    pub default_attributes: Rc<TextRenderAttributes>,
    pub position_y: Cell<i32>,
    pub position_x: Cell<i32>,
    pub origin_y: Cell<i32>,
    pub origin_x: Cell<i32>,
}

impl TextRenderContextBase {
    pub fn new() -> Self {
        let value = Self {
            states: RefCell::new(Vec::new()),
            default_attributes_stack: RefCell::new(Vec::new()),
            current_attributes: TextRenderAttributes::new(),
            default_attributes: TextRenderAttributes::new(),
            position_y: Cell::new(0),
            position_x: Cell::new(0),
            origin_y: Cell::new(0),
            origin_x: Cell::new(0),
        };
        value
            .default_attributes
            .copy_from(&TextRenderAttributes::initial());
        value
            .current_attributes
            .copy_from(&value.default_attributes);
        value.position_x.set(0);
        value.position_y.set(0);
        value.origin_x.set(0);
        value.origin_y.set(0);
        value
    }
}

impl Default for TextRenderContextBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait TextRenderContext: Any {
    fn text_render_context_base(&self) -> &TextRenderContextBase;
    fn text_render_context_rc(&self) -> Rc<dyn TextRenderContext>;
    fn get_cell_height(&self) -> i32;
    fn get_text_visual_size(&self, text: Option<&str>, size: &Rc<VisualSize>, length: i32);
    fn get_font_metrics(&self, ascent: &mut i32, descent: &mut i32);
    fn get_text_fit(&self, text: Option<&str>, width: i32, fit: &mut i32, length: i32);
    fn execute_text(&self, text: Option<&str>, render: bool, length: i32);
    fn execute_image(&self, image: &Rc<dyn TextRenderContextImage>, render: bool);
    fn set_clip_rectangle(&self, rectangle: Rect);
    fn get_clip_rectangle(&self, rectangle: &mut Rect);
    fn create_image(&self, file_name: Option<&str>) -> Option<Rc<dyn TextRenderContextImage>>;
    fn destroy_image(&self, image: Option<&Rc<dyn TextRenderContextImage>>);
    fn set_position(&self, x: i32, y: i32) {
        self.set_position_y(y);
        self.set_position_x(x);
    }
    fn destruct(&self) {
        text_render_context_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn get_state(&self, state: &Rc<TextRenderContextState>) {
        state
            .attributes
            .copy_from(&self.text_render_context_base().current_attributes);
        state
            .position_x
            .set(self.text_render_context_base().position_x.get());
        state
            .position_y
            .set(self.text_render_context_base().position_y.get());
        let mut clip = state.clip.get();
        self.get_clip_rectangle(&mut clip);
        state.clip.set(clip);
    }
    fn set_state(&self, state: &Rc<TextRenderContextState>) {
        self.text_render_context_base()
            .current_attributes
            .copy_from(&state.attributes);
        self.set_position(state.position_x.get(), state.position_y.get());
        self.set_clip_rectangle(state.clip.get());
    }
    fn get_default_attributes(&self) -> Rc<TextRenderAttributes> {
        let base = self.text_render_context_base();
        let top = base.default_attributes_stack.borrow().last().cloned();
        top.unwrap_or_else(|| base.default_attributes.clone())
    }
    fn set_current_attributes(&self, attributes: &Rc<TextRenderAttributes>) {
        self.text_render_context_base()
            .current_attributes
            .copy_from(attributes);
    }
    fn push_default_attributes(&self) {
        let base = self.text_render_context_base();
        let copy = TextRenderAttributes::duplicate(&base.current_attributes);
        base.default_attributes_stack.borrow_mut().push(copy);
    }
    fn pop_default_attributes(&self) {
        self.text_render_context_base()
            .default_attributes_stack
            .borrow_mut()
            .pop();
    }
    fn clear_default_attributes(&self) {
        self.text_render_context_base()
            .default_attributes_stack
            .borrow_mut()
            .clear();
    }
    fn get_position_y(&self) -> i32 {
        self.text_render_context_base().position_y.get()
    }
    fn set_position_y(&self, y: i32) {
        self.text_render_context_base().position_y.set(y);
    }
    fn get_position_x(&self) -> i32 {
        self.text_render_context_base().position_x.get()
    }
    fn set_position_x(&self, x: i32) {
        self.text_render_context_base().position_x.set(x);
    }
    fn reset_to_default(&self) {
        self.clear_default_attributes();
        let defaults = self.get_default_attributes();
        self.text_render_context_base()
            .current_attributes
            .copy_from(&defaults);
    }
    fn push_state(&self) {
        let state = TextRenderContextState::new();
        self.get_state(&state);
        self.text_render_context_base()
            .states
            .borrow_mut()
            .push(state);
    }
    fn pop_state(&self) {
        let state = self
            .text_render_context_base()
            .states
            .borrow_mut()
            .pop()
            .unwrap_or_else(|| panic!("Stack empty."));
        self.set_state(&state);
    }
}

pub fn text_render_context_destruct<This: TextRenderContext + ?Sized>(_this: &This) {}

#[derive(Default)]
pub struct TextRenderContextFontDescription {
    pub this: Weak<Self>,
    pub name: RefCell<Option<String>>,
    pub height: Cell<i32>,
    pub bold: Cell<bool>,
    pub italic: Cell<bool>,
    pub underline: Cell<bool>,
}

impl TextRenderContextFontDescription {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: RefCell::new(Default::default()),
            height: Cell::new(Default::default()),
            bold: Cell::new(Default::default()),
            italic: Cell::new(Default::default()),
            underline: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<TextRenderContextFontDescription> {
        let copy = TextRenderContextFontDescription::new();
        *copy.name.borrow_mut() = self.name.borrow().clone();
        copy.height.set(self.height.get());
        copy.bold.set(self.bold.get());
        copy.italic.set(self.italic.get());
        copy.underline.set(self.underline.get());
        copy
    }
}

#[derive(Default)]
pub struct TextRenderContextImageBase {
    pub width: Cell<f32>,
    pub height: Cell<f32>,
}

impl TextRenderContextImageBase {
    pub fn new() -> Self {
        Self {
            width: Cell::new(Default::default()),
            height: Cell::new(Default::default()),
        }
    }
}

pub trait TextRenderContextImage: Any {
    fn text_render_context_image_base(&self) -> &TextRenderContextImageBase;
    fn text_render_context_image_rc(&self) -> Rc<dyn TextRenderContextImage>;
    fn destruct(&self) {
        text_render_context_image_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
}

pub fn text_render_context_image_destruct<This: TextRenderContextImage + ?Sized>(_this: &This) {}

pub struct TextRenderContextState {
    pub this: Weak<Self>,
    pub attributes: Rc<TextRenderAttributes>,
    pub position_y: Cell<i32>,
    pub position_x: Cell<i32>,
    pub clip: Cell<Rect>,
}

impl TextRenderContextState {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            attributes: TextRenderAttributes::new(),
            position_y: Cell::new(0),
            position_x: Cell::new(0),
            clip: Cell::new(Rect::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
