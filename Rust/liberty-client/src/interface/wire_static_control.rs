use crate::client_config::ClientConfig;
use crate::common::Rgba;
use crate::config_option::ConfigOption;
use crate::interface::ControlNotification;
use crate::interface::FrameSides;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::InterfaceSoundId;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WireControls;
use crate::interface::move_to_parent;
use crate::interface::request_text_tip;
use crate::interface::window_control_handle_message;
use crate::interface::window_control_move_to;
use crate::interface::window3_d_setup;
use crate::interface::window3_d_turn_to;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::StringId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct WireStaticControlBase {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub center: Cell<Transform>,
    pub mouse_over: Cell<bool>,
    pub highlight: Cell<bool>,
    pub down: Cell<bool>,
    pub white: Cell<bool>,
    pub selected: Cell<bool>,
    pub blink_over: Cell<bool>,
    pub show_disabled: Cell<bool>,
    pub flush: Cell<bool>,
    pub sound_name: RefCell<String>,
    pub color: Cell<Rgba>,
    pub has_color: Cell<bool>,
    pub interface_sound_id: Cell<InterfaceSoundId>,
    pub sides: Cell<FrameSides>,
}

impl WireStaticControlBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            base: WindowControlBase::new(),
            center: Cell::new(Transform::identity()),
            mouse_over: Cell::new(false),
            highlight: Cell::new(false),
            down: Cell::new(false),
            white: Cell::new(false),
            selected: Cell::new(false),
            blink_over: Cell::new(true),
            show_disabled: Cell::new(false),
            flush: Cell::new(false),
            sound_name: RefCell::new(String::new()),
            color: Cell::new(Rgba::new()),
            has_color: Cell::new(false),
            interface_sound_id: Cell::new(InterfaceSoundId::default()),
            sides: Cell::new(FrameSides::default()),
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

impl Default for WireStaticControlBase {
    fn default() -> Self {
        Self::new()
    }
}

fn set_center<This: WireStaticControl + ?Sized>(this: &This, translation: Vector) {
    let center = &this.wire_static_control_base().center;
    center.set(Transform::new(center.get().orientation, translation));
}

pub trait WireStaticControl: WindowControl {
    fn wire_static_control_base(&self) -> &WireStaticControlBase;
    fn wire_static_control_rc(&self) -> Rc<dyn WireStaticControl>;
    fn initialize(
        &self,
        position: Vector,
        size: Vector,
        white: bool,
        tool_tip: StringId,
        sides: Option<FrameSides>,
    ) {
        let base = self.wire_static_control_base();
        base.sides.set(sides.unwrap_or(FrameSides::all()));
        base.base.offset.set(position);
        set_center(self, self.get_position());
        base.base.size.set(size.into());
        base.white.set(white);
        base.base.tool_tip.set(tool_tip);
    }
}

pub fn wire_static_control_hit_test<This: WireStaticControl + ?Sized>(
    _this: &This,
    _mouse: Vector,
) -> bool {
    false
}

pub fn wire_static_control_draw<This: WireStaticControl + ?Sized>(this: &This) {
    let base = this.wire_static_control_base();
    let window = this.window3_d_base();
    if !ClientConfig::is_option_on(ConfigOption::Interface)
        || !ClientConfig::is_option_on(ConfigOption::NeuroNet)
    {
        return;
    }
    if !window.visible.get() {
        return;
    }
    if !base.show_disabled.get() && !window.active.get() {
        return;
    }
    this.draw_own();

    let was_selected = base.selected.get();
    let mut line_color = if !window.active.get() {
        base.down.set(false);
        base.selected.set(false);
        Rgba {
            r: 128,
            g: 128,
            b: 128,
            a: 255,
        }
    } else if was_selected || base.down.get() {
        Rgba {
            r: 255,
            g: 255,
            b: 0,
            a: 255,
        }
    } else if base.highlight.get() || (base.mouse_over.get() && base.blink_over.get()) {
        InterfaceColors::blink()
    } else {
        InterfaceColors::light_blue()
    };
    if base.white.get() {
        line_color = Rgba {
            r: 255,
            g: 255,
            b: 255,
            a: 255,
        };
    }
    if base.has_color.get() {
        line_color = base.color.get();
    }

    let position = this.get_position();
    set_center(this, position);
    let inner = WireControls::pack_color(line_color.a, line_color.r, line_color.g, line_color.b);
    let outer = WireControls::pack_color(0, line_color.r, line_color.g, line_color.b);

    let size = base.base.size.get();
    let lower_left = Vector::new(-size.x, -size.y, -size.z);
    let lower_right = Vector::new(size.x, -size.y, -size.z);
    let upper_right = Vector::new(size.x, size.y, -size.z);
    let upper_left = Vector::new(-size.x, size.y, -size.z);
    let sides = base.sides.get();
    for (shown, from, end) in [
        (sides.bottom, lower_left, lower_right),
        (sides.right, lower_right, upper_right),
        (sides.top, upper_right, upper_left),
        (sides.left, upper_left, lower_left),
    ] {
        if shown {
            WireControls::lines().add(
                from + position,
                end + position,
                inner,
                outer,
                WireControls::FRAME_LINE_WIDTH,
            );
        }
    }

    base.selected.set(was_selected);
    if base.flush.get() {
        WireControls::flush();
        WireControls::begin();
    }
}

