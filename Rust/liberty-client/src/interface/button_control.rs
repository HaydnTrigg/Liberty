use crate::client_config::ClientConfig;
use crate::common::ArchetypeClientIniSound;
use crate::common::FrameTiming;
use crate::common::GlCapability;
use crate::common::ObjectHandle;
use crate::common::OpenGl;
use crate::common::Rgba;
use crate::common::Sound;
use crate::common::Wireframe;
use crate::config_option::ConfigOption;
use crate::flight::HudTarget;
use crate::interface::ButtonIcon;
use crate::interface::ButtonIcons;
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
use crate::interface::ToggleButtonControl;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowEventType;
use crate::interface::WindowManager;
use crate::interface::move_to_parent;
use crate::interface::parent_control;
use crate::interface::parent_hardpoint;
use crate::interface::request_text_tip;
use crate::interface::turned_angle;
use crate::interface::window_control_delete;
use crate::interface::window_control_handle_message;
use crate::interface::window_control_move_to;
use crate::interface::window3d_turn_to;
use crate::screens::ToolTip;
use glam::{Mat3, Vec3};
use liberty_engine::cameras::IRenderCamera;
use liberty_game::common::IdString;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::OrientationMatrices;
use liberty_game::common::StringId;
use liberty_platform::FloatConversion;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy)]
pub struct ButtonSpec<'a> {
    pub model: Option<&'a str>,
    pub toggled_model: Option<&'a str>,
    pub sound: Option<&'a str>,
    pub event_name: Option<&'a str>,
    pub offset: Vec3,
    pub hardpoint: Option<&'a str>,
    pub size: Vec3,
    pub no_mesh_render: bool,
    pub no_color_change: bool,
    pub tool_tip: StringId,
    pub toggled_tool_tip: StringId,
}

pub struct ButtonControlBase {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub second_tool_tip: Cell<StringId>,
    pub hover: Cell<bool>,
    pub flash: Cell<bool>,
    pub inside: Cell<bool>,
    pub pressed: Cell<bool>,
    pub no_color_change: Cell<bool>,
    pub selected: Cell<bool>,
    pub double_click: Cell<bool>,
    pub no_mesh_render: Cell<bool>,
    pub enabled: Cell<bool>,
    pub press_highlight: Cell<bool>,
    pub hover_blink: Cell<bool>,
    pub draw_disabled: Cell<bool>,
    pub rotate: Cell<bool>,
    pub use_custom_color: Cell<bool>,
    pub draw_wire: Cell<bool>,
    pub icon: RefCell<Option<Rc<ButtonIcon>>>,
    pub angle: Cell<f32>,
    pub rotation_speed: f32,
    pub wire_color: Cell<u32>,
    pub event: Cell<UserCommand>,
    pub second_mesh: RefCell<String>,
    pub sound_name: RefCell<String>,
    pub custom_color: Cell<Rgba>,
    pub sound_id: Cell<InterfaceSoundId>,
}

