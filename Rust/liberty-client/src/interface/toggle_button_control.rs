use crate::common::GlCapability;
use crate::common::ObjectHandle;
use crate::common::OpenGl;
use crate::common::Rgba;
use crate::common::Wireframe;
use crate::interface::ButtonControl;
use crate::interface::ButtonControlBase;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::MouseRay;
use crate::interface::Object3D;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::button_control_click;
use crate::interface::button_control_delete;
use crate::interface::button_control_draw;
use crate::interface::button_control_move_to;
use crate::interface::button_control_setup;
use crate::interface::button_control_turn_to;
use crate::interface::window_control_set_model_offset;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::StringId;
use liberty_rendering::materials::AppearanceColorSlot;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ToggleButtonControl {
    pub this: Weak<Self>,
    pub base: ButtonControlBase,
    pub second_model: Rc<Object3D>,
    pub state: Cell<bool>,
}

impl ToggleButtonControl {
    const YAW_AXIS: u32 = 1;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ButtonControlBase::new(),
            second_model: Object3D::new(),
            state: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn load_second_model(&self, file: &str) {
        self.second_model.load(Some(file), None, false);
        if let Some(instance) = self.second_model.instance() {
            instance.set_color_source(Some(self.window_control_base().object.color.clone()));
        }
        ButtonControlBase::place_second_model(&self.rc());
    }
    pub fn initialize_toggle_button(&self, spec: ButtonSpec<'_>) {
        self.initialize(spec, UserCommand::None);

        if let Some(toggled_model) = spec.toggled_model {
            self.load_second_model(toggled_model);
        }

        self.state.set(false);
    }
}

impl LinkTree<dyn Window3D> for ToggleButtonControl {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for ToggleButtonControl {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        self.second_model.delete();
        button_control_delete(self);
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::window_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        button_control_move_to(self, position);
        if let Some(second) = self.second_model.instance()
            && let Some(instance) = self.window_control_base().object.instance()
        {
            second.set_transform(instance.transform());
            second.update_joints();
        }
    }
    fn turn_to(&self, orientation: Matrix3) {
        button_control_turn_to(self, orientation);
        if let Some(second) = self.second_model.instance()
            && let Some(instance) = self.window_control_base().object.instance()
        {
            second.set_orientation(instance.transform().orientation);
            second.update_joints();
        }
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        let result = button_control_setup(self, parent, setup);

        let second_mesh = self.base.second_mesh.borrow().clone();
        if !second_mesh.is_empty() {
            self.load_second_model(&second_mesh);
        }

        self.state.set(false);
        result
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        let second_mesh = self.base.second_mesh.borrow().clone();
        if !self.second_model.is_valid() && !second_mesh.is_empty() {
            self.second_model.load(Some(&second_mesh), None, false);
            ButtonControlBase::place_second_model(&self.rc());
        }

        self.update_own();

        if self.hit_test(WindowManager::mouse_position()) {
            let tool_tip = if self.state.get() {
                self.base.second_tool_tip.get()
            } else {
                self.window_control_base().tool_tip.get()
            };
            if tool_tip != StringId::None {
                ButtonControlBase::request_tool_tip(&self.rc(), tool_tip);
            }
        }

        if self.base.pressed.get() {
            let mut direction = Vector::default();
            MouseRay::direction(&mut direction);
            if self.hit_test(direction) {
                if !self.base.hover.get() {
                    self.notify_enter();
                }
            } else if self.base.inside.get() {
                self.notify_leave();
            }
        }
    }
    fn on_mouse_enter(&self, mouse: Vector) {
        crate::interface::button_control_on_mouse_enter(self, mouse)
    }
    fn on_mouse_leave(&self, mouse: Vector) {
        crate::interface::button_control_on_mouse_leave(self, mouse)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::button_control_on_mouse_button(self, mouse_event)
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
        let object = &self.window_control_base().object;
        let instance;
        if self.state.get() {
            instance = self.second_model.instance();
            let saved = object.base.instance.replace(instance.clone());
            button_control_draw(self);
            *object.base.instance.borrow_mut() = saved;
        } else {
            instance = object.instance();
            button_control_draw(self);
        }
        OpenGl::disable(GlCapability::DepthTest);

        let wire_color = self.base.wire_color.get();
        if wire_color != 0
            && let Some(instance) = &instance
        {
            let saved = instance.orientation();
            let mut turned = Matrix3::default();
            turned.compose_rotation(Self::YAW_AXIS, 180.0);
            instance.set_orientation(turned);
            instance.update_joints();
            Wireframe::draw(
                Some(&(WindowManager::camera() as Rc<dyn IRenderCamera>)),
                Some(instance),
                true,
                Rgba::from_argb(wire_color),
                true,
                1.0,
            );
            instance.set_orientation(saved);
        }
        OpenGl::disable(GlCapability::DepthTest);
    }
}

impl WindowControl for ToggleButtonControl {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn show_tool_tip(&self) {
        crate::interface::button_control_show_tool_tip(self)
    }
    fn set_model_offset(&self, offset: Vector) {
        self.window_control_base().offset.set(offset);
        if self.window_control_base().object.instance().is_some()
            && let Some(second) = self.second_model.instance()
        {
            second.set_position(offset + self.window3_d_base().transform.get().translation);
            second.update_joints();
        }
        window_control_set_model_offset(self, offset);
    }
    fn set_draw_disabled(&self, draw_disabled: bool) {
        crate::interface::button_control_set_draw_disabled(self, draw_disabled)
    }
    fn set_rotate(&self, rotate: bool) {
        crate::interface::button_control_set_rotate(self, rotate)
    }
    fn set_draw_wire(&self, draw_wire: bool) {
        crate::interface::button_control_set_draw_wire(self, draw_wire)
    }
    fn set_custom_color(&self, color: Rgba, r#use: bool) {
        crate::interface::button_control_set_custom_color(self, color, r#use)
    }
    fn set_selected(&self, selected: bool) {
        crate::interface::button_control_set_selected(self, selected)
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        crate::interface::button_control_handle_message(self, message, sender, value)
    }
}

impl ButtonControl for ToggleButtonControl {
    fn button_control_base(&self) -> &ButtonControlBase {
        &self.base
    }
    fn button_control_rc(&self) -> Rc<dyn ButtonControl> {
        self.rc()
    }
    fn click(&self) {
        button_control_click(self);
        self.state.set(!self.state.get());
        self.notify_parent(ControlNotification::ToggleChanged, 0);
    }
}

impl IDataViewOwner for ToggleButtonControl {}
