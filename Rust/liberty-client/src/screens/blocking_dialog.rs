use crate::common::FrameTiming;
use crate::common::Mouse;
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
use crate::interface::WindowManager;
use crate::interface::WindowSize;
use crate::interface::window_control_delete;
use crate::interface::window_control_draw;
use crate::interface::window3_d_setup;
use crate::screens::GeneralDialogs;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetPause;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct BlockingDialog {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub mouse_shown_before_pause: Cell<bool>,
}

impl BlockingDialog {
    pub fn new() -> Rc<Self> {
        let dialog = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            mouse_shown_before_pause: Cell::new(true),
        });
        FrameTiming::pause();
        WindowManager::set_modal_count(WindowManager::modal_count() + 1);
        dialog
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl LinkTree<dyn Window3D> for BlockingDialog {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for BlockingDialog {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        WindowManager::set_modal_count(WindowManager::modal_count() - 1);
        WindowManager::set_focus(None);
        FrameTiming::unpause();
        window_control_delete(self);
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::window_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::interface::window_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        Mouse::set_cursor(Some("Arrow"), false);
        self.window3_d_base().z_order.set(100);
        self.window3_d_base()
            .layer
            .set(GeneralDialogs::DIALOG_LAYER);
        self.mouse_shown_before_pause.set(NeuroNetPause::suspend());
        WindowManager::set_focus(Some(self.window3_d_rc()));
        self.base.size.set(WindowSize::new_x_y_z(2.0, 2.0, 0.0));
        window3_d_setup(self, parent, setup)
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
        NeuroNet::flush_controls();
        window_control_draw(self);
    }
}

impl WindowControl for BlockingDialog {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
}

impl IDataViewOwner for BlockingDialog {}
