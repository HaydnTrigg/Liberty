use crate::ClientMain;
use crate::bases::NavBar;
use crate::common::Mouse;
use crate::common::ResourceStrings;
use crate::common::TextAlignment;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::StaticSpec;
use crate::interface::TextControl;
use crate::interface::TextSpec;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::WireButtonControl;
use crate::interface::WireButtonSpec;
use crate::interface::window_control_delete;
use crate::interface::window_control_draw;
use crate::interface::window3_d_setup;
use crate::screens::GeneralDialogs;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetPause;
use crate::screens::NeuroNetStoryStar;
use crate::screens::create_window;
use crate::screens::current;
use crate::screens::find_window;
use crate::screens::same_object;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::FormattedText;
use liberty_game::common::StringId;
use liberty_game::server::MissionMessageType;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NeuroNetExit {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    mouse_shown: Cell<bool>,
    controls: RefCell<Option<Rc<NeuroNetExitControlSet>>>,
}

impl NeuroNetExit {
    pub const IDS_EXIT_QUESTION: StringId = StringId(1830);
    pub const YES_BUTTON: i32 = 0;
    pub const NO_BUTTON: i32 = 1;
    pub const BUTTON_COUNT: i32 = 2;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            mouse_shown: Cell::new(false),
            controls: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn find_button(&self, button: Option<&Rc<dyn WindowControl>>) -> i32 {
        self.controls()
            .buttons
            .iter()
            .position(|candidate| same_object(button, Some(candidate)))
            .map_or(-1, |index| index as i32)
    }
    fn close(&self) {
        NeuroNetPause::resume(self.mouse_shown.get());
        self.release_mouse();
        WindowManager::destroy(Some(&self.window3_d_rc()));
    }
    fn quit(&self) {
        self.close();
        liberty_platform::interop::user32::destroy_window(ClientMain::main_window());
    }
    fn controls(&self) -> Rc<NeuroNetExitControlSet> {
        current(&self.controls).expect("The exit window has no controls.")
    }

    pub fn show_ship_lost_message() {
        let text = FormattedText::new();
        text.begin_mad_lib(ResourceStrings::IDS_YOU_ARE_DEAD);
        NeuroNetStoryStar::set_mission_message(&text, MissionMessageType::ShipLost);
    }
    pub fn open() {
        if WindowManager::find_by_type(Some("NN_Exit")).is_some() {
            return;
        }
        if let Some(window) = create_window::<NeuroNetExit>("NN_Exit", "NN_Exit", None, None) {
            window.show_at(Vector::new(0.0, 0.0, 0.0));
            window.capture_mouse();
        }
    }
}

impl LinkTree<dyn Window3D> for NeuroNetExit {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetExit {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        KeyMap::remove_handler(&self.event_handler_rc());
        <dyn EventIHandler>::destruct(&self.event_handler_rc());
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
        if !NeuroNet::interface_moving() {
            NeuroNet::close_window();
        }
        NavBar::resume_pending_entry(true);
        if let Some(pause) = find_window::<NeuroNetPause>("NN_Pause") {
            pause.close();
        }
        Mouse::set_cursor(Some("arrow"), false);
        let controls = NeuroNetExitControlSet::new(&self.rc());
        *self.controls.borrow_mut() = Some(controls.clone());
        controls.question.set_text_ids(Self::IDS_EXIT_QUESTION);
        controls.button_texts[Self::YES_BUTTON as usize]
            .set_text_ids(ResourceStrings::IDS_YES_ANSWER);
        controls.button_texts[Self::NO_BUTTON as usize]
            .set_text_ids(ResourceStrings::IDS_NO_ANSWER);
        self.window3_d_base()
            .z_order
            .set(GeneralDialogs::DIALOG_Z_ORDER);
        self.window3_d_base()
            .layer
            .set(GeneralDialogs::DIALOG_LAYER);
        self.mouse_shown.set(NeuroNetPause::suspend());
        KeyMap::push_handler(self.event_handler_rc());
        self.add(UserCommand::Yes);
        self.add(UserCommand::No);
        self.add(UserCommand::Cancel);
        self.add(UserCommand::Enter);
        window3_d_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {}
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
        if !Mouse::is_enabled() {
            Mouse::set_is_enabled(true);
        }
        NeuroNet::flush_controls();
        window_control_draw(self);
    }
}