impl ButtonControlBase {
    const IDS_NEXT_TARGET_TIP: StringId = StringId(3001);
    const IDS_PREVIOUS_TARGET_TIP: StringId = StringId(3002);
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            base: WindowControlBase::new(),
            second_tool_tip: Cell::new(StringId::None),
            hover: Cell::new(false),
            flash: Cell::new(false),
            inside: Cell::new(false),
            pressed: Cell::new(false),
            no_color_change: Cell::new(false),
            selected: Cell::new(false),
            double_click: Cell::new(false),
            no_mesh_render: Cell::new(false),
            enabled: Cell::new(true),
            press_highlight: Cell::new(true),
            hover_blink: Cell::new(true),
            draw_disabled: Cell::new(false),
            rotate: Cell::new(false),
            use_custom_color: Cell::new(false),
            draw_wire: Cell::new(false),
            icon: RefCell::new(None),
            angle: Cell::new(0.0),
            rotation_speed: 180.0,
            wire_color: Cell::new(0),
            event: Cell::new(UserCommand::None),
            second_mesh: RefCell::new(String::new()),
            sound_name: RefCell::new(String::new()),
            custom_color: Cell::new(Rgba::new()),
            sound_id: Cell::new(InterfaceSoundId::default()),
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
    pub fn draw_button(button: &Rc<dyn ButtonControl>, color: Rgba) {
        let control = button.window_control_base();
        let icon = button.button_control_base().icon.borrow().clone();
        let instance = control.object.instance();
        let mut radius = 0.022;
        if let Some(icon) = &icon {
            radius = icon.scale;
            if radius == 0.0 {
                radius = instance
                    .as_ref()
                    .map_or(-1.0, |instance| instance.get_bounding_sphere(false).0);
            }
        }
        let size = radius * std::f32::consts::SQRT_2;

        let position = if instance.is_some() {
            control.object.get_position()
        } else {
            button.get_position()
        };

        if !ButtonIcons::draw(
            WindowManager::get_camera(),
            icon.as_ref(),
            position,
            color,
            size,
            0,
            0.0,
        ) && instance.is_some()
        {
            control.object.set_color(color);
            control.object.draw(
                &(WindowManager::camera() as Rc<dyn IRenderCamera>),
                false,
                1.0,
            );
        }
    }
    pub fn get_event_command(name: Option<&str>, event: &mut UserCommand, tool_tip: &mut StringId) {
        let name = name.unwrap_or_default();
        (*event, *tool_tip) = if eq_ignore_case(name, "tractor") {
            (UserCommand::TractorBeam, HudTarget::IDS_TOGGLE_TRACTOR_BEAM)
        } else if eq_ignore_case(name, "next") {
            (UserCommand::NextTarget, Self::IDS_NEXT_TARGET_TIP)
        } else if eq_ignore_case(name, "prev") {
            (UserCommand::PreviousTarget, Self::IDS_PREVIOUS_TARGET_TIP)
        } else if eq_ignore_case(name, "next_subtarget") {
            (UserCommand::NextSubtarget, HudTarget::IDS_NEXT_SUB_TARGET)
        } else if eq_ignore_case(name, "prev_subtarget") {
            (
                UserCommand::PreviousSubtarget,
                HudTarget::IDS_PREVIOUS_SUB_TARGET,
            )
        } else {
            (UserCommand::None, StringId::None)
        };
    }
    pub fn place_model(control: &Rc<dyn WindowControl>) {
        if let Some(instance) = control.window_control_base().object.instance() {
            instance.set_position(
                control.window_control_base().offset.get()
                    + control.window3d_base().transform.get().translation,
            );
            instance.update_joints();
        }
    }
    pub fn place_second_model(button: &Rc<ToggleButtonControl>) {
        if let Some(instance) = button.second_model.instance() {
            instance.set_position(
                button.window_control_base().offset.get()
                    + button.window3d_base().transform.get().translation,
            );
            instance.update_joints();
            if let Some(model) = button.window_control_base().object.instance() {
                instance.set_orientation(model.transform().matrix3);
                instance.update_joints();
            }
        }
        button.update_hardpoint();
    }
    pub fn request_tool_tip(button: &Rc<ToggleButtonControl>, tool_tip: StringId) {
        let base = button.window_control_base();
        let position = base
            .object
            .instance()
            .map_or(Vec3::default(), |instance| instance.transform().translation);
        request_text_tip(tool_tip, UserCommand::None, position, base.size.get());
    }
}

impl Default for ButtonControlBase {
    fn default() -> Self {
        Self::new()
    }
}

fn set_button_sound<This: ButtonControl + ?Sized>(this: &This, name: &str) {
    if !name.is_empty() {
        let button = this.button_control_base();
        *button.sound_name.borrow_mut() = name.to_string();
        button.sound_id.set(InterfaceSound::find(Some(name)));
    }
}

