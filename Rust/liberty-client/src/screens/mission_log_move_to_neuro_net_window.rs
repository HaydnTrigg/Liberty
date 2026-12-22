use crate::interface::ButtonControl;
use crate::interface::ButtonMoverState;
use crate::interface::ButtonSpec;
use crate::interface::IButtonMover;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::window3_d_setup;
use crate::screens::NeuroNetStoryStar;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::StringId;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionLogMoveToNeuroNetWindowBase {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub star: RefCell<Option<Rc<dyn ButtonControl>>>,
    pub button_mover_state: Rc<ButtonMoverState>,
}

impl MissionLogMoveToNeuroNetWindowBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            base: WindowControlBase::new(),
            star: RefCell::new(None),
            button_mover_state: ButtonMoverState::new(),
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

impl Default for MissionLogMoveToNeuroNetWindowBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait MissionLogMoveToNeuroNetWindow: WindowControl + IButtonMover {
    fn mission_log_move_to_neuro_net_window_base(&self) -> &MissionLogMoveToNeuroNetWindowBase;
    fn mission_log_move_to_neuro_net_window_rc(&self) -> Rc<dyn MissionLogMoveToNeuroNetWindow>;
}

pub fn mission_log_move_to_neuro_net_window_button_mover_state<
    This: MissionLogMoveToNeuroNetWindow + ?Sized,
>(
    this: &This,
) -> Rc<ButtonMoverState> {
    this.mission_log_move_to_neuro_net_window_base()
        .button_mover_state
        .clone()
}

pub(crate) fn move_star<This: MissionLogMoveToNeuroNetWindow + ?Sized>(
    this: &This,
    duration: f32,
    from: Vector,
    target: Vector,
) {
    let zero = Vector::new(0.0, 0.0, 0.0);
    let star = this.create_button_control(
        Some("DummyMissionLog"),
        ButtonSpec {
            model: Some("interface\\NeuroNet\\icons\\NN_storystar.3db"),
            toggled_model: None,
            sound: None,
            event_name: None,
            offset: from,
            hardpoint: None,
            size: zero,
            no_mesh_render: false,
            no_color_change: false,
            tool_tip: StringId::None,
            toggled_tool_tip: StringId::None,
        },
        UserCommand::None,
    );
    *this
        .mission_log_move_to_neuro_net_window_base()
        .star
        .borrow_mut() = Some(star.clone());
    IButtonMover::begin(this, duration);
    IButtonMover::add(this, &(star as Rc<dyn WindowControl>), from, target);
    this.set_offset(zero);
}

pub fn mission_log_move_to_neuro_net_window_setup<This: MissionLogMoveToNeuroNetWindow + ?Sized>(
    this: &This,
    parent: Option<&Rc<dyn Window3D>>,
    setup: Option<&Rc<dyn IWindowSetup>>,
) -> bool {
    move_star(
        this,
        0.3,
        NeuroNetStoryStar::star_in_corner(),
        NeuroNetStoryStar::star_on_bar(),
    );
    window3_d_setup(this, parent, setup)
}

pub fn mission_log_move_to_neuro_net_window_update<
    This: MissionLogMoveToNeuroNetWindow + ?Sized,
>(
    this: &This,
) {
    if !IButtonMover::is_active(this) {
        WindowManager::destroy(Some(&this.window3_d_rc()));
        return;
    }

    this.update_own();
    this.update_moves();
}

impl LinkTree<dyn Window3D> for MissionLogMoveToNeuroNetWindowBase {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for MissionLogMoveToNeuroNetWindowBase {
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
        mission_log_move_to_neuro_net_window_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        mission_log_move_to_neuro_net_window_update(self)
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

impl WindowControl for MissionLogMoveToNeuroNetWindowBase {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
}

impl MissionLogMoveToNeuroNetWindow for MissionLogMoveToNeuroNetWindowBase {
    fn mission_log_move_to_neuro_net_window_base(&self) -> &MissionLogMoveToNeuroNetWindowBase {
        self
    }
    fn mission_log_move_to_neuro_net_window_rc(&self) -> Rc<dyn MissionLogMoveToNeuroNetWindow> {
        self.rc()
    }
}

impl IDataViewOwner for MissionLogMoveToNeuroNetWindowBase {}

impl IButtonMover for MissionLogMoveToNeuroNetWindowBase {
    fn button_mover_state(&self) -> Rc<ButtonMoverState> {
        mission_log_move_to_neuro_net_window_button_mover_state(self)
    }
}
