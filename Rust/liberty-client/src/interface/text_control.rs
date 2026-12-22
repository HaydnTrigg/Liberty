use crate::client_config::ClientConfig;
use crate::common::DisplayManager;
use crate::common::Font;
use crate::common::FrameTiming;
use crate::common::GlCapability;
use crate::common::IFont;
use crate::common::OpenGl;
use crate::common::Rgba;
use crate::common::ScreenPoint;
use crate::common::TextAlignment;
use crate::common::TextBlock;
use crate::common::TextBox;
use crate::common::WString;
use crate::config_option::ConfigOption;
use crate::interface::ControlNotification;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::IniWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::MouseRay;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowEventType;
use crate::interface::WindowManager;
use crate::interface::WindowSize;
use crate::interface::move_to_parent;
use crate::interface::parent_hardpoint;
use crate::interface::request_text_tip;
use crate::interface::window_control_delete;
use crate::interface::window_control_move_to;
use crate::interface::window3_d_turn_to;
use crate::interface::window3_d_update;
use crate::interface::window3_d_update_disabled;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::StringId;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy)]
pub struct TextSpec<'a> {
    pub font: Option<&'a str>,
    pub position: Vector,
    pub hardpoint: Option<&'a str>,
    pub width: f32,
    pub height: f32,
    pub ids: StringId,
    pub justification: TextAlignment,
    pub tool_tip: StringId,
}

thread_local! {
    static TEXT_CONTROL_TYPING_COUNT: Cell<i32> = Cell::new(Default::default());
}

pub struct TextControlBase {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub width: Cell<f32>,
    pub height: Cell<f32>,
    pub block: RefCell<Option<Rc<TextBlock>>>,
    pub tool_tip_ids: Cell<StringId>,
    pub color: Cell<Rgba>,
    pub cut_left: Cell<f32>,
    pub cut_right: Cell<f32>,
    pub highlight: Cell<bool>,
    pub justification: Cell<TextAlignment>,
    pub clickable: Cell<bool>,
    pub custom_color: Cell<bool>,
    pub custom_rgba: Cell<Rgba>,
    pub typing: Cell<bool>,
    pub typed_chars: Cell<i32>,
    pub type_time: Cell<f32>,
    pub type_interval: Cell<f32>,
    pub full_text: Rc<WString>,
    pub top_left: Cell<bool>,
    pub blinking: Cell<bool>,
    pub blink_state: Cell<bool>,
    pub blink_time: Cell<f32>,
    pub mouse_blink: Cell<bool>,
    pub blink_on_color: Cell<Rgba>,
    pub blink_off_color: Cell<Rgba>,
    pub typing_sound: Cell<bool>,
    pub cached_position: Cell<ScreenPoint>,
    pub cached_valid: Cell<bool>,
    pub keeps_place: Cell<bool>,
    pub cached_width: Cell<i32>,
    pub captured: Cell<bool>,
}

