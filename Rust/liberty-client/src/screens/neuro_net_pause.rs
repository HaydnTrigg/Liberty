use crate::bases::LocationController;
use crate::bases::NavBar;
use crate::bases::ScriptSequenceController;
use crate::common::FrameTiming;
use crate::common::Mouse;
use crate::common::ResourceStrings;
use crate::common::TextAlignment;
use crate::flight::Space;
use crate::interface::ControlNotification;
use crate::interface::EventIHandler;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::Intro;
use crate::interface::IntroReturnMode;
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
use crate::interface::window3_d_update;
use crate::screens::GeneralDialogs;
use crate::screens::LoadSaveMode;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetLoadSave;
use crate::screens::NeuroNetPreferences;
use crate::screens::PauseAction;
use crate::screens::Player;
use crate::screens::PreferencesSetup;
use crate::screens::Rollover;
use crate::screens::create_window;
use crate::screens::current;
use crate::screens::same_object;
use glam::{Mat3, Vec3};
use liberty_game::common::BaseId;
use liberty_game::common::StringId;
use liberty_game::server::Pause;
use liberty_game::server::Saves;
use liberty_game::server::SessionSettings;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NeuroNetPause {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub mouse_shown_before_pause: Cell<bool>,
    pub destroy_pending: Cell<bool>,
    pub button_actions: Cell<[PauseAction; 5]>,
    controls: RefCell<Option<Rc<NeuroNetPauseControlSet>>>,
}

impl NeuroNetPause {
    pub const IDS_CONFIRM_LEAVE_SERVER: StringId = StringId(1899);
    pub const BUTTON_COUNT: i32 = 5;
    pub const IDS_RESUME_GAME: StringId = StringId(1821);
    pub const IDS_RESUME_GAME_TIP: StringId = StringId(826);
    pub const IDS_SAVE_GAME: StringId = StringId(1822);
    pub const IDS_SAVE_GAME_TIP: StringId = StringId(827);
    pub const IDS_LOAD_GAME: StringId = StringId(1823);
    pub const IDS_LOAD_GAME_TIP: StringId = StringId(828);
    pub const IDS_OPTIONS: StringId = StringId(1824);
    pub const IDS_OPTIONS_TIP: StringId = StringId(829);
    pub const IDS_QUIT_BUTTON: StringId = StringId(1825);
    pub const IDS_QUIT_BUTTON_TIP: StringId = StringId(830);
    pub const IDS_SELECT_CHARACTER: StringId = StringId(1874);
    pub const IDS_SELECT_CHARACTER_TIP: StringId = StringId(831);
    pub const IDS_SELECT_SERVER: StringId = StringId(1829);
    pub const IDS_SELECT_SERVER_TIP: StringId = StringId(832);
    pub const IDS_GAME_PAUSED: StringId = StringId(1820);
    pub const IDS_GAME_MENU: StringId = StringId(1828);
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            mouse_shown_before_pause: Cell::new(false),
            destroy_pending: Cell::new(false),
            button_actions: Cell::new([PauseAction::None; Self::BUTTON_COUNT as usize]),
            controls: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn find_button(&self, button: Option<&Rc<dyn WindowControl>>) -> i32 {
        self.controls()
            .buttons
            .iter()
            .position(|candidate| same_object(button, Some(candidate)))
            .map_or(-1, |index| index as i32)
    }
    fn controls(&self) -> Rc<NeuroNetPauseControlSet> {
        current(&self.controls).expect("The pause menu has no controls.")
    }

