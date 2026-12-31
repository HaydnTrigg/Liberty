use crate::ClientMain;
use crate::bases::NavBar;
use crate::common::Mouse;
use crate::common::ResourceStrings;
use crate::common::TextAlignment;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::Intro;
use crate::interface::IntroState;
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
use crate::interface::window3d_setup;
use crate::screens::GeneralDialogs;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetPause;
use crate::screens::NeuroNetStoryStar;
use crate::screens::create_window;
use crate::screens::current;
use crate::screens::find_window;
use crate::screens::find_window_by_type;
use crate::screens::same_object;
use glam::{Mat3, Vec3};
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
    question: NeuroNetExitQuestion,
}

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum NeuroNetExitQuestion {
    Exit,
    NewGame,
}

impl NeuroNetExit {
    pub const IDS_EXIT_QUESTION: StringId = StringId(1830);
    pub const IDS_NEW_GAME_QUESTION: StringId = StringId(2488);
    pub const IDS_STORY_MODE: StringId = StringId(2489);
    pub const IDS_FREEPLAY: StringId = StringId(2490);
    pub const YES_BUTTON: i32 = 0;
    pub const NO_BUTTON: i32 = 1;
    pub const BUTTON_COUNT: i32 = 2;
    const NEW_GAMES: [IntroState; 2] = [IntroState::NewGame, IntroState::Freeplay];
    pub fn new() -> Rc<Self> {
        Self::create(NeuroNetExitQuestion::Exit)
    }
    pub fn new_game() -> Rc<Self> {
        Self::create(NeuroNetExitQuestion::NewGame)
    }
    fn create(question: NeuroNetExitQuestion) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            mouse_shown: Cell::new(false),
            controls: RefCell::new(None),
            question,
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
        WindowManager::destroy(Some(&self.window3d_rc()));
    }
    fn choose(&self, button: i32) {
        match self.question {
            NeuroNetExitQuestion::Exit if button == Self::YES_BUTTON => {
                self.close();
                liberty_platform::interop::user32::destroy_window(ClientMain::main_window());
            }
            NeuroNetExitQuestion::Exit => self.close(),
            NeuroNetExitQuestion::NewGame => {
                self.close();
                Intro::get_type_select().slide_out(Self::NEW_GAMES[button as usize]);
            }
        }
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
        Self::open_question("NN_Exit");
    }
    pub fn open_new_game() {
        Self::open_question("NN_NewGame");
    }
    fn open_question(name: &str) {
        if WindowManager::find_by_type(Some(name)).is_some() {
            return;
        }
        if let Some(window) = create_window::<NeuroNetExit>(name, name, None, None) {
            window.show_at(Vec3::new(0.0, 0.0, 0.0));
            window.capture_mouse();
        }
    }
    pub fn click_new_game(state: IntroState) {
        let window = find_window_by_type::<NeuroNetExit>("NN_NewGame");
        let button = Self::NEW_GAMES.iter().position(|choice| *choice == state);
        if let (Some(window), Some(button)) = (window, button) {
            let sender = window.controls().buttons[button].clone() as Rc<dyn WindowControl>;
            window.handle_message(ControlNotification::Clicked, Some(&sender), 0);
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
    fn window3d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3d_rc(&self) -> Rc<dyn Window3D> {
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
    fn hit_test(&self, mouse: Vec3) -> bool {
        crate::interface::window_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vec3) {
        crate::interface::window_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Mat3) {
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
        let (question, answers) = match self.question {
            NeuroNetExitQuestion::Exit => (
                Self::IDS_EXIT_QUESTION,
                [
                    ResourceStrings::IDS_YES_ANSWER,
                    ResourceStrings::IDS_NO_ANSWER,
                ],
            ),
            NeuroNetExitQuestion::NewGame => (
                Self::IDS_NEW_GAME_QUESTION,
                [Self::IDS_STORY_MODE, Self::IDS_FREEPLAY],
            ),
        };
        controls.question.set_text_ids(question);
        for (text, answer) in controls.button_texts.iter().zip(answers) {
            text.set_text_ids(answer);
        }
        self.window3d_base()
            .z_order
            .set(GeneralDialogs::DIALOG_Z_ORDER);
        self.window3d_base().layer.set(GeneralDialogs::DIALOG_LAYER);
        self.mouse_shown.set(NeuroNetPause::suspend());
        KeyMap::push_handler(self.event_handler_rc());
        self.add(UserCommand::Yes);
        self.add(UserCommand::No);
        self.add(UserCommand::Cancel);
        self.add(UserCommand::Enter);
        window3d_setup(self, parent, setup)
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
    fn show_at(&self, offset: Vec3) {
        self.set_offset(offset);
        self.move_to(self.window3d_base().transform.get().translation);
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        _value: i32,
    ) -> bool {
        if message == ControlNotification::Clicked {
            let button = self.find_button(sender);
            if (0..Self::BUTTON_COUNT).contains(&button) {
                self.choose(button);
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
                self.choose(Self::YES_BUTTON);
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
        let lowered = Vec3::new(0.0, 0.23, 0.0);
        let zero = Vec3::new(0.0, 0.0, 0.0);
        window.create_static(
            Some("ExitFrame"),
            StaticSpec {
                model: Some(WindowManager::DIMMING_FRAME),
                position: Vec3::new(0.0, 0.23, -1.0) - lowered,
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
                position: Vec3::new(0.0, 0.26, -1.0) - lowered,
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
                position: Vec3::new(0.0, 0.264, -1.0) - lowered,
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
            let button_size = Vec3::new(0.089, 0.021, 0.0);
            buttons.push(window.create_button(
                Some(&name),
                WireButtonSpec {
                    sound: Some("ui_select_item"),
                    position: Vec3::new(button_left + 0.13, -0.075, -1.0),
                    size: button_size,
                    white: false,
                    tool_tip: StringId::None,
                    command: UserCommand::None,
                    sides: None,
                },
            ));
            let text_position = Vec3::new(button_left + 0.13000001, -0.071, -1.0);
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
