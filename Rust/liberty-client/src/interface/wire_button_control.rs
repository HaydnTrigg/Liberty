use crate::common::ArchetypeClientIniSound;
use crate::common::Rgba;
use crate::common::Sound;
use crate::interface::ControlNotification;
use crate::interface::FrameSides;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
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
use crate::interface::WireStaticControl;
use crate::interface::WireStaticControlBase;
use crate::interface::parent_control;
use crate::interface::request_text_tip;
use crate::interface::window_control_delete;
use crate::interface::window3_d_update;
use crate::screens::ToolTip;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::IdString;
use liberty_game::common::StringId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy)]
pub struct WireButtonSpec<'a> {
    pub sound: Option<&'a str>,
    pub position: Vector,
    pub size: Vector,
    pub white: bool,
    pub tool_tip: StringId,
    pub command: UserCommand,
    pub sides: Option<FrameSides>,
}

pub struct WireButtonControlBase {
    pub this: Weak<Self>,
    pub base: WireStaticControlBase,
    pub pressed: Cell<bool>,
    pub double_click: Cell<bool>,
    pub enabled: Cell<bool>,
    pub command: Cell<UserCommand>,
}

impl WireButtonControlBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            base: WireStaticControlBase::new(),
            pressed: Cell::new(false),
            double_click: Cell::new(false),
            enabled: Cell::new(true),
            command: Cell::new(UserCommand::None),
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

impl Default for WireButtonControlBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait WireButtonControl: WireStaticControl {
    fn wire_button_control_base(&self) -> &WireButtonControlBase;
    fn wire_button_control_rc(&self) -> Rc<dyn WireButtonControl>;
    fn click(&self) {
        wire_button_control_click(self)
    }
    fn initialize_wire_button(&self, spec: WireButtonSpec<'_>) {
        let WireButtonSpec {
            sound,
            position,
            size,
            white,
            tool_tip,
            command,
            sides,
        } = spec;
        self.initialize(position, size, white, tool_tip, sides);
        self.wire_button_control_base().command.set(command);
        if let Some(sound) = sound.filter(|sound| !sound.is_empty()) {
            let base = self.wire_static_control_base();
            *base.sound_name.borrow_mut() = sound.to_string();
            base.interface_sound_id
                .set(InterfaceSound::find(Some(sound)));
        }
    }
    fn notify_enter(&self) {
        if self.window3_d_base().parent().is_some() {
            WindowManager::reset_blink();
            self.notify_parent(ControlNotification::MouseEnter, 0);
        }
    }
    fn notify_leave(&self) {
        self.notify_parent(ControlNotification::MouseLeave, 0);
    }
}

pub fn wire_button_control_delete<This: WireButtonControl + ?Sized>(this: &This) {
    if this.wire_button_control_base().pressed.get() {
        WindowManager::release_capture(Some(&this.window3_d_rc()));
    }
    window_control_delete(this);
}

pub fn wire_button_control_click<This: WireButtonControl + ?Sized>(this: &This) {
    let command = this.wire_button_control_base().command.get();
    if command != UserCommand::None {
        KeyMap::send_event(command, false);
        return;
    }
    this.notify_parent(ControlNotification::Clicked, 0);
}

pub fn wire_button_control_update<This: WireButtonControl + ?Sized>(this: &This) {
    window3_d_update(this);
    if !this.wire_button_control_base().pressed.get() {
        return;
    }

    let mut direction = Vector::default();
    MouseRay::pixel_direction(&mut direction);
    let down = &this.wire_static_control_base().down;
    if this.hit_test(direction) {
        if !down.get() {
            down.set(true);
            this.notify_enter();
        }
    } else if down.get() {
        down.set(false);
        this.notify_leave();
    }
}

pub fn wire_button_control_hit_test<This: WireButtonControl + ?Sized>(
    this: &This,
    mouse: Vector,
) -> bool {
    this.hit_test_own(mouse)
}

pub fn wire_button_control_on_mouse_enter<This: WireButtonControl + ?Sized>(
    this: &This,
    _mouse: Vector,
) {
    this.notify_enter();
    this.wire_static_control_base().mouse_over.set(true);
    if this.wire_button_control_base().enabled.get() {
        InterfaceSound::play_rollover();
    }
}

pub fn wire_button_control_on_mouse_leave<This: WireButtonControl + ?Sized>(
    this: &This,
    _mouse: Vector,
) {
    if this.window_control_base().tool_tip.get() != StringId::None {
        ToolTip::hide_window();
    }
    this.notify_leave();
    this.wire_static_control_base().mouse_over.set(false);
}