impl WindowControl for NeuroNetExit {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn show_at(&self, offset: Vector) {
        self.set_offset(offset);
        self.move_to(self.window3_d_base().transform.get().translation);
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        _value: i32,
    ) -> bool {
        if message == ControlNotification::Clicked {
            match self.find_button(sender) {
                Self::YES_BUTTON => self.quit(),
                Self::NO_BUTTON => self.close(),
                _ => {}
            }
        }
        false
    }
}

impl IDataViewOwner for NeuroNetExit {}

impl EventIHandler for NeuroNetExit {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        match event {
            UserCommand::Enter | UserCommand::Yes => {
                self.quit();
                true
            }
            UserCommand::Cancel | UserCommand::No => {
                self.close();
                true
            }
            _ => false,
        }
    }
}

pub struct NeuroNetExitControlSet {
    pub this: Weak<Self>,
    pub question: Rc<dyn TextControl>,
    pub buttons: Vec<Rc<dyn WireButtonControl>>,
    pub button_texts: Vec<Rc<dyn TextControl>>,
}

impl NeuroNetExitControlSet {
    pub fn new(window: &Rc<NeuroNetExit>) -> Rc<Self> {
        let lowered = Vector::new(0.0, 0.23, 0.0);
        let zero = Vector::new(0.0, 0.0, 0.0);
        window.create_static(
            Some("ExitFrame"),
            StaticSpec {
                model: Some(WindowManager::DIMMING_FRAME),
                position: Vector::new(0.0, 0.23, -1.0) - lowered,
                hardpoint: None,
                size: zero,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: true,
                render_to_window: false,
                force_radius: 0,
            },
        );
        window.create_static(
            Some("ExitTextFrame"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\Options\\alt-f4textplain.3db"),
                position: Vector::new(0.0, 0.26, -1.0) - lowered,
                hardpoint: None,
                size: zero,
                z_enable: false,
                z_clear: false,
                no_mesh_render: true,
                no_wire_render: false,
                no_coloring: true,
                render_to_window: false,
                force_radius: 0,
            },
        );
        let question = window.create_text(
            Some("ExitText"),
            TextSpec {
                font: Some("PageHeader"),
                position: Vector::new(0.0, 0.264, -1.0) - lowered,
                hardpoint: None,
                width: 0.36,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let mut buttons = Vec::new();
        let mut button_texts = Vec::new();
        for button_index in 0..NeuroNetExit::BUTTON_COUNT {
            let button_left = button_index as f32 * 0.2 - 0.22999999;
            let (name, text_name) = (
                format!("ExitButtonBox{button_index}"),
                format!("ExitButtonText{button_index}"),
            );
            let button_size = Vector::new(0.089, 0.021, 0.0);
            buttons.push(window.create_button(
                Some(&name),
                WireButtonSpec {
                    sound: Some("ui_select_item"),
                    position: Vector::new(button_left + 0.13, -0.075, -1.0),
                    size: button_size,
                    white: false,
                    tool_tip: StringId::None,
                    command: UserCommand::None,
                    sides: None,
                },
            ));
            let text_position = Vector::new(button_left + 0.13000001, -0.071, -1.0);
            button_texts.push(window.create_text(
                Some(&text_name),
                TextSpec {
                    font: Some("ButtonText"),
                    position: text_position,
                    hardpoint: None,
                    width: 0.27,
                    height: 0.03,
                    ids: StringId::None,
                    justification: TextAlignment::Center,
                    tool_tip: StringId::None,
                },
                false,
            ));
        }
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            question,
            buttons,
            button_texts,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
