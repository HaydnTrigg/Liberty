use crate::interface::ButtonMoverState;
use crate::interface::IButtonMover;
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
use crate::screens::MissionLogMoveToNeuroNetWindow;
use crate::screens::MissionLogMoveToNeuroNetWindowBase;
use crate::screens::NeuroNetStoryStar;
use crate::screens::move_star;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionLogMoveFromNeuroNetWindow {
    pub this: Weak<Self>,
    pub base: MissionLogMoveToNeuroNetWindowBase,
}

impl MissionLogMoveFromNeuroNetWindow {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MissionLogMoveToNeuroNetWindowBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl LinkTree<dyn Window3D> for MissionLogMoveFromNeuroNetWindow {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for MissionLogMoveFromNeuroNetWindow {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base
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
        _setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        move_star(
            self,
            0.2,
            NeuroNetStoryStar::star_on_bar(),
            NeuroNetStoryStar::star_in_corner(),
        );
        self.setup_own(parent)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        crate::screens::mission_log_move_to_neuro_net_window_update(self)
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
        crate::interface::window_control_draw(self)
    }
}

impl WindowControl for MissionLogMoveFromNeuroNetWindow {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
}

impl MissionLogMoveToNeuroNetWindow for MissionLogMoveFromNeuroNetWindow {
    fn mission_log_move_to_neuro_net_window_base(&self) -> &MissionLogMoveToNeuroNetWindowBase {
        &self.base
    }
    fn mission_log_move_to_neuro_net_window_rc(&self) -> Rc<dyn MissionLogMoveToNeuroNetWindow> {
        self.rc()
    }
}

impl IDataViewOwner for MissionLogMoveFromNeuroNetWindow {}

impl IButtonMover for MissionLogMoveFromNeuroNetWindow {
    fn button_mover_state(&self) -> Rc<ButtonMoverState> {
        crate::screens::mission_log_move_to_neuro_net_window_button_mover_state(self)
    }
}