    pub fn perform_action(&self, action: PauseAction) {
        match action {
            PauseAction::None => {}
            PauseAction::Resume => self.close(),
            PauseAction::Save | PauseAction::Load => {
                FrameTiming::suspend(true);
                self.close();
                NeuroNetLoadSave::open(if action == PauseAction::Save {
                    LoadSaveMode::Save
                } else {
                    LoadSaveMode::Load
                });
                FrameTiming::suspend(false);
            }
            PauseAction::Options => {
                FrameTiming::suspend(true);
                self.close();
                let setup: Rc<dyn IWindowSetup> = PreferencesSetup::new(true);
                if let Some(window) = create_window::<NeuroNetPreferences>(
                    "NN_Preferences",
                    "NN_Preferences",
                    None,
                    Some(&setup),
                ) {
                    window.capture_mouse();
                }
                FrameTiming::suspend(false);
            }
            PauseAction::Quit => {
                let text = ResourceStrings::load(ResourceStrings::IDS_QUIT_TO_MAIN_MENU, 1024);
                NeuroNetLoadSave::confirm(Some(&self.window3_d_rc()), text, None);
            }
            PauseAction::SelectCharacter => {
                Intro::set_return_mode(IntroReturnMode::Characters);
                KeyMap::send_event(UserCommand::ExitGame, false);
                self.close();
            }
            PauseAction::LeaveServer => {
                Intro::set_return_mode(IntroReturnMode::ServerList);
                let text = ResourceStrings::load(Self::IDS_CONFIRM_LEAVE_SERVER, 1024);
                NeuroNetLoadSave::confirm(Some(&self.window3_d_rc()), text, None);
            }
        }
    }
    pub fn close(&self) {
        Self::resume(self.mouse_shown_before_pause.get());
        self.release_mouse();
        WindowManager::destroy(Some(&self.window3_d_rc()));
    }
    pub fn suspend() -> bool {
        FrameTiming::suspend(true);
        let mouse_shown = Mouse::is_enabled();
        Mouse::set_is_enabled(true);
        mouse_shown
    }
    pub fn resume(mouse_shown: bool) {
        FrameTiming::suspend(false);
        Mouse::set_is_enabled(mouse_shown);
    }
    pub fn open() {
        if WindowManager::neuro_net_dialog_open()
            || FrameTiming::is_suspended()
            || LocationController::instance().changing_location.get()
        {
            return;
        }
        if Mouse::is_enabled() && !Player::is_docked() && Space::get_player().is_none() {
            return;
        }
        if WindowManager::find_by_type(Some("NN_Pause")).is_some() {
            return;
        }
        if let Some(window) = create_window::<NeuroNetPause>("NN_Pause", "NN_Pause", None, None) {
            window.show_at(Vec3::new(0.0, 0.0, 0.0));
            window.capture_mouse();
        }
    }
}

impl LinkTree<dyn Window3D> for NeuroNetPause {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetPause {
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
        NeuroNet::close_window();
        NavBar::resume_pending_entry(true);
        Rollover::hide_window();
        Mouse::set_cursor(Some("arrow"), false);
        let mut actions = self.button_actions.get();
        let chosen: &[PauseAction] = if SessionSettings::current().saves == Saves::Accounts {
            &[
                PauseAction::SelectCharacter,
                PauseAction::LeaveServer,
                PauseAction::Options,
                PauseAction::Quit,
            ]
        } else if ScriptSequenceController::instance().all_skippable()
            && LocationController::instance().current_base.get() != BaseId::none()
        {
            &[
                PauseAction::Save,
                PauseAction::Load,
                PauseAction::Options,
                PauseAction::Quit,
            ]
        } else {
            &[PauseAction::Load, PauseAction::Options, PauseAction::Quit]
        };
        let button_count = chosen.len() + 1;
        actions[1..button_count].copy_from_slice(chosen);
        actions[0] = PauseAction::Resume;
        self.button_actions.set(actions);
        let controls = NeuroNetPauseControlSet::new(&self.rc(), button_count as i32);
        *self.controls.borrow_mut() = Some(controls.clone());
        controls
            .title
            .replace_text_ids(if SessionSettings::current().pause == Pause::Solo {
                Self::IDS_GAME_PAUSED
            } else {
                Self::IDS_GAME_MENU
            });
        for (button_index, action) in actions[..button_count].iter().enumerate() {
            let (text_ids, tool_tip_ids) = match action {
                PauseAction::Resume => (Self::IDS_RESUME_GAME, Self::IDS_RESUME_GAME_TIP),
                PauseAction::Save => (Self::IDS_SAVE_GAME, Self::IDS_SAVE_GAME_TIP),
                PauseAction::Load => (Self::IDS_LOAD_GAME, Self::IDS_LOAD_GAME_TIP),
                PauseAction::Options => (Self::IDS_OPTIONS, Self::IDS_OPTIONS_TIP),
                PauseAction::Quit => (Self::IDS_QUIT_BUTTON, Self::IDS_QUIT_BUTTON_TIP),
                PauseAction::SelectCharacter => {
                    (Self::IDS_SELECT_CHARACTER, Self::IDS_SELECT_CHARACTER_TIP)
                }
                PauseAction::LeaveServer => (Self::IDS_SELECT_SERVER, Self::IDS_SELECT_SERVER_TIP),
                PauseAction::None => continue,
            };
            controls.button_texts[button_index].replace_text_ids(text_ids);
            controls.buttons[button_index].set_tool_tip(tool_tip_ids);
        }
        self.window3_d_base().z_order.set(100);
        self.window3_d_base()
            .layer
            .set(GeneralDialogs::DIALOG_LAYER);
        self.mouse_shown_before_pause.set(Self::suspend());
        KeyMap::push_handler(self.event_handler_rc());
        self.add(UserCommand::Enter);
        self.add(UserCommand::Cancel);
        self.add(UserCommand::Pause);
        window3_d_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        window3_d_update(self);
        if !Mouse::is_enabled() {
            Mouse::set_is_enabled(true);
        }
        if self.destroy_pending.get() {
            WindowManager::destroy(Some(&self.window3_d_rc()));
        }
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::window_control_on_mouse_button(self, mouse_event)
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        _sender: Option<&Rc<dyn WindowControl>>,
        _value: i32,
    ) -> bool {
        if command == WindowCommand::ConfirmAccepted {
            KeyMap::send_event(UserCommand::ExitGame, false);
            Self::resume(self.mouse_shown_before_pause.get());
            self.release_mouse();
            self.destroy_pending.set(true);
        }
        false
    }
    fn draw(&self) {
        NeuroNet::flush_controls();
        window_control_draw(self);
    }
}