pub fn wire_button_control_on_mouse_button<This: WireButtonControl + ?Sized>(
    this: &This,
    mouse_event: &Rc<WindowEvent>,
) -> bool {
    let button = this.wire_button_control_base();
    let wire = this.wire_static_control_base();
    if !button.enabled.get() {
        return false;
    }

    if this.window3_d_base().parent().is_some()
        && WindowManager::has_capture()
        && let Some(modal) = parent_control(this)
        && !modal.window_control_base().has_capture.get()
    {
        return false;
    }

    let key = mouse_event.key.get();
    let event_type = mouse_event.r#type.get();
    if button.pressed.get() {
        if key != KeyMap::KEY_BUTTON0 || event_type != WindowEventType::Released {
            return false;
        }

        wire.down.set(false);
        button.pressed.set(false);
        WindowManager::release_capture(Some(&this.window3_d_rc()));

        let mut direction = Vector::default();
        MouseRay::direction(&mut direction);
        if this.hit_test(direction) {
            if wire.interface_sound_id.get() != InterfaceSoundId::None {
                InterfaceSound::play_or_restart(wire.interface_sound_id.get());
            } else {
                let sound_name = wire.sound_name.borrow().clone();
                Sound::play_once(
                    ArchetypeClientIniSound::find(IdString::new_name(Some(&sound_name))).as_ref(),
                    None,
                );
            }

            if !button.double_click.get() {
                this.click();
            } else if let Some(control) = parent_control(this)
                && !control.handle_message(
                    ControlNotification::DoubleClicked,
                    this.as_control().as_ref(),
                    0,
                )
            {
                control.handle_message(ControlNotification::Clicked, this.as_control().as_ref(), 0);
            }
        } else {
            this.notify_parent(ControlNotification::ReleasedOutside, 0);
            wire.mouse_over.set(false);
        }
        return true;
    }

    if key == KeyMap::KEY_BUTTON0
        && (event_type == WindowEventType::Pressed || event_type == WindowEventType::DoubleClicked)
    {
        button
            .double_click
            .set(event_type == WindowEventType::DoubleClicked);
        wire.down.set(true);
        button.pressed.set(true);
        this.notify_enter();
        WindowManager::set_capture_window3_d(this.window3_d_rc());
        return true;
    }
    false
}

pub fn wire_button_control_show_tool_tip<This: WireButtonControl + ?Sized>(this: &This) {
    let base = this.wire_static_control_base();
    request_text_tip(
        base.base.tool_tip.get(),
        this.wire_button_control_base().command.get(),
        base.center.get().translation,
        base.base.size.get().into(),
    );
}

impl LinkTree<dyn Window3D> for WireButtonControlBase {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for WireButtonControlBase {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        wire_button_control_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        wire_button_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::interface::wire_static_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::wire_static_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        crate::interface::wire_static_control_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        wire_button_control_update(self)
    }
    fn on_mouse_enter(&self, mouse: Vector) {
        wire_button_control_on_mouse_enter(self, mouse)
    }
    fn on_mouse_leave(&self, mouse: Vector) {
        wire_button_control_on_mouse_leave(self, mouse)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        wire_button_control_on_mouse_button(self, mouse_event)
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
        crate::interface::wire_static_control_draw(self)
    }
}

impl WindowControl for WireButtonControlBase {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn show_tool_tip(&self) {
        wire_button_control_show_tool_tip(self)
    }
    fn set_draw_disabled(&self, draw_disabled: bool) {
        crate::interface::wire_static_control_set_draw_disabled(self, draw_disabled)
    }
    fn set_custom_color(&self, color: Rgba, r#use: bool) {
        crate::interface::wire_static_control_set_custom_color(self, color, r#use)
    }
    fn set_selected(&self, selected: bool) {
        crate::interface::wire_static_control_set_selected(self, selected)
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        crate::interface::wire_static_control_handle_message(self, message, sender, value)
    }
}

impl WireStaticControl for WireButtonControlBase {
    fn wire_static_control_base(&self) -> &WireStaticControlBase {
        &self.base
    }
    fn wire_static_control_rc(&self) -> Rc<dyn WireStaticControl> {
        self.rc()
    }
}

impl WireButtonControl for WireButtonControlBase {
    fn wire_button_control_base(&self) -> &WireButtonControlBase {
        self
    }
    fn wire_button_control_rc(&self) -> Rc<dyn WireButtonControl> {
        self.rc()
    }
}

impl IDataViewOwner for WireButtonControlBase {}
