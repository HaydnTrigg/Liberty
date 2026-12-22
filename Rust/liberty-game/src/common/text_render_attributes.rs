use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static TEXT_RENDER_ATTRIBUTES_INITIAL: Rc<TextRenderAttributes> = TextRenderAttributes::initial_initial();
}

#[derive(Default)]
pub struct TextRenderAttributes {
    pub this: Weak<Self>,
    pub value: Cell<u32>,
}

impl TextRenderAttributes {
    pub const COLOR_BITS: u32 = 4294967040;
    pub const FACE_BITS: u32 = 248;
    pub const BOLD_BIT: u32 = 1;
    pub const ITALIC_BIT: u32 = 2;
    pub const UNDERLINE_BIT: u32 = 4;
    fn initial_initial() -> Rc<TextRenderAttributes> {
        TextRenderAttributes::new_new_flags_new_color(0, 0xFFFFFF)
    }
    pub fn initial() -> Rc<TextRenderAttributes> {
        TEXT_RENDER_ATTRIBUTES_INITIAL.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            value: Cell::new(Default::default()),
        })
    }
    pub fn new_new_flags_new_color(new_flags: u8, new_color: u32) -> Rc<Self> {
        let attributes = TextRenderAttributes::new();
        attributes.set_flags(new_flags);
        attributes.set_color(new_color);
        attributes
    }
    pub fn new_bool_bool_bool_u8_u32(
        new_bold: bool,
        new_italic: bool,
        new_underline: bool,
        new_face: u8,
        new_color: u32,
    ) -> Rc<Self> {
        let attributes = TextRenderAttributes::new();
        attributes.set_bold(if new_bold { 1 } else { 0 });
        attributes.set_italic(if new_italic { 1 } else { 0 });
        attributes.set_underline(if new_underline { 1 } else { 0 });
        attributes.set_face(new_face);
        attributes.set_color(new_color);
        attributes
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_bold_bool(&self, new_bold: bool) {
        self.set_bold(if new_bold { 1 } else { 0 });
    }
    pub fn set_italic_bool(&self, new_italic: bool) {
        self.set_italic(if new_italic { 1 } else { 0 });
    }
    pub fn set_underline_bool(&self, new_underline: bool) {
        self.set_underline(if new_underline { 1 } else { 0 });
    }
    pub fn flags(&self) -> u8 {
        self.value.get() as u8
    }
    pub fn set_flags(&self, value: u8) {
        self.value.set((self.value.get() & !0xFFu32) | value as u32);
    }
    pub fn color(&self) -> u32 {
        self.value.get() >> 8
    }
    pub fn set_color(&self, value: u32) {
        self.value
            .set((self.value.get() & 0xFFu32) | ((value & 0xFFFFFFu32) << 8));
    }
    pub fn bold(&self) -> u8 {
        (self.value.get() & 0x1) as u8
    }
    pub fn set_bold(&self, value: u8) {
        self.value
            .set((self.value.get() & !0x1u32) | (value as u32 & 0x1u32));
    }
    pub fn italic(&self) -> u8 {
        ((self.value.get() >> 1) & 0x1) as u8
    }
    pub fn set_italic(&self, value: u8) {
        self.value
            .set((self.value.get() & !0x2u32) | ((value as u32 & 0x1u32) << 1));
    }
    pub fn underline(&self) -> u8 {
        ((self.value.get() >> 2) & 0x1) as u8
    }
    pub fn set_underline(&self, value: u8) {
        self.value
            .set((self.value.get() & !0x4u32) | ((value as u32 & 0x1u32) << 2));
    }
    pub fn face(&self) -> u8 {
        ((self.value.get() >> 3) & 0x1F) as u8
    }
    pub fn set_face(&self, value: u8) {
        self.value
            .set((self.value.get() & !0xF8u32) | ((value as u32 & 0x1Fu32) << 3));
    }
    pub fn r(&self) -> u8 {
        (self.value.get() >> 8) as u8
    }
    pub fn set_r(&self, value: u8) {
        self.value
            .set((self.value.get() & !0xFF00u32) | ((value as u32) << 8));
    }
    pub fn g(&self) -> u8 {
        (self.value.get() >> 16) as u8
    }
    pub fn set_g(&self, value: u8) {
        self.value
            .set((self.value.get() & !0xFF0000u32) | ((value as u32) << 16));
    }
    pub fn b(&self) -> u8 {
        (self.value.get() >> 24) as u8
    }
    pub fn set_b(&self, value: u8) {
        self.value
            .set((self.value.get() & !0xFF000000u32) | ((value as u32) << 24));
    }
    pub fn duplicate(&self) -> Rc<TextRenderAttributes> {
        let copy = TextRenderAttributes::new();
        copy.value.set(self.value.get());
        copy
    }
    pub fn copy_from(&self, other: &Rc<TextRenderAttributes>) {
        self.value.set(other.value.get());
    }
}