pub fn wire_static_control_move_to<This: WireStaticControl + ?Sized>(
    this: &This,
    position: Vector,
) {
    this.window_control_base().hardpoint_found.set(true);
    window_control_move_to(this, position + this.get_hardpoint_position());
    set_center(
        this,
        this.window_control_base().offset.get() + this.window3_d_base().transform.get().translation,
    );
}

pub fn wire_static_control_turn_to<This: WireStaticControl + ?Sized>(
    this: &This,
    orientation: Matrix3,
) {
    this.window_control_base().hardpoint_found.set(true);
    let frame_orientation = orientation * this.get_hardpoint_orientation();
    window3_d_turn_to(this, frame_orientation);
    let center = &this.wire_static_control_base().center;
    center.set(Transform::new(frame_orientation, center.get().translation));
}

pub fn wire_static_control_set_draw_disabled<This: WireStaticControl + ?Sized>(
    this: &This,
    draw_disabled: bool,
) {
    this.wire_static_control_base()
        .show_disabled
        .set(draw_disabled);
}

pub fn wire_static_control_set_custom_color<This: WireStaticControl + ?Sized>(
    this: &This,
    color: Rgba,
    r#use: bool,
) {
    this.wire_static_control_base().color.set(color);
    this.wire_static_control_base().has_color.set(r#use);
}

pub fn wire_static_control_set_selected<This: WireStaticControl + ?Sized>(
    this: &This,
    selected: bool,
) {
    this.wire_static_control_base().selected.set(selected);
}

pub fn wire_static_control_handle_message<This: WireStaticControl + ?Sized>(
    this: &This,
    message: ControlNotification,
    sender: Option<&Rc<dyn WindowControl>>,
    value: i32,
) -> bool {
    match message {
        ControlNotification::MouseEnter => {
            this.wire_static_control_base().highlight.set(true);
            false
        }
        ControlNotification::MouseLeave => {
            this.wire_static_control_base().highlight.set(false);
            false
        }
        _ => window_control_handle_message(this, message, sender, value),
    }
}

pub fn wire_static_control_show_tool_tip<This: WireStaticControl + ?Sized>(this: &This) {
    let base = this.wire_static_control_base();
    request_text_tip(
        base.base.tool_tip.get(),
        UserCommand::None,
        base.center.get().translation,
        base.base.size.get().into(),
    );
}

pub fn wire_static_control_setup<This: WireStaticControl + ?Sized>(
    this: &This,
    parent: Option<&Rc<dyn Window3D>>,
    setup: Option<&Rc<dyn IWindowSetup>>,
) -> bool {
    window3_d_setup(this, parent, setup);
    move_to_parent(this);
    true
}

impl LinkTree<dyn Window3D> for WireStaticControlBase {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for WireStaticControlBase {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::window_control_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        wire_static_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        wire_static_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        wire_static_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        wire_static_control_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::window_control_on_mouse_button(self, mouse_event)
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
        wire_static_control_draw(self)
    }
}

impl WindowControl for WireStaticControlBase {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn show_tool_tip(&self) {
        wire_static_control_show_tool_tip(self)
    }
    fn set_draw_disabled(&self, draw_disabled: bool) {
        wire_static_control_set_draw_disabled(self, draw_disabled)
    }
    fn set_custom_color(&self, color: Rgba, r#use: bool) {
        wire_static_control_set_custom_color(self, color, r#use)
    }
    fn set_selected(&self, selected: bool) {
        wire_static_control_set_selected(self, selected)
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        wire_static_control_handle_message(self, message, sender, value)
    }
}

impl WireStaticControl for WireStaticControlBase {
    fn wire_static_control_base(&self) -> &WireStaticControlBase {
        self
    }
    fn wire_static_control_rc(&self) -> Rc<dyn WireStaticControl> {
        self.rc()
    }
}

impl IDataViewOwner for WireStaticControlBase {}