impl TextControlBase {
    pub fn typing_count() -> i32 {
        TEXT_CONTROL_TYPING_COUNT.with(Cell::get)
    }
    pub fn set_typing_count(value: i32) {
        TEXT_CONTROL_TYPING_COUNT.with(|cell| cell.set(value));
    }
    pub const MAX_TYPED_CHARS: i32 = 1023;
    pub fn new() -> Self {
        if Self::typing_count() < 0 {
            Self::set_typing_count(0);
        }
        Self {
            this: Weak::new(),
            base: WindowControlBase::new(),
            width: Cell::new(0.0),
            height: Cell::new(0.0),
            block: RefCell::new(Some(TextBlock::new())),
            tool_tip_ids: Cell::new(StringId::None),
            color: Cell::new(Rgba {
                a: 255,
                ..InterfaceColors::light_blue()
            }),
            cut_left: Cell::new(0.0),
            cut_right: Cell::new(0.0),
            highlight: Cell::new(false),
            justification: Cell::new(TextAlignment::default()),
            clickable: Cell::new(false),
            custom_color: Cell::new(false),
            custom_rgba: Cell::new(Rgba::new()),
            typing: Cell::new(false),
            typed_chars: Cell::new(1),
            type_time: Cell::new(0.0),
            type_interval: Cell::new(0.05),
            full_text: WString::new(),
            top_left: Cell::new(false),
            blinking: Cell::new(false),
            blink_state: Cell::new(false),
            blink_time: Cell::new(0.0),
            mouse_blink: Cell::new(true),
            blink_on_color: Cell::new(Rgba::new()),
            blink_off_color: Cell::new(Rgba::new()),
            typing_sound: Cell::new(false),
            cached_position: Cell::new(ScreenPoint::default()),
            cached_valid: Cell::new(false),
            keeps_place: Cell::new(false),
            cached_width: Cell::new(0),
            captured: Cell::new(false),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Default for TextControlBase {
    fn default() -> Self {
        Self::new()
    }
}

fn typed_text(text: &str, count: i32) -> &str {
    let mut units = 0;
    for (index, character) in text.char_indices() {
        units += character.len_utf16() as i32;
        if units > count {
            return &text[..index];
        }
    }
    text
}

fn text_origin<This: TextControl + ?Sized>(this: &This) -> Vector {
    let base = this.text_control_base();
    let mut position = this.get_hardpoint_position();
    if !base.top_left.get() {
        position.x -= base.width.get() * 0.5;
        position.y += base.height.get() * 0.5;
    }
    position
}

pub trait TextControl: WindowControl {
    fn text_control_base(&self) -> &TextControlBase;
    fn text_control_rc(&self) -> Rc<dyn TextControl>;
    fn get_half_size(&self, half: &mut Vector) {
        let base = self.text_control_base();
        *half = Vector::new(base.width.get() * 0.5, base.height.get() * 0.5, 0.0);
    }
    fn block(&self) -> Rc<TextBlock> {
        self.text_control_base()
            .block
            .borrow()
            .clone()
            .expect("The control has no text block.")
    }
    fn stop_typing(&self) {
        let base = self.text_control_base();
        if base.typing_sound.get() {
            base.typing_sound.set(false);
            TextControlBase::set_typing_count(TextControlBase::typing_count() - 1);
            if TextControlBase::typing_count() <= 0 {
                InterfaceSound::stop(InterfaceSoundId::Typing);
            }
            let full_text = base.full_text.value.borrow().clone();
            self.set_text(full_text.as_deref());
        }
    }
    fn initialize(&self, spec: TextSpec<'_>, top_left: bool) {
        let TextSpec {
            font,
            position,
            hardpoint,
            width,
            height,
            ids,
            justification,
            tool_tip,
        } = spec;
        let text = self.text_control_base();
        let base = self.window_control_base();
        text.top_left.set(top_left);
        if font.is_some() {
            self.set_font_nickname(font);
        }
        base.offset.set(position);

        if let Some(hardpoint) = hardpoint {
            *base.hardpoint.borrow_mut() = hardpoint.to_string();
            base.hardpoint_transform
                .set(parent_hardpoint(self, Some(hardpoint)));
        }

        text.width.set(width);
        text.height.set(height);
        self.set_text_ids(ids);
        text.justification.set(justification);
        text.tool_tip_ids.set(tool_tip);
    }
    fn get_text(&self) -> Option<String> {
        self.block().text.value.borrow().clone()
    }
    fn set_text(&self, text: Option<&str>) {
        let block = self.block();
        block.set_size(self.text_control_base().width.get(), self.get_position().z);
        block.set_text(text);
    }
    fn set_text_ascii(&self, text: &str) {
        let block = self.block();
        block.set_size(self.text_control_base().width.get(), self.get_position().z);
        block.set_number(text);
    }
    fn set_block_text_block(&self, block: Option<Rc<TextBlock>>) {
        *self.text_control_base().block.borrow_mut() = block;
    }
    fn set_text_ids(&self, ids: StringId) {
        if ids != StringId::None {
            let text = WString::new();
            WString::assign_resource(&text, ids);
            let value = text.value.borrow().clone();
            self.set_text(value.as_deref());
        } else {
            self.set_text(Some(""));
        }
    }
    fn set_font(&self, font: Option<&Rc<dyn IFont>>) {
        self.block().set_font(font.cloned());
    }
    fn set_font_nickname(&self, nickname: Option<&str>) {
        if let Some(font) = Font::find_font(nickname) {
            self.block().set_font(Some(font));
        }
    }
    fn place_box(&self, r#box: &Rc<TextBox>, position: Vector, extent: ScreenPoint) {
        let base = self.text_control_base();
        if base.keeps_place.get() {
            if base.cached_width.get() != DisplayManager::screen_width() {
                base.cached_valid.set(false);
            }
            if !base.cached_valid.get() {
                base.cached_valid.set(true);
                let mut cached = Font::to_screen(position);
                cached.x += (extent.x - self.block().get_size().width as f32) * 0.5;
                base.cached_position.set(cached);
                base.cached_width.set(DisplayManager::screen_width());
            }
            r#box.x.set(base.cached_position.get().x);
            r#box.y.set(base.cached_position.get().y);
            r#box.horizontal_align.set(TextAlignment::Near);
        } else {
            r#box.horizontal_align.set(base.justification.get());
            let screen_position = Font::to_screen(position);
            r#box.x.set(screen_position.x);
            r#box.y.set(screen_position.y);
        }
    }
    fn keep_place(&self, keep: bool, reset: bool) {
        self.text_control_base().keeps_place.set(keep);
        if reset {
            self.text_control_base().cached_valid.set(false);
        }
    }
    fn set_blink(&self, blinking: bool) {
        self.text_control_base().blinking.set(blinking);
        if blinking {
            self.text_control_base().custom_color.set(true);
        }
    }
    fn type_out(&self, milliseconds: u32) {
        self.stop_typing();
        let base = self.text_control_base();
        base.typed_chars.set(1);
        base.type_time.set(0.0);
        base.full_text.clear();
        base.typing.set(true);
        base.type_interval.set(milliseconds as f32 * 0.001);
    }
    fn set_cut(&self, left: f32, right: f32) {
        self.text_control_base().cut_left.set(left);
        self.text_control_base().cut_right.set(right);
    }
    fn set_width(&self, width: f32) {
        self.text_control_base().width.set(width);
        self.block().set_size(width, self.get_position().z);
    }
    fn set_max_lines(&self, count: u32) {
        self.block().max_lines.set(count);
    }
}

pub fn text_control_delete<This: TextControl + ?Sized>(this: &This) {
    this.stop_typing();
    let base = this.text_control_base();
    let block = this.block();
    block.clear();
    block.delete();
    *base.block.borrow_mut() = None;
    if base.captured.get() {
        WindowManager::release_capture(Some(&this.window3_d_rc()));
    }
    base.full_text.delete();
    window_control_delete(this);
}

pub fn text_control_setup<This: TextControl + ?Sized>(
    this: &This,
    parent: Option<&Rc<dyn Window3D>>,
    setup: Option<&Rc<dyn IWindowSetup>>,
) -> bool {
    this.setup_own(parent);

    if let Some(setup) = IniWindowSetup::from_setup(setup) {
        let text = this.text_control_base();
        let base = this.window_control_base();
        let mut ini = setup.reader();
        while ini.read_value() {
            if ini.is_value("font") {
                this.set_font_nickname(Some(&ini.value()));
            } else if ini.is_value("offset") {
                base.offset.set(ini.get_vector());
            } else if ini.is_value("hardpoint") {
                base.hardpoint_transform
                    .set(parent_hardpoint(this, Some(&ini.value())));
            } else if ini.is_value("width") {
                text.width.set(ini.get_number(0) as f32);
            } else if ini.is_value("height") {
                text.height.set(ini.get_number(0) as f32);
            } else if ini.is_value("stringID") {
                this.set_text_ids(StringId(
                    FloatConversion::double_to_long(ini.get_number(0)) as u32
                ));
            } else if ini.is_value("justification") {
                text.justification
                    .set(TextAlignment(FloatConversion::double_to_int(
                        ini.get_number(0),
                    )));
            } else if ini.is_value("tooltip") {
                text.tool_tip_ids.set(StringId(
                    FloatConversion::double_to_int(ini.get_number(0)) as u32
                ));
            }
        }
    }

    move_to_parent(this);
    true
}

pub fn text_control_hit_test<This: TextControl + ?Sized>(this: &This, mouse: Vector) -> bool {
    let base = this.text_control_base();
    if base.tool_tip_ids.get() == StringId::None && !base.clickable.get() {
        return false;
    }

    let mut half_size = Vector::default();
    this.get_half_size(&mut half_size);
    let mut center = this.get_position();
    center.x += half_size.x;
    center.y -= half_size.y;
    if !WindowSize::from(half_size).hit(Transform::from_translation(center), mouse) {
        return false;
    }

    if base.tool_tip_ids.get() != StringId::None {
        request_text_tip(
            base.tool_tip_ids.get(),
            UserCommand::None,
            center,
            half_size,
        );
    }

    this.notify_parent(ControlNotification::TextMouseOver, 0);
    true
}

pub fn text_control_draw<This: TextControl + ?Sized>(this: &This) {
    if !ClientConfig::is_option_on(ConfigOption::Interface)
        || !ClientConfig::is_option_on(ConfigOption::NeuroNet)
        || !ClientConfig::is_option_on(ConfigOption::DrawTextControls)
    {
        return;
    }
    this.draw_own();

    let base = this.text_control_base();
    if base.typing.get() {
        if base.full_text.empty() {
            base.full_text.copy_from_text(this.get_text().as_deref());
        }
        if !base.full_text.empty() {
            if base.typed_chars.get() > TextControlBase::MAX_TYPED_CHARS {
                base.typed_chars.set(TextControlBase::MAX_TYPED_CHARS);
                base.typing.set(false);
                this.stop_typing();
            }
            let typed = base.full_text.required_text();
            this.set_text(Some(typed_text(&typed, base.typed_chars.get())));
        }
    }

    let position = this.get_position();
    this.block().set_size(base.width.get(), position.z);
    if this.block().get_line_count() == 0 {
        return;
    }
    if this.block().font.borrow().is_none() {
        this.set_font(Font::find_font(Some("Normal")).as_ref());
    }

    if this.block().font.borrow().is_some() {
        if -position.z < 0.001 {
            return;
        }

        if base.custom_color.get() {
            Font::set_color(base.custom_rgba.get());
        } else if base.highlight.get() {
            Font::set_color(InterfaceColors::yellow());
        } else if !this.window3_d_base().active.get() {
            Font::set_color(Rgba {
                r: 128,
                g: 128,
                b: 128,
                a: 255,
            });
        } else {
            Font::set_color(base.color.get());
            if base.clickable.get() {
                let mut ray = Vector::default();
                MouseRay::direction(&mut ray);
                if this.hit_test(ray) && base.mouse_blink.get() {
                    Font::set_color(InterfaceColors::blink());
                }
            }
        }

        this.block().get_line_count();

        let extent = Font::size_to_screen(base.width.get(), base.height.get(), position.z);
        let text_box = TextBox::new();
        text_box.width.set(extent.x);
        text_box.height.set(extent.y);
        text_box.vertical_align.set(TextAlignment::Near);
        this.place_box(&text_box, position, extent);
        text_box.draw_text(
            Some(&this.block()),
            base.cut_left.get(),
            base.cut_right.get(),
        );
    }
    OpenGl::disable(GlCapability::DepthTest);
}

pub fn text_control_on_mouse_button<This: TextControl + ?Sized>(
    this: &This,
    mouse_event: &Rc<WindowEvent>,
) -> bool {
    let base = this.text_control_base();
    if !base.clickable.get() {
        return false;
    }

    let left = mouse_event.key.get() == KeyMap::KEY_BUTTON0;
    let event_type = mouse_event.r#type.get();
    if left && event_type == WindowEventType::DoubleClicked {
        this.notify_parent(ControlNotification::DoubleClicked, 0);
    }

    if base.captured.get() {
        base.captured.set(false);
        WindowManager::release_capture(Some(&this.window3_d_rc()));
        if left && event_type == WindowEventType::Released {
            this.notify_parent(ControlNotification::Clicked, 0);
            return true;
        }
    }

    if left && event_type != WindowEventType::Released {
        base.captured.set(true);
        WindowManager::set_capture_window3_d(this.window3_d_rc());
        return true;
    }
    false
}

pub fn text_control_move_to<This: TextControl + ?Sized>(this: &This, position: Vector) {
    this.window_control_base().hardpoint_found.set(true);
    window_control_move_to(this, text_origin(this) + position);
    let width = this.text_control_base().width.get();
    if width > 0.0 {
        this.block().set_size(width, this.get_position().z);
    }
}

pub fn text_control_turn_to<This: TextControl + ?Sized>(this: &This, orientation: Matrix3) {
    this.window_control_base().hardpoint_found.set(true);
    window3_d_turn_to(this, orientation * this.get_hardpoint_orientation());
}

pub fn text_control_update_disabled<This: TextControl + ?Sized>(this: &This) {
    window3_d_update_disabled(this);
    this.stop_typing();
}

pub fn text_control_update<This: TextControl + ?Sized>(this: &This) {
    window3_d_update(this);

    let base = this.text_control_base();
    let visible = this.window3_d_base().visible.get();
    if base.typing.get()
        && !this.block().lines.borrow().is_empty()
        && visible
        && !FrameTiming::is_game_suspended()
    {
        if base.full_text.empty() {
            base.full_text.copy_from_text(this.get_text().as_deref());
        }
        if !base.full_text.empty() {
            if base.type_time.get() == 0.0 {
                InterfaceSound::play_looped(InterfaceSoundId::Typing);
                if !base.typing_sound.get() {
                    base.typing_sound.set(true);
                    TextControlBase::set_typing_count(TextControlBase::typing_count() + 1);
                }
            }
            base.type_time
                .set((base.type_time.get() as f64 + FrameTiming::get_delta()) as f32);
            let length = base.full_text.length() as i32;
            while base.type_time.get() > base.type_interval.get() {
                base.type_time
                    .set(base.type_time.get() - base.type_interval.get());
                base.typed_chars.set(base.typed_chars.get() + 1);
                if base.typed_chars.get() >= length {
                    base.typing.set(false);
                    this.stop_typing();
                }
            }
        }
    } else if base.typing_sound.get() && (!visible || this.block().lines.borrow().is_empty()) {
        this.stop_typing();
    }

    if base.blinking.get() {
        base.blink_time
            .set((base.blink_time.get() as f64 + FrameTiming::get_delta()) as f32);
        while base.blink_time.get() > 1.0 {
            base.blink_time.set(base.blink_time.get() - 1.0);
            base.blink_state.set(!base.blink_state.get());
        }
        base.custom_rgba.set(if base.blink_state.get() {
            base.blink_on_color.get()
        } else {
            base.blink_off_color.get()
        });
    }
}

pub fn text_control_set_model_offset<This: TextControl + ?Sized>(this: &This, offset: Vector) {
    this.window_control_base().offset.set(offset);
    if this.window_control_base().object.instance().is_some() {
        window_control_move_to(this, text_origin(this) + offset);
    }
}

pub fn text_control_set_custom_color<This: TextControl + ?Sized>(
    this: &This,
    color: Rgba,
    r#use: bool,
) {
    this.text_control_base().custom_rgba.set(color);
    this.text_control_base().custom_color.set(r#use);
}

pub fn text_control_set_selected<This: TextControl + ?Sized>(this: &This, selected: bool) {
    this.text_control_base().highlight.set(selected);
}

pub fn text_control_set_clickable<This: TextControl + ?Sized>(this: &This, clickable: bool) {
    this.text_control_base().clickable.set(clickable);
}

pub fn text_control_replace_text_ids<This: TextControl + ?Sized>(this: &This, ids: StringId) {
    this.set_text_ids(ids);
    this.text_control_base().full_text.clear();
}

pub fn text_control_replace_text<This: TextControl + ?Sized>(this: &This, text: Option<&str>) {
    this.set_text(text);
    this.text_control_base().full_text.clear();
}

impl LinkTree<dyn Window3D> for TextControlBase {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for TextControlBase {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        text_control_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        text_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        text_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        text_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        text_control_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        text_control_update(self)
    }
    fn update_disabled(&self) {
        text_control_update_disabled(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        text_control_on_mouse_button(self, mouse_event)
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        crate::interface::window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        text_control_draw(self)
    }
}

impl WindowControl for TextControlBase {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn set_model_offset(&self, offset: Vector) {
        text_control_set_model_offset(self, offset)
    }
    fn replace_text(&self, text: Option<&str>) {
        text_control_replace_text(self, text)
    }
    fn replace_text_ids(&self, ids: StringId) {
        text_control_replace_text_ids(self, ids)
    }
    fn set_clickable(&self, clickable: bool) {
        text_control_set_clickable(self, clickable)
    }
    fn set_custom_color(&self, color: Rgba, r#use: bool) {
        text_control_set_custom_color(self, color, r#use)
    }
    fn set_selected(&self, selected: bool) {
        text_control_set_selected(self, selected)
    }
}

impl TextControl for TextControlBase {
    fn text_control_base(&self) -> &TextControlBase {
        self
    }
    fn text_control_rc(&self) -> Rc<dyn TextControl> {
        self.rc()
    }
}

impl IDataViewOwner for TextControlBase {}