fn set_button_event<This: ButtonControl + ?Sized>(this: &This, name: &str) {
    if !name.is_empty() {
        let mut event = UserCommand::None;
        let mut tool_tip = StringId::None;
        ButtonControlBase::get_event_command(Some(name), &mut event, &mut tool_tip);
        this.button_control_base().event.set(event);
        this.window_control_base().tool_tip.set(tool_tip);
        if event != UserCommand::None || tool_tip != StringId::None {
            this.update_hardpoint();
        }
    }
}

pub trait ButtonControl: WindowControl {
    fn button_control_base(&self) -> &ButtonControlBase;
    fn button_control_rc(&self) -> Rc<dyn ButtonControl>;
    fn click(&self) {
        button_control_click(self)
    }
    fn notify_enter(&self) {
        if self.window3d_base().parent().is_some() {
            WindowManager::reset_blink();
            self.notify_parent(ControlNotification::MouseEnter, 0);
        }
    }
    fn notify_leave(&self) {
        self.notify_parent(ControlNotification::MouseLeave, 0);
    }
    fn find_icon(&self) {
        let icon = ButtonIcons::find(Some(&self.window_control_base().model_file.borrow()));
        *self.button_control_base().icon.borrow_mut() = icon;
    }
    fn initialize(&self, spec: ButtonSpec<'_>, event: UserCommand) {
        let ButtonSpec {
            model,
            toggled_model,
            sound,
            event_name,
            offset,
            hardpoint,
            size,
            no_mesh_render,
            no_color_change,
            tool_tip,
            toggled_tool_tip,
        } = spec;
        let button = self.button_control_base();
        let base = self.window_control_base();
        if let Some(model) = model {
            *base.model_file.borrow_mut() = model.to_string();
            self.find_icon();
            if button
                .icon
                .borrow()
                .as_ref()
                .is_none_or(|icon| icon.scale == 0.0)
            {
                self.set_model(model.to_string(), None);
            }
        }

        if let Some(toggled_model) = toggled_model {
            *button.second_mesh.borrow_mut() = toggled_model.to_string();
        }

        set_button_sound(self, sound.unwrap_or_default());
        set_button_event(self, event_name.unwrap_or_default());

        base.offset.set(offset);
        ButtonControlBase::place_model(&self.window_control_rc());

        if let Some(hardpoint) = hardpoint {
            *base.hardpoint.borrow_mut() = hardpoint.to_string();
            base.hardpoint_transform
                .set(parent_hardpoint(self, Some(hardpoint)));
        }

        base.size.set(size);
        button.no_mesh_render.set(no_mesh_render);
        button.no_color_change.set(no_color_change);
        base.tool_tip.set(tool_tip);
        button.second_tool_tip.set(toggled_tool_tip);
        button.event.set(event);
    }
}

pub fn button_control_delete<This: ButtonControl + ?Sized>(this: &This) {
    if this.button_control_base().pressed.get() {
        WindowManager::release_capture(Some(&this.window3d_rc()));
    }
    window_control_delete(this);
}

pub fn button_control_click<This: ButtonControl + ?Sized>(this: &This) {
    let event = this.button_control_base().event.get();
    if event != UserCommand::None {
        KeyMap::send_event(event, false);
    } else if let Some(parent) = this
        .window3d_base()
        .parent()
        .filter(|parent| parent.as_control().is_none())
    {
        parent.handle_command(WindowCommand::ButtonClicked, this.as_control().as_ref(), 0);
    } else {
        this.notify_parent(ControlNotification::Clicked, 0);
    }
}

