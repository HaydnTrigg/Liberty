use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::Font;
use crate::common::Rgba;
use crate::common::TextAlignment;
use crate::common::TextBlock;
use crate::common::TextBox;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowManager;
use crate::interface::same_window;
use crate::interface::window3_d_delete;
use crate::interface::window3_d_on_close;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;

pub struct TextWindowBase {
    pub base: Window3DBase,
    pub text: Rc<TextBlock>,
    pub size: Cell<f32>,
    pub width: Cell<f32>,
    pub height: Cell<f32>,
    pub color: Cell<Rgba>,
    pub blink_color: Cell<Rgba>,
    pub back_color: Cell<Rgba>,
    pub horizontal_align: Cell<TextAlignment>,
}

impl TextWindowBase {
    pub const POPUP_TEXT_SIZE: f32 = 0.0011;
    pub const DEFAULT_TEXT_SIZE: f32 = 0.002;
    pub fn new() -> Self {
        Self {
            base: Window3DBase::new(),
            text: TextBlock::new(),
            size: Cell::new(0.0),
            width: Cell::new(0.0),
            height: Cell::new(0.0),
            color: Cell::new(Rgba::default()),
            blink_color: Cell::new(Rgba::default()),
            back_color: Cell::new(Rgba::default()),
            horizontal_align: Cell::new(TextAlignment::default()),
        }
    }
}

impl Default for TextWindowBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait TextWindow: Window3D {
    fn text_window_base(&self) -> &TextWindowBase;
    fn text_window_rc(&self) -> Rc<dyn TextWindow>;
    fn initialize(&self) {
        let base = self.text_window_base();
        base.horizontal_align.set(TextAlignment::Near);
        base.size.set(TextWindowBase::DEFAULT_TEXT_SIZE);
        base.color.set(InterfaceColors::light_blue());
        base.blink_color.set(InterfaceColors::yellow());
    }
    fn set_text(&self, text: Option<&str>) {
        text_window_set_text(self, text)
    }
    fn set_font(&self, nickname: Option<&str>, size: f32) {
        let base = self.text_window_base();
        base.text.set_font(Font::find_font(nickname));
        base.size.set(size);
    }
}

pub fn text_window_setup<This: TextWindow + ?Sized>(
    this: &This,
    parent: Option<&Rc<dyn Window3D>>,
    _setup: Option<&Rc<dyn IWindowSetup>>,
) -> bool {
    let window = this.window3_d_rc();
    WindowManager::set_parent(Some(&window), parent.cloned());
    WindowManager::open(Some(&window));
    let base = this.window3_d_base();
    base.is_closed.set(false);
    base.active.set(true);
    base.visible.set(true);
    this.initialize();
    this.text_window_base().width.set(0.1);
    this.text_window_base().height.set(0.1);
    true
}

pub fn text_window_hit_test<This: TextWindow + ?Sized>(this: &This, mouse: Vector) -> bool {
    let base = this.text_window_base();
    let translation = this.window3_d_base().transform.get().translation;
    let hit_point = mouse * (translation.z / mouse.z);
    let delta_x = hit_point.x - translation.x;
    if delta_x >= 0.0 && delta_x <= base.width.get() {
        let delta_y = translation.y - hit_point.y;
        if delta_y >= 0.0 && delta_y <= base.height.get() {
            return true;
        }
    }
    false
}

pub fn text_window_delete<This: TextWindow + ?Sized>(this: &This) {
    let base = this.text_window_base();
    base.text.clear();
    window3_d_on_close(this);
    base.text.delete();
    window3_d_delete(this);
}

pub fn text_window_on_close<This: TextWindow + ?Sized>(this: &This) {
    this.text_window_base().text.clear();
    window3_d_on_close(this);
}

pub fn text_window_set_text<This: TextWindow + ?Sized>(this: &This, text: Option<&str>) {
    this.text_window_base().text.set_text(text);
}

pub fn text_window_draw<This: TextWindow + ?Sized>(this: &This) {
    if !ClientConfig::is_option_on(ConfigOption::Interface) || !this.window3_d_base().visible.get()
    {
        return;
    }

    let base = this.text_window_base();
    let mouse_over = same_window(
        WindowManager::mouse_over().as_ref(),
        Some(&this.window3_d_rc()),
    );
    let blink = InterfaceColors::blink_color(base.blink_color.get());
    Font::set_color(if mouse_over { blink } else { base.color.get() });

    let position = this.window3_d_base().transform.get().translation;
    let extent = Font::size_to_screen(base.width.get(), base.height.get(), position.z);
    let screen_position = Font::to_screen(position);
    let text_box = TextBox::new();
    text_box.x.set(screen_position.x);
    text_box.y.set(screen_position.y);
    text_box.width.set(extent.x);
    text_box.height.set(extent.y);
    text_box.horizontal_align.set(base.horizontal_align.get());
    text_box.vertical_align.set(TextAlignment::Near);
    text_box.draw_text(Some(&base.text), 0.0, 0.0);
}
