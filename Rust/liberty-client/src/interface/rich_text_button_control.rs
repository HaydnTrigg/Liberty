use crate::common::Rgba;
use crate::interface::ButtonControl;
use crate::interface::ButtonControlBase;
use crate::interface::ControlNotification;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;
use std::rc::Weak;

pub struct RichTextButtonControl {
    pub this: Weak<Self>,
    pub base: ButtonControlBase,
}

impl RichTextButtonControl {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ButtonControlBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl LinkTree<dyn Window3D> for RichTextButtonControl {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for RichTextButtonControl {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        crate::interface::button_control_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::window_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::interface::button_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::button_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        crate::interface::button_control_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        crate::interface::button_control_update(self)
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
        crate::interface::button_control_draw(self)
    }
}

impl WindowControl for RichTextButtonControl {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn show_tool_tip(&self) {
        crate::interface::button_control_show_tool_tip(self)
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

impl ButtonControl for RichTextButtonControl {
    fn button_control_base(&self) -> &ButtonControlBase {
        &self.base
    }
    fn button_control_rc(&self) -> Rc<dyn ButtonControl> {
        self.rc()
    }
}

impl IDataViewOwner for RichTextButtonControl {}