pub fn button_control_setup<This: ButtonControl + ?Sized>(
    this: &This,
    parent: Option<&Rc<dyn Window3D>>,
    setup: Option<&Rc<dyn IWindowSetup>>,
) -> bool {
    this.setup_own(parent);

    if let Some(setup) = IniWindowSetup::from_setup(setup) {
        let button = this.button_control_base();
        let base = this.window_control_base();
        let mut ini = setup.reader();
        while ini.read_value() {
            if ini.is_value("mesh") {
                this.set_model(ini.value(), None);
            } else if ini.is_value("mesh2") {
                *button.second_mesh.borrow_mut() = ini.value();
            } else if ini.is_value("button_sound") {
                set_button_sound(this, &ini.value());
            } else if ini.is_value("event") {
                set_button_event(this, &ini.value());
            } else if ini.is_value("offset") {
                base.offset.set(ini.get_vector());
                ButtonControlBase::place_model(&this.window_control_rc());
            } else if ini.is_value("hardpoint") {
                base.hardpoint_transform
                    .set(parent_hardpoint(this, Some(&ini.value())));
            } else if ini.is_value("mouse_size") {
                base.size.set(ini.get_vector());
            } else if ini.is_value("no_mesh_render") {
                button.no_mesh_render.set(ini.get_number(0) != 0.0);
            } else if ini.is_value("no_color_change") {
                button.no_color_change.set(ini.get_number(0) != 0.0);
            } else if ini.is_value("tooltip") {
                base.tool_tip.set(StringId(
                    FloatConversion::double_to_int(ini.get_number(0)) as u32
                ));
            } else if ini.is_value("tooltip2") {
                button
                    .second_tool_tip
                    .set(StringId(
                        FloatConversion::double_to_int(ini.get_number(0)) as u32
                    ));
            }
        }
        drop(ini);
        this.find_icon();
    }

    move_to_parent(this);
    true
}

pub fn button_control_draw<This: ButtonControl + ?Sized>(this: &This) {
    let button = this.button_control_base();
    let base = this.window_control_base();
    let window = this.window3d_base();
    button.wire_color.set(0);
    if !ClientConfig::is_option_on(ConfigOption::Interface)
        || !ClientConfig::is_option_on(ConfigOption::NeuroNet)
        || !ClientConfig::is_option_on(ConfigOption::DrawButtonControls)
    {
        return;
    }
    if !window.visible.get() || (!button.draw_disabled.get() && !window.active.get()) {
        return;
    }

    this.draw_own();
    let was_selected = button.selected.get();

    if button.rotate.get() {
        button.angle.set(turned_angle(
            button.angle.get(),
            button.rotation_speed,
            button.hover.get(),
            || (FrameTiming::get_delta() * button.rotation_speed as f64) as f32,
        ));

        if let Some(instance) = base.object.instance() {
            instance.set_orientation(OrientationMatrices::from_yaw_pitch_roll(Vec3::new(
                0.0,
                button.angle.get(),
                0.0,
            )));
            instance.update_joints();
        }
    }

    let mut color;
    let mut wire;
    if !window.active.get() {
        button.inside.set(false);
        button.selected.set(false);
        color = Rgba {
            r: 128,
            g: 128,
            b: 128,
            a: 255,
        };
        wire = color;
    } else if button.selected.get() || (button.press_highlight.get() && button.inside.get()) {
        color = Rgba {
            r: 255,
            g: 255,
            b: 0,
            a: 255,
        };
        wire = color;
    } else if button.flash.get() || (button.hover.get() && button.hover_blink.get()) {
        color = InterfaceColors::blink();
        wire = InterfaceColors::blink();
    } else {
        color = InterfaceColors::light_blue();
        wire = color;
    }
    if button.no_color_change.get() {
        color = Rgba {
            r: 255,
            g: 255,
            b: 255,
            a: 255,
        };
    }
    if button.use_custom_color.get() {
        color = button.custom_color.get();
        wire = color;
    }

    let camera: Rc<dyn IRenderCamera> = WindowManager::camera();
    if !button.no_mesh_render.get() {
        if button.rotate.get() && button.hover.get() {
            if base.object.instance().is_some() {
                base.object.set_color(color);
                base.object.draw(&camera, false, 1.0);
            }
        } else {
            ButtonControlBase::draw_button(&this.button_control_rc(), color);
        }
    }
    OpenGl::disable(GlCapability::DepthTest);

    if (button.no_mesh_render.get() || button.draw_wire.get())
        && let Some(instance) = base.object.instance()
    {
        button.wire_color.set(Rgba::to_argb(wire));
        Wireframe::draw(Some(&camera), Some(&instance), true, wire, true, 1.0);
    }
    OpenGl::disable(GlCapability::DepthTest);

    button.selected.set(was_selected);
}