impl WindowControl for NeuroNetPause {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn show_at(&self, offset: Vec3) {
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
            let button_index = self.find_button(sender);
            if button_index != -1 {
                self.perform_action(self.button_actions.get()[button_index as usize]);
            }
        }
        false
    }
}

impl IDataViewOwner for NeuroNetPause {}

impl EventIHandler for NeuroNetPause {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        match event {
            UserCommand::Cancel | UserCommand::Enter | UserCommand::Pause => {
                self.perform_action(PauseAction::Resume);
                true
            }
            _ => false,
        }
    }
}

pub struct NeuroNetPauseControlSet {
    pub this: Weak<Self>,
    pub title: Rc<dyn TextControl>,
    pub buttons: Vec<Rc<dyn WireButtonControl>>,
    pub button_texts: Vec<Rc<dyn TextControl>>,
}

impl NeuroNetPauseControlSet {
    pub fn new(window: &Rc<NeuroNetPause>, button_count: i32) -> Rc<Self> {
        let zero = Vec3::new(0.0, 0.0, 0.0);
        window.create_static(
            Some("Pause_BlackPlane"),
            StaticSpec {
                model: Some(WindowManager::BLACK_PLANE),
                position: Vec3::new(0.0, 0.0, -1.0),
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
            Some("PauseFrame"),
            StaticSpec {
                model: Some("Interface\\NeuroNet\\Options\\escapewindow2.cmp"),
                position: Vec3::new(0.0, 0.009000003, -1.0),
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
        let title = window.create_text(
            Some("PauseTitle"),
            TextSpec {
                font: Some("PageHeader"),
                position: Vec3::new(-1.4901161e-8, 0.22000001, -1.0),
                hardpoint: None,
                width: 0.35,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            false,
        );
        let (first_row_y, row_spacing) = if button_count == 4 {
            (0.12837501f32, 0.096250005f32)
        } else {
            (0.149, 0.0825)
        };
        let mut buttons = Vec::new();
        let mut button_texts = Vec::new();
        for button_index in 0..button_count {
            let y = first_row_y - button_index as f32 * row_spacing;
            let (name, text_name) = (
                format!("PauseButtonBox{button_index}"),
                format!("PauseButtonText{button_index}"),
            );
            let button = window.create_button(
                Some(&name),
                WireButtonSpec {
                    sound: None,
                    position: Vec3::new(0.0, y, -1.0),
                    size: Vec3::new(0.175, 0.028, 0.0),
                    white: false,
                    tool_tip: StringId::None,
                    command: UserCommand::None,
                    sides: None,
                },
            );
            if button_index == button_count - 1 {
                button.wire_static_control_base().flush.set(true);
            }
            buttons.push(button);
            let text_position = Vec3::new(1.0244548e-8, y + 0.005, -1.0);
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
            title,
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