pub fn button_control_move_to<This: ButtonControl + ?Sized>(this: &This, position: Vec3) {
    this.window_control_base().hardpoint_found.set(true);
    window_control_move_to(this, position + this.get_hardpoint_position());
    ButtonControlBase::place_model(&this.window_control_rc());
}

pub fn button_control_turn_to<This: ButtonControl + ?Sized>(this: &This, orientation: Mat3) {
    this.window_control_base().hardpoint_found.set(true);
    let orientation = orientation * this.get_hardpoint_orientation();
    window3d_turn_to(this, orientation);
    if let Some(instance) = this.window_control_base().object.instance() {
        instance.set_orientation(orientation);
        instance.update_joints();
    }
}

pub fn button_control_update<This: ButtonControl + ?Sized>(this: &This) {
    this.update_own();

    let button = this.button_control_base();
    if button.pressed.get() {
        let mut direction = Vec3::default();
        MouseRay::pixel_direction(&mut direction);
        if this.hit_test(direction) {
            if !button.inside.get() {
                button.inside.set(true);
                this.notify_enter();
            }
        } else if button.inside.get() {
            button.inside.set(false);
            this.notify_leave();
        }
    }
}

pub fn button_control_on_mouse_enter<This: ButtonControl + ?Sized>(this: &This, _mouse: Vec3) {
    this.notify_enter();
    this.button_control_base().hover.set(true);
    if this.button_control_base().enabled.get() {
        InterfaceSound::play_rollover();
    }
}

pub fn button_control_on_mouse_leave<This: ButtonControl + ?Sized>(this: &This, _mouse: Vec3) {
    if this.window_control_base().tool_tip.get() != StringId::None {
        ToolTip::hide_window();
    }
    this.notify_leave();
    this.button_control_base().hover.set(false);
}

pub fn button_control_on_mouse_button<This: ButtonControl + ?Sized>(
    this: &This,
    mouse_event: &Rc<WindowEvent>,
) -> bool {
    let button = this.button_control_base();
    if !button.enabled.get() {
        return false;
    }

    if this.window3d_base().parent().is_some()
        && WindowManager::has_capture()
        && !parent_control(this)
            .is_some_and(|control| control.window_control_base().has_capture.get())
    {
        return false;
    }

    let key = mouse_event.key.get();
    let event_type = mouse_event.r#type.get();
    if button.pressed.get() {
        if key != KeyMap::KEY_BUTTON0 || event_type != WindowEventType::Released {
            return false;
        }

        button.pressed.set(false);
        button.inside.set(false);
        WindowManager::release_capture(Some(&this.window3d_rc()));

        let mut direction = Vec3::default();
        MouseRay::direction(&mut direction);
        if this.hit_test(direction) {
            let sound_name = button.sound_name.borrow().clone();
            if button.sound_id.get() != InterfaceSoundId::None {
                InterfaceSound::play_or_restart(button.sound_id.get());
            } else if !sound_name.is_empty() {
                Sound::play_once(
                    ArchetypeClientIniSound::find(IdString::new_name(Some(&sound_name))).as_ref(),
                    None,
                );
            }

            if button.double_click.get() {
                this.notify_parent(ControlNotification::DoubleClicked, 0);
            } else {
                this.click();
            }
        } else {
            this.notify_parent(ControlNotification::ReleasedOutside, 0);
            button.hover.set(false);
        }
        return true;
    }

    if key == KeyMap::KEY_BUTTON0
        && (event_type == WindowEventType::Pressed || event_type == WindowEventType::DoubleClicked)
    {
        button
            .double_click
            .set(event_type == WindowEventType::DoubleClicked);
        button.pressed.set(true);
        button.inside.set(true);
        this.notify_enter();
        WindowManager::set_capture_window3d(this.window3d_rc());
        return true;
    }
    false
}

pub fn button_control_set_rotate<This: ButtonControl + ?Sized>(this: &This, rotate: bool) {
    this.button_control_base().rotate.set(rotate);
}

pub fn button_control_set_draw_wire<This: ButtonControl + ?Sized>(this: &This, draw_wire: bool) {
    this.button_control_base().draw_wire.set(draw_wire);
}

pub fn button_control_set_draw_disabled<This: ButtonControl + ?Sized>(
    this: &This,
    draw_disabled: bool,
) {
    this.button_control_base().draw_disabled.set(draw_disabled);
}

pub fn button_control_set_custom_color<This: ButtonControl + ?Sized>(
    this: &This,
    color: Rgba,
    r#use: bool,
) {
    this.button_control_base().custom_color.set(color);
    this.button_control_base().use_custom_color.set(r#use);
}

pub fn button_control_set_selected<This: ButtonControl + ?Sized>(this: &This, selected: bool) {
    this.button_control_base().selected.set(selected);
}

pub fn button_control_handle_message<This: ButtonControl + ?Sized>(
    this: &This,
    message: ControlNotification,
    sender: Option<&Rc<dyn WindowControl>>,
    value: i32,
) -> bool {
    match message {
        ControlNotification::MouseEnter => this.button_control_base().flash.set(true),
        ControlNotification::MouseLeave => this.button_control_base().flash.set(false),
        _ => return window_control_handle_message(this, message, sender, value),
    }
    false
}

pub fn button_control_show_tool_tip<This: ButtonControl + ?Sized>(this: &This) {
    let base = this.window_control_base();
    let position = match base.object.instance() {
        Some(instance) => instance.transform().translation,
        None => this.get_position(),
    };
    request_text_tip(
        base.tool_tip.get(),
        this.button_control_base().event.get(),
        position,
        base.size.get(),
    );
}

impl LinkTree<dyn Window3D> for ButtonControlBase {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for ButtonControlBase {
    fn window3d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        button_control_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vec3) -> bool {
        crate::interface::window_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vec3) {
        button_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Mat3) {
        button_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        button_control_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        button_control_update(self)
    }
    fn on_mouse_enter(&self, mouse: Vec3) {
        button_control_on_mouse_enter(self, mouse)
    }
    fn on_mouse_leave(&self, mouse: Vec3) {
        button_control_on_mouse_leave(self, mouse)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        button_control_on_mouse_button(self, mouse_event)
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
        button_control_draw(self)
    }
}

impl WindowControl for ButtonControlBase {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn show_tool_tip(&self) {
        button_control_show_tool_tip(self)
    }
    fn set_draw_disabled(&self, draw_disabled: bool) {
        button_control_set_draw_disabled(self, draw_disabled)
    }
    fn set_rotate(&self, rotate: bool) {
        button_control_set_rotate(self, rotate)
    }
    fn set_draw_wire(&self, draw_wire: bool) {
        button_control_set_draw_wire(self, draw_wire)
    }
    fn set_custom_color(&self, color: Rgba, r#use: bool) {
        button_control_set_custom_color(self, color, r#use)
    }
    fn set_selected(&self, selected: bool) {
        button_control_set_selected(self, selected)
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        button_control_handle_message(self, message, sender, value)
    }
}

impl ButtonControl for ButtonControlBase {
    fn button_control_base(&self) -> &ButtonControlBase {
        self
    }
    fn button_control_rc(&self) -> Rc<dyn ButtonControl> {
        self.rc()
    }
}

impl IDataViewOwner for ButtonControlBase {}
