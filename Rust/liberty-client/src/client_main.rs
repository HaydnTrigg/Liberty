use crate::ClientConfig;
use crate::CommandLine;
use crate::DALibrary;
use crate::GameState;
use crate::ListServer;
use crate::LoginManager;
use crate::Modal;
use crate::PerformanceOptions;
use crate::Product;
use crate::ServerLocation;
use crate::WaitResult;
use crate::bases::CharacterScripts;
use crate::bases::GameEnvironment;
use crate::bases::GameEnvironmentKind;
use crate::bases::Gameflow;
use crate::bases::MissionBriefing;
use crate::common::AlchemyLibraries;
use crate::common::ArchetypeClientFactory;
use crate::common::ArchetypeClientIniSound;
use crate::common::DisplayManager;
use crate::common::DisplayMode;
use crate::common::EffectArchetype;
use crate::common::Font;
use crate::common::FrameTiming;
use crate::common::GraphLibrary;
use crate::common::Letterbox;
use crate::common::ModelLibraryRegister;
use crate::common::Mouse;
use crate::common::OpenGl;
use crate::common::ResourceStrings;
use crate::common::Sound;
use crate::common::VoiceProfile;
use crate::flight::DebrisType;
use crate::flight::EffectSystem;
use crate::flight::Hud;
use crate::flight::Space;
use crate::interface::ButtonIcons;
use crate::interface::EventIHandler;
use crate::interface::Image;
use crate::interface::ImageBase;
use crate::interface::InterfaceSound;
use crate::interface::Intro;
use crate::interface::IntroReturnMode;
use crate::interface::KeyMap;
use crate::interface::LoadingScreen;
use crate::interface::MoviePicture;
use crate::interface::RichText;
use crate::interface::UIScrollBase;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::WindowManager;
use crate::remote_server::RemoteGameServer;
use crate::screens::Chat;
use crate::screens::GeneralDialogs;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetExit;
use crate::screens::NeuroNetPause;
use crate::screens::NeuroNetPreferences;
use crate::screens::Player;
use crate::screens::Rollover;
use crate::screens::ToolTip;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_files::ini::Numbers;
use liberty_game::GameRandom;
use liberty_game::common::ArchetypeIClientObjectFactory;
use liberty_game::common::CharacterId;
use liberty_game::common::DataConfig;
use liberty_game::common::DataConfigProgressCallback;
use liberty_game::common::DataConfigProgressCallbackBase;
use liberty_game::common::IdMaker;
use liberty_game::common::LoadingProgress;
use liberty_game::common::NicknameId;
use liberty_game::common::ReputationVibe;
use liberty_game::common::RichTextContext;
use liberty_game::common::RichTextLayout;
use liberty_game::common::ServerClock;
use liberty_game::common::StringCache;
use liberty_game::common::StringId;
use liberty_game::common::Timing;
use liberty_game::server::IChatServer;
use liberty_game::server::IServer;
use liberty_game::server::Pause;
use liberty_game::server::SessionSettings;
use liberty_graphics::RenderPipelineRef;
use liberty_platform::Cursor;
use liberty_platform::DialogResult;
use liberty_platform::GameWindow;
#[cfg(not(target_arch = "wasm32"))]
use liberty_platform::Host;
use liberty_platform::Log;
use liberty_platform::MessageBox;
use liberty_platform::MessageBoxStyle;
use liberty_platform::SystemCommand;
use liberty_platform::VirtualKey;
use liberty_platform::WindowIcon;
use liberty_platform::WindowMessage;
use liberty_platform::clock;
use liberty_platform::eq_ignore_case;
use liberty_platform::interop::user32;
use liberty_rendering::interop::RenderHost;
use liberty_video::MoviePlayer;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CLIENT_MAIN_SERVER: RefCell<Option<Rc<dyn IServer>>> = RefCell::new(Default::default());
    static CLIENT_MAIN_LAST_SERVER: RefCell<Option<Rc<dyn IServer>>> = RefCell::new(Default::default());
    static CLIENT_MAIN_ROOT_WINDOW: RefCell<Option<Rc<dyn Window3D>>> = RefCell::new(Default::default());
    static CLIENT_MAIN_PENDING_STATE: Cell<GameState> = Cell::new(Default::default());
    static CLIENT_MAIN_MAIN_LOOP_RUNNING: Cell<bool> = Cell::new(Default::default());
    static CLIENT_MAIN_QUIT_REQUESTED: Cell<bool> = Cell::new(Default::default());
    static CLIENT_MAIN_CHARACTER_ID: RefCell<CharacterId> = RefCell::new(Default::default());
    static CLIENT_MAIN_APPLICATION_RUNNING: Cell<bool> = const { Cell::new(true) };
    static CLIENT_MAIN_APPLICATION_ACTIVE: Cell<bool> = const { Cell::new(true) };
    static CLIENT_MAIN_MAIN_WINDOW: Cell<isize> = Cell::new(Default::default());
    static CLIENT_MAIN_EXE_MODULE: Cell<isize> = Cell::new(Default::default());
    static CLIENT_MAIN_CURRENT_ENVIRONMENT: RefCell<Option<Rc<dyn GameEnvironment>>> = RefCell::new(Default::default());
    static CLIENT_MAIN_CLIENT_VERSION: Cell<u32> = Cell::new(Default::default());
    static CLIENT_MAIN_ZERO_DIFFICULTY_SCALE: Cell<bool> = Cell::new(Default::default());
    static CLIENT_MAIN_MUTED: Cell<bool> = Cell::new(Default::default());
    static CLIENT_MAIN_MOVIES: Cell<Option<bool>> = const { Cell::new(None) };
    static CLIENT_MAIN_SERVER_CONNECTED: Cell<bool> = Cell::new(Default::default());
    static CLIENT_MAIN_SERVER_CONNECTION_LOST: Cell<bool> = Cell::new(Default::default());
    static CLIENT_MAIN_RETURN_TO_INTRO: Cell<bool> = Cell::new(Default::default());
    static CLIENT_MAIN_LOOP_ENDED: Cell<bool> = const { Cell::new(true) };
    static CLIENT_MAIN_REPORTED_PAUSE: Cell<bool> = const { Cell::new(false) };
    static CLIENT_MAIN_SHUTDOWN_NEEDED: Cell<bool> = const { Cell::new(false) };
    static CLIENT_MAIN_EXIT_CODE: Cell<i32> = const { Cell::new(1) };
    static CLIENT_MAIN_CHAT_SERVER: RefCell<Option<Rc<dyn IChatServer>>> = RefCell::new(Default::default());
}

pub struct ClientMain;

impl ClientMain {
    const HIT_TEST_CLIENT: i32 = 1;
    pub const FATAL_CAPTION_TEXT_ID: StringId = StringId(209);
    pub const WARNING_CAPTION_TEXT_ID: StringId = StringId(210);
    pub const NO3_D_CARD_TEXT_ID: StringId = StringId(201);
    pub const NO_DIRECT_X_TEXT_ID: StringId = StringId(215);
    pub const CONNECTION_LOST_TEXT_ID: StringId = StringId(1847);
    pub const FILE_OPEN_FAILED_TEXT_ID: StringId = StringId(200);
    pub const GAME_ICON_ID: u16 = 32512;
    pub const GAME_ICON_FILE: &str = "liberty.ico";
    fn with_static_server<R>(f: impl FnOnce(&RefCell<Option<Rc<dyn IServer>>>) -> R) -> R {
        CLIENT_MAIN_SERVER.with(f)
    }
    pub fn with_last_server<R>(f: impl FnOnce(&RefCell<Option<Rc<dyn IServer>>>) -> R) -> R {
        CLIENT_MAIN_LAST_SERVER.with(f)
    }
    pub fn with_root_window<R>(f: impl FnOnce(&RefCell<Option<Rc<dyn Window3D>>>) -> R) -> R {
        CLIENT_MAIN_ROOT_WINDOW.with(f)
    }
    pub fn pending_state() -> GameState {
        CLIENT_MAIN_PENDING_STATE.with(Cell::get)
    }
    pub fn set_pending_state(value: GameState) {
        CLIENT_MAIN_PENDING_STATE.with(|cell| cell.set(value));
    }
    pub fn main_loop_running() -> bool {
        CLIENT_MAIN_MAIN_LOOP_RUNNING.with(Cell::get)
    }
    pub fn set_main_loop_running(value: bool) {
        CLIENT_MAIN_MAIN_LOOP_RUNNING.with(|cell| cell.set(value));
    }
    pub fn quit_requested() -> bool {
        CLIENT_MAIN_QUIT_REQUESTED.with(Cell::get)
    }
    pub fn set_quit_requested(value: bool) {
        CLIENT_MAIN_QUIT_REQUESTED.with(|cell| cell.set(value));
    }
    pub fn with_character_id<R>(f: impl FnOnce(&RefCell<CharacterId>) -> R) -> R {
        CLIENT_MAIN_CHARACTER_ID.with(f)
    }
    pub fn application_running() -> bool {
        CLIENT_MAIN_APPLICATION_RUNNING.with(Cell::get)
    }
    pub fn set_application_running(value: bool) {
        CLIENT_MAIN_APPLICATION_RUNNING.with(|cell| cell.set(value));
    }
    pub fn application_active() -> bool {
        CLIENT_MAIN_APPLICATION_ACTIVE.with(Cell::get)
    }
    pub fn set_application_active(value: bool) {
        CLIENT_MAIN_APPLICATION_ACTIVE.with(|cell| cell.set(value));
    }
    pub fn main_window() -> isize {
        CLIENT_MAIN_MAIN_WINDOW.with(Cell::get)
    }
    pub fn set_main_window(value: isize) {
        CLIENT_MAIN_MAIN_WINDOW.with(|cell| cell.set(value));
    }
    pub fn exe_module() -> isize {
        CLIENT_MAIN_EXE_MODULE.with(Cell::get)
    }
    pub fn set_exe_module(value: isize) {
        CLIENT_MAIN_EXE_MODULE.with(|cell| cell.set(value));
    }
    pub fn with_current_environment<R>(
        f: impl FnOnce(&RefCell<Option<Rc<dyn GameEnvironment>>>) -> R,
    ) -> R {
        CLIENT_MAIN_CURRENT_ENVIRONMENT.with(f)
    }
    pub fn client_version() -> u32 {
        CLIENT_MAIN_CLIENT_VERSION.with(Cell::get)
    }
    pub fn is_compatible(version: u32) -> bool {
        liberty_network::RELEASE == 0 || version == Self::client_version()
    }
    pub fn set_client_version(value: u32) {
        CLIENT_MAIN_CLIENT_VERSION.with(|cell| cell.set(value));
    }
    pub fn zero_difficulty_scale() -> bool {
        CLIENT_MAIN_ZERO_DIFFICULTY_SCALE.with(Cell::get)
    }
    pub fn set_zero_difficulty_scale(value: bool) {
        CLIENT_MAIN_ZERO_DIFFICULTY_SCALE.with(|cell| cell.set(value));
    }
    pub fn muted() -> bool {
        CLIENT_MAIN_MUTED.with(Cell::get)
    }
    pub fn set_muted(value: bool) {
        CLIENT_MAIN_MUTED.with(|cell| cell.set(value));
    }
    pub fn server_connected() -> bool {
        CLIENT_MAIN_SERVER_CONNECTED.with(Cell::get)
    }
    pub fn set_server_connected(value: bool) {
        CLIENT_MAIN_SERVER_CONNECTED.with(|cell| cell.set(value));
    }
    pub fn server_connection_lost() -> bool {
        CLIENT_MAIN_SERVER_CONNECTION_LOST.with(Cell::get)
    }
    pub fn set_server_connection_lost(value: bool) {
        CLIENT_MAIN_SERVER_CONNECTION_LOST.with(|cell| cell.set(value));
    }
    pub fn return_to_intro() -> bool {
        CLIENT_MAIN_RETURN_TO_INTRO.with(Cell::get)
    }
    pub fn set_return_to_intro(value: bool) {
        CLIENT_MAIN_RETURN_TO_INTRO.with(|cell| cell.set(value));
    }
    pub fn with_chat_server<R>(f: impl FnOnce(&RefCell<Option<Rc<dyn IChatServer>>>) -> R) -> R {
        CLIENT_MAIN_CHAT_SERVER.with(f)
    }
    pub fn in_intro() -> bool {
        Self::current_environment()
            .is_some_and(|environment| environment.get_kind() == GameEnvironmentKind::Intro)
    }
    pub fn pump_messages() -> bool {
        GameWindow::pump()
    }
    pub fn request_return_to_intro() {
        Self::set_return_to_intro(true);
    }
    pub fn set_character(id: CharacterId, skip_autosave: bool) {
        if id.is_valid() {
            Self::set_pending_state(GameState::Character);
            Self::with_character_id(|cell| *cell.borrow_mut() = id);
            if skip_autosave {
                Self::server().character_skip_autosave(Player::client_id());
            }
        }
    }
    pub async fn get_initial_state() -> GameState {
        #[cfg(feature = "testing")]
        if let Some(test_state) = crate::test::TestDriver::boot_into_save().await {
            return test_state;
        }

        let manager = LoginManager::instance();
        let named = !manager.account_name.borrow().is_empty()
            && !manager.character_name.borrow().is_empty();
        if !named
            || !(ListServer::location() == ServerLocation::Local
                || LoginManager::is_server_valid(Some(&manager.server)))
        {
            return GameState::Intro;
        }

        let ini_file = ClientConfig::current().ini_file.borrow().clone();
        if ListServer::join_and_login(&ini_file).await
            && manager.request_characters().await != WaitResult::None
            && manager.select_named_character().await
        {
            return if Player::is_docked() {
                GameState::Base
            } else {
                GameState::Space
            };
        }

        Log::error(Product::ENVIRONMENT_ERROR);
        GameState::Quit
    }
    pub fn shutdown() {
        Modal::clear();
        LoadingScreen::destroy();
        let environment = Self::with_current_environment(|cell| cell.borrow().clone());
        if let Some(environment) = environment {
            environment.leave();
            Self::set_current_environment(None);
        }
        ListServer::disconnect();
        LoginManager::instance().reset();
        Intro::get().shutdown();
        Gameflow::get().shutdown();
        Space::get_environment().shutdown();
        MissionBriefing::get().shutdown();
        CharacterScripts::shutdown_instance();
        let tool_tip = ToolTip::with_window(|cell| cell.borrow().clone());
        if let Some(tool_tip) = tool_tip {
            tool_tip.on_close();
            tool_tip.delete();
        }
        Rollover::destroy();
        Chat::shutdown();
        NeuroNet::destroy();
        ButtonIcons::unload();
        let root_window = Self::with_root_window(|cell| cell.borrow().clone());
        if root_window.is_some() {
            WindowManager::destroy(root_window.as_ref());
        }

        WindowManager::shutdown();
        InterfaceSound::shutdown();
        Sound::shutdown();
        DataConfig::shutdown();
        GraphLibrary::shutdown();
        EffectSystem::shutdown();
        EffectSystem::clear_shape_files();
        UIScrollBase::free_shapes();
        Font::shutdown();
        RichTextLayout::shutdown();
        DebrisType::shutdown();
        EffectArchetype::shutdown();
        VoiceProfile::shutdown();
        ArchetypeClientIniSound::shutdown();
        DisplayManager::shutdown(false);
        PerformanceOptions::shutdown();
        if ReputationVibe::count() != 0 {
            Log::warning(&format!(
                "{} reputation entries left at shutdown",
                ReputationVibe::count()
            ));
        }
        ModelLibraryRegister::release_all();
        AlchemyLibraries::shutdown();
        DataFolder::close();
        DALibrary::shutdown();
        LoginManager::instance().cleanup();
        IdMaker::shutdown();
        StringCache::shutdown();
    }
    pub fn window_message(
        message: WindowMessage,
        w_param: usize,
        _l_param: isize,
    ) -> (bool, isize) {
        match message {
            WindowMessage::EraseBackground => {
                if DisplayManager::is_device_ready() {
                    return (true, 1);
                }
            }
            WindowMessage::ActivateApp => {
                Self::set_application_active(w_param == 1);
                let config = ClientConfig::current();
                Self::set_application_running(
                    SessionSettings::current().pause == Pause::Never
                        || (config.run_inactive.get()
                            && config.display.window_mode.get().is_windowed())
                        || Self::application_active(),
                );
                DisplayManager::activate(Self::application_active());
            }
            WindowMessage::SystemKeyUp => return (true, 0),
            WindowMessage::NonClientHitTest => {
                if !ClientConfig::current()
                    .display
                    .window_mode
                    .get()
                    .is_windowed()
                {
                    return (true, Self::HIT_TEST_CLIENT as isize);
                }
            }
            WindowMessage::SystemCommand => match SystemCommand(w_param as u32) {
                SystemCommand::ScreenSave => return (true, 0),
                SystemCommand::Close if DisplayManager::is_in_scene() => {
                    if GeneralDialogs::get_error().is_none()
                        && !GeneralDialogs::is_network_operation_open()
                    {
                        if Self::main_loop_running() {
                            NeuroNetExit::open();
                        } else {
                            Self::set_quit_requested(true);
                        }
                    }
                    return (true, 0);
                }
                _ => {}
            },
            _ => {}
        }
        (false, 0)
    }
    pub async fn switch_environment(
        state: GameState,
        current: Option<Rc<dyn GameEnvironment>>,
    ) -> Option<Rc<dyn GameEnvironment>> {
        let mut environment = current;
        LoadingProgress::refresh();
        match state {
            GameState::Character => {
                LoadingScreen::set_clear(true);
                LoadingScreen::show();
                Self::leave_environment(environment.as_ref());
                ListServer::disconnect();
                let ini_file = ClientConfig::current().ini_file.borrow().clone();
                if ListServer::join_and_login(&ini_file).await
                    && LoginManager::instance().request_characters().await != WaitResult::None
                {
                    let id = Self::with_character_id(|cell| cell.borrow().clone());
                    if !LoginManager::instance().select_character(&id).await {
                        Log::warning(&format!(
                            "Selection of character id {} failed",
                            id.file_name()
                        ));
                        Self::set_return_to_intro(true);
                    } else if Player::is_docked() {
                        environment = Self::enter_environment(Gameflow::get(), true).await;
                    } else {
                        environment =
                            Self::enter_environment(Space::get_environment(), false).await;
                    }
                }
            }
            GameState::Briefing => {
                LoadingScreen::set_clear(true);
                LoadingScreen::show();
                Self::leave_environment(environment.as_ref());
                environment = Self::enter_environment(MissionBriefing::get(), false).await;
            }
            GameState::Space => {
                LoadingScreen::set_clear(true);
                LoadingScreen::show();
                Self::leave_environment(environment.as_ref());
                environment = Self::enter_environment(Space::get_environment(), false).await;
            }
            GameState::Base => {
                LoadingScreen::set_clear(true);
                LoadingScreen::show();
                let from_intro = environment
                    .as_ref()
                    .is_none_or(|environment| environment.get_kind() == GameEnvironmentKind::Intro);
                if WindowManager::find(Some("NN_Preferences")).is_none() {
                    WindowManager::set_neuro_net_dialog_open(false);
                }
                Self::leave_environment(environment.as_ref());
                environment = Self::enter_environment(Gameflow::get(), from_intro).await;
            }
            GameState::Intro => {
                Self::leave_environment(environment.as_ref());
                let intro = Intro::get();
                intro.enter(false).await;
                environment = Some(intro);
            }
            GameState::Quit => {
                Self::leave_environment(environment.as_ref());
                environment = None;
                user32::post_quit_message(0);
            }
            _ => {}
        }
        LoadingProgress::refresh();
        environment
    }
    pub async fn update(elapsed: f64) {
        let mut state = GameState::None;
        if !FrameTiming::is_game_suspended() {
            Timing::update_global_time(elapsed);
            ServerClock::advance(FrameTiming::real_delta());
        } else {
            ServerClock::hold();
        }
        Letterbox::tick(FrameTiming::get_delta() as f32);

        let server = Self::with_static_server(|cell| cell.borrow().clone());
        let previous = Self::with_last_server(|cell| cell.replace(server.clone()));
        let server_changed = previous
            .as_ref()
            .map(Rc::as_ptr)
            .map(|server| server as *const ())
            != server
                .as_ref()
                .map(Rc::as_ptr)
                .map(|server| server as *const ());
        drop(previous);
        drop(server);
        if server_changed {
            ServerClock::reset();
        }

        if !Self::return_to_intro()
            && ListServer::location() == ServerLocation::Remote
            && Self::server_connection_lost()
        {
            if Self::server_connected() {
                GeneralDialogs::show_error(Self::CONNECTION_LOST_TEXT_ID, false).await;
            }
            Self::set_server_connection_lost(false);
            Self::set_server_connected(false);
            ListServer::disconnect();
            if !Intro::in_server_select() {
                Intro::set_return_mode(IntroReturnMode::ServerList);
                Self::set_return_to_intro(true);
            }
        }

        WindowManager::update(elapsed);
        Modal::settle().await;
        if Self::has_server() {
            let paused = FrameTiming::is_suspended() || FrameTiming::pause_count() != 0;
            if server_changed || paused != CLIENT_MAIN_REPORTED_PAUSE.get() {
                CLIENT_MAIN_REPORTED_PAUSE.set(paused);
                Self::server().pause(Player::client_id(), paused);
            }
            if let Some(sent) = ServerClock::ping() {
                Self::server().clock_ping(Player::client_id(), sent);
            }
            Self::server().update();
        }

        let environment = Self::with_current_environment(|cell| cell.borrow().clone());
        let in_intro_focus = environment.as_ref().is_some_and(|environment| {
            std::ptr::addr_eq(Rc::as_ptr(environment), Rc::as_ptr(&Intro::get()))
        });
        if server_changed && !Self::has_server() && !in_intro_focus {
            if ListServer::location() == ServerLocation::Remote {
                Intro::set_return_mode(IntroReturnMode::ServerList);
            }
            Self::set_return_to_intro(true);
        } else if let Some(environment) = environment
            && !Self::return_to_intro()
        {
            state = environment.update(elapsed as f32).await;
            Modal::settle().await;
        }

        #[cfg(feature = "testing")]
        {
            crate::test::TestDriver::update().await;
            Modal::settle().await;
        }

        if Self::return_to_intro() {
            state = GameState::Intro;
            Self::set_return_to_intro(false);
        }
        if Self::pending_state() != GameState::None {
            state = Self::pending_state();
            Self::set_pending_state(GameState::None);
        }
        if state != GameState::None {
            let environment = Self::switch_environment(state, Self::current_environment()).await;
            Self::set_current_environment(environment);
        }
        if Self::current_environment().is_none() {
            user32::post_quit_message(0);
        }
    }
    pub fn parse_options(command_line: &Rc<CommandLine>) {
        for word in command_line.words.borrow().iter() {
            if !word.starts_with(['+', '-']) {
                continue;
            }

            if eq_ignore_case(word, "--no-sound") {
                Self::set_muted(true);
                continue;
            }
            if eq_ignore_case(word, "--movies") {
                CLIENT_MAIN_MOVIES.set(Some(true));
                continue;
            }
            if eq_ignore_case(word, "--no-movies") {
                CLIENT_MAIN_MOVIES.set(Some(false));
                continue;
            }

            let mut letters = word[1..].chars();
            let option = letters.next();
            let value = letters.as_str();
            match option {
                Some('G' | 'g') => Self::set_zero_difficulty_scale(true),
                Some('P' | 'p') => {
                    let port = Numbers::parse_clamped_int(value);
                    if port != 0 {
                        RemoteGameServer::set_source_port(port as u16);
                    }
                }
                Some('S' | 's') => LoginManager::instance().add_server_address(Some(value)),
                _ => {}
            }
        }
    }
    pub fn make_version(major: u32, minor: u32, build: u32) -> u32 {
        (((major << 8) | (minor & 0xFF)) << 16) | (build & 0xFFFF)
    }
    #[cfg(not(target_arch = "wasm32"))]
    fn enter_exe_folder() {
        let folder = Host::base_directory();
        std::env::set_current_dir(&folder).unwrap_or_else(|error| {
            panic!("Cannot enter the folder {}: {error}", folder.display())
        });
    }
    #[cfg(target_arch = "wasm32")]
    fn enter_exe_folder() {}
    #[cfg(not(target_arch = "wasm32"))]
    fn start_vanilla_server() {
        let _ = std::process::Command::new("FLServer.exe").spawn();
    }
    #[cfg(target_arch = "wasm32")]
    fn start_vanilla_server() {}
    #[cfg(not(target_arch = "wasm32"))]
    fn exit() -> ! {
        Host::exit(1)
    }
    #[cfg(target_arch = "wasm32")]
    fn exit() -> ! {
        panic!("Liberty has ended.")
    }
    pub fn prepare() -> bool {
        Self::enter_exe_folder();
        DALibrary::set_configuration()
    }
    pub fn begin(command_line_text: &str, pipeline: Option<RenderPipelineRef>) -> bool {
        Self::enter_exe_folder();

        RichText::add_text_module("Text\\Resources.txt");

        let part = |text: &str| text.parse::<u32>().unwrap_or(0);
        Self::set_client_version(Self::make_version(
            part(env!("CARGO_PKG_VERSION_MAJOR")),
            part(env!("CARGO_PKG_VERSION_MINOR")),
            liberty_network::RELEASE,
        ));

        let command_line = CommandLine::new();
        command_line.parse(command_line_text);
        Self::parse_options(&command_line);
        let config = ClientConfig::current();
        config.load();
        if !FileSystem::exists(&FileSystem::join(
            &config.data_path.borrow(),
            "CHARACTERS\\ANIMATIONS\\FACIALMALE.ANM",
        )) {
            Self::start_vanilla_server();
            return false;
        }
        ListServer::load_settings(&config.ini_file.borrow());
        liberty_platform::fonts::use_embedded_fonts();

        let window = GameWindow::create(
            Some(WindowIcon {
                resource: Self::GAME_ICON_ID,
                image: FileSystem::read_all_bytes(Self::GAME_ICON_FILE).unwrap_or_default(),
            }),
            config.display.window_mode.get(),
            config.display.width.get() as i32,
            config.display.height.get() as i32,
            Box::new(|message, w_param, l_param, result| {
                let (handled, value) = Self::window_message(message, w_param, l_param);
                *result = value;
                handled
            }),
            Box::new(KeyMap::on_key),
            Box::new(Self::before_pump),
        );
        Self::set_main_window(window.handle());
        Cursor::show(false);

        CLIENT_MAIN_LOOP_ENDED.set(false);
        CLIENT_MAIN_SHUTDOWN_NEEDED.set(true);
        Modal::run(async move {
            if !Self::startup(&command_line, pipeline).await {
                CLIENT_MAIN_LOOP_ENDED.set(true);
                return;
            }
            Self::set_main_loop_running(true);
            if Self::quit_requested() {
                NeuroNetExit::open();
            }
            let state = Self::get_initial_state().await;
            let environment = Self::switch_environment(state, None).await;
            Self::set_current_environment(environment);
            KeyMap::activate_map(Some("IDR_ALWAYS_PRESENT"));
        });
        !CLIENT_MAIN_LOOP_ENDED.get()
    }
    pub fn frame() -> bool {
        if Modal::advance() {
            return true;
        }
        if CLIENT_MAIN_LOOP_ENDED.get() {
            return false;
        }
        Modal::run(async {
            FrameTiming::update();
            let elapsed = FrameTiming::get_delta();
            if !Self::pump_messages() {
                CLIENT_MAIN_EXIT_CODE.set(GameWindow::exit_code());
                CLIENT_MAIN_LOOP_ENDED.set(true);
                return;
            }
            Modal::settle().await;
            if Self::application_running() {
                Self::update(elapsed).await;
            } else {
                FrameTiming::hold();
                #[cfg(feature = "testing")]
                crate::test::TestDriver::inactive_frame();
            }
        });
        !CLIENT_MAIN_LOOP_ENDED.get()
    }
    pub fn end() -> i32 {
        if CLIENT_MAIN_SHUTDOWN_NEEDED.replace(false) {
            Self::shutdown();
        }
        CLIENT_MAIN_EXIT_CODE.get()
    }
    fn current_environment() -> Option<Rc<dyn GameEnvironment>> {
        Self::with_current_environment(|cell| cell.borrow().clone())
    }
    fn set_current_environment(environment: Option<Rc<dyn GameEnvironment>>) {
        let previous = Self::with_current_environment(|cell| cell.replace(environment));
        drop(previous);
    }
    fn leave_environment(environment: Option<&Rc<dyn GameEnvironment>>) {
        if let Some(environment) = environment {
            environment.leave();
        }
    }
    async fn enter_environment(
        environment: Rc<dyn GameEnvironment>,
        skip_arrival: bool,
    ) -> Option<Rc<dyn GameEnvironment>> {
        environment.enter(skip_arrival).await.then_some(environment)
    }
    fn create_window(name: &str) -> Option<Rc<dyn Window3D>> {
        WindowManager::create_window(Some(name.to_string()), Some(name.to_string()), None, None)
    }
    fn update_movie(movie: &RefCell<MoviePlayer>) -> bool {
        movie.borrow_mut().update()
    }
    #[cfg(feature = "testing")]
    fn skips_movies() -> bool {
        crate::test::TestDriver::skips_movies()
    }
    #[cfg(not(feature = "testing"))]
    fn skips_movies() -> bool {
        false
    }
    fn error_texts(
        id: StringId,
        text: Option<&str>,
        caption_id: StringId,
        fallback_caption: &str,
        fallback_message: &str,
    ) -> (String, String) {
        let mut caption = ResourceStrings::load(caption_id, 256);
        if caption.is_empty() {
            caption = fallback_caption.to_string();
        }
        let mut message = String::new();
        Self::format_error(&mut message, 4096, id, fallback_message, text);
        (message, caption)
    }
    pub fn before_pump() {
        Mouse::handle_events();
    }
    pub fn fatal_error(id: StringId, text: Option<&str>) -> ! {
        let (message, caption) = Self::error_texts(
            id,
            text,
            Self::FATAL_CAPTION_TEXT_ID,
            Product::FATAL_CAPTION,
            Product::FATAL_MESSAGE,
        );
        DisplayManager::shutdown(true);
        Cursor::show(true);
        MessageBox::show(
            Self::main_window(),
            Some(&message),
            Some(&caption),
            MessageBoxStyle::SetForeground | MessageBoxStyle::IconExclamation,
        );
        Self::exit()
    }
    pub fn critical_warning(id: StringId, text: Option<&str>) -> bool {
        let (message, caption) = Self::error_texts(
            id,
            text,
            Self::WARNING_CAPTION_TEXT_ID,
            Product::WARNING_CAPTION,
            Product::WARNING_MESSAGE,
        );

        Cursor::show(true);
        let style =
            MessageBoxStyle::SetForeground | MessageBoxStyle::IconQuestion | MessageBoxStyle::YesNo;
        if MessageBox::show(Self::main_window(), Some(&message), Some(&caption), style)
            != DialogResult::Yes
        {
            DisplayManager::shutdown(true);
            Self::exit();
        }
        Cursor::show(false);
        true
    }
    pub fn load_data(file: &str) {
        let mut ini = IniReader::new();
        if !ini.open(file) {
            return;
        }

        while ini.read_header() {
            if ini.is_header("Data") {
                while ini.read_value() {
                    if ini.is_value("fonts") {
                        Font::read_file(Some(&ini.value()));
                    } else if ini.is_value("rich_fonts") {
                        RichText::load_fonts(Some(&ini.value()));
                    } else if ini.is_value("sounds") {
                        ArchetypeClientIniSound::load_file(&DataFolder::path(&ini.value()), false);
                    } else if ini.is_value("voices") {
                        VoiceProfile::load_file(&DataFolder::path(&ini.value()));
                    } else if ini.is_value("effects") {
                        EffectArchetype::load(&DataFolder::path(&ini.value()), false);
                    } else if ini.is_value("effect_shapes") {
                        EffectSystem::add_shape_file(Some(&DataFolder::path(&ini.value())));
                    } else if ini.is_value("debris") {
                        DebrisType::load(&DataFolder::path(&ini.value()), false);
                    } else if ini.is_value("intro") {
                        Intro::load_ini(Some(&DataFolder::path(&ini.value())));
                    } else if ini.is_value("HUD") {
                        Hud::set_file(Some(&DataFolder::path(&ini.value())));
                    } else if ini.is_value("igraph") {
                        GraphLibrary::load(&DataFolder::path(&ini.value()));
                    }
                }
            } else if ini.is_header("Resources") {
                while ini.read_value() {
                    if ini.is_value("Text") {
                        RichText::add_text_module(&ini.value());
                    }
                }
            }
        }
        Sound::read_config(&DataFolder::path("audio\\SoundCFG.ini"));
    }
    pub async fn startup(
        command_line: &Rc<CommandLine>,
        pipeline: Option<RenderPipelineRef>,
    ) -> bool {
        #[cfg(feature = "testing")]
        crate::test::TestDriver::start();
        if !DALibrary::startup(pipeline) {
            return false;
        }
        let config = ClientConfig::current();
        let data_path = config.data_path.borrow().clone();
        let ini_file = config.ini_file.borrow().clone();
        DataFolder::open(&data_path);
        if !Self::pump_messages() {
            return false;
        }

        if DataFolder::root().is_empty() {
            Log::error(&format!("could not find DATA directory ({data_path})"));
            return false;
        }
        if !RenderHost::started() {
            return Self::missing_component(Some("RenderHost.Pipeline"));
        }
        if !Self::pump_messages() {
            return false;
        }

        Timing::initialize();

        let mode = DisplayMode::new();
        NeuroNetPreferences::apply_defaults();
        PerformanceOptions::load("PerfOptions.ini", &mode);
        if let Some(movies) = CLIENT_MAIN_MOVIES.get() {
            PerformanceOptions::require_callback(PerformanceOptions::INTRO_MOVIES)
                .performance_options_callback_class_base()
                .value
                .set(f32::from(movies));
        }
        PerformanceOptions::apply_all();
        mode.parse(command_line);
        if !DisplayManager::initialize(Self::main_window(), &mode) {
            Self::fatal_error(Self::NO3_D_CARD_TEXT_ID, None);
        }
        PerformanceOptions::save("PerfOptions.ini");
        let movies = config.movie_files.borrow().clone();
        for movie in movies {
            if movie.is_empty()
                || Self::quit_requested()
                || Self::skips_movies()
                || !PerformanceOptions::intro_movies()
            {
                continue;
            }
            if !Self::play_movie(&format!("{data_path}\\{movie}")).await {
                return false;
            }
        }

        let color_bpp = config.display.color_bpp.get();
        let file = if color_bpp == 32 {
            "Interface/Intro/images/startupscreen_1280.tga"
        } else {
            "Interface/Intro/images/startupscreen_1280_16.bmp"
        };
        LoadingScreen::register();
        LoadingScreen::set_image(file);
        LoadingScreen::show();
        Self::draw_startup_screen(file);
        LoadingProgress::refresh();
        if !Self::pump_messages() {
            return false;
        }

        LoadingProgress::refresh();
        GameRandom::seed(clock::tick_count() as i32);
        if NicknameId::create(Some(Product::NAME)) == 0 {
            Log::error("Failed to make the client's nickname id: there is no IdMaker instance.");
            return false;
        }
        LoadingProgress::refresh();

        let factory: Rc<dyn ArchetypeIClientObjectFactory> = ArchetypeClientFactory::instance();
        let pump: Rc<dyn DataConfigProgressCallback> = ClientMainDataConfigPump::new();
        if !DataConfig::startup(&ini_file, Some(&factory), Some(&pump)) {
            return false;
        }
        LoadingProgress::refresh();
        if !Self::pump_messages() {
            return false;
        }

        Chat::register_styles();
        Self::load_data(&ini_file);
        if !Self::pump_messages() {
            return false;
        }

        LoadingProgress::refresh();
        WindowManager::initialize(
            DisplayManager::screen_width(),
            DisplayManager::screen_height(),
        );
        InterfaceSound::startup();
        let root_window = Self::create_window("WinDebug");
        Self::with_root_window(|cell| *cell.borrow_mut() = root_window);
        if !Self::pump_messages() {
            return false;
        }
        Intro::get().init();
        if !Self::pump_messages() {
            return false;
        }
        Space::get_environment().init();
        if !Self::pump_messages() {
            return false;
        }
        Gameflow::get().init();
        MissionBriefing::get().init();
        RichTextLayout::initialize(DisplayManager::layout_height());
        RichTextLayout::reinitialize_fonts();
        RichTextContext::set_image_root(data_path);
        Chat::startup();
        Self::create_window("ToolTip");
        Self::create_window("Rollover");
        LoadingProgress::refresh();
        EffectSystem::load_shapes();
        LoadingProgress::refresh();
        FrameTiming::update();
        LoadingScreen::start();
        true
    }
    pub fn load_text(text_id: StringId, buffer: &mut String, max_length: i32) {
        *buffer = ResourceStrings::load(text_id, max_length);
    }
    pub fn format_error(
        message: &mut String,
        size: i32,
        id: StringId,
        fallback: &str,
        text: Option<&str>,
    ) {
        *message = ResourceStrings::load(id, size);
        if message.is_empty() {
            *message = fallback.to_string();
        }
        if let Some(text) = text {
            message.push_str("\n\n");
            let length = message.encode_utf16().count() as i32;
            let units: Vec<u16> = text.encode_utf16().collect();
            let kept = (size - length - 1).clamp(0, units.len() as i32) as usize;
            message.push_str(&String::from_utf16_lossy(&units[..kept]));
        }
    }
    pub fn missing_component(name: Option<&str>) -> bool {
        Log::error(&format!("missing component ({})", name.unwrap_or("")));
        false
    }
    pub fn draw_startup_screen(file: &str) {
        let image = Image::new();
        OpenGl::set_viewport_to_camera(None);
        OpenGl::clear_color(0.0, 0.0, 0.0, 1.0);
        if image.load(file) {
            for _ in 0..2 {
                if DisplayManager::begin_scene() {
                    OpenGl::clear(true, true);
                    image.draw();
                    DisplayManager::end_scene();
                    DisplayManager::swap_buffers();
                }
            }
        }
        image.release();
        image.delete();
    }
    pub async fn play_movie(path: &str) -> bool {
        let movie = Rc::new(RefCell::new(MoviePlayer::open(path)));
        let skipped = movie.clone();
        let window = GameWindow::main();
        let subscription = window.map(|window| {
            window.add_key_down(Box::new(move |key| {
                if key == VirtualKey::Escape || key == VirtualKey::Shift {
                    skipped.borrow_mut().skip();
                }
            }))
        });
        let picture = MoviePicture::new();
        let mut shown_frame_number = 0;
        let mut running = true;
        while !Self::quit_requested() && Self::update_movie(&movie) {
            let frames_shown = movie.borrow().frames_shown();
            if frames_shown != shown_frame_number {
                shown_frame_number = frames_shown;
                picture.show(movie.borrow().frame());
            }
            #[cfg(feature = "testing")]
            crate::test::TestDriver::movie_update(&movie.borrow());
            if !Self::pump_messages() {
                running = false;
                break;
            }
            Modal::next_frame().await;
        }
        if let (Some(window), Some(subscription)) = (window, subscription) {
            window.remove_key_down(subscription);
        }
        picture.delete();
        running
    }
    pub fn server() -> Rc<dyn IServer> {
        Self::with_static_server(|cell| cell.borrow().clone()).expect("The client has no server.")
    }
    pub fn set_server(value: Option<Rc<dyn IServer>>) {
        let previous = Self::with_static_server(|cell| cell.replace(value));
        drop(previous);
    }
    pub fn has_server() -> bool {
        Self::with_static_server(|cell| cell.borrow().is_some())
    }
}

#[derive(Default)]
pub struct ClientMainApplicationHandler {
    pub this: Weak<Self>,
}

impl ClientMainApplicationHandler {
    pub fn new() -> Rc<Self> {
        let handler = Rc::new_cyclic(|this| Self { this: this.clone() });
        for event in [
            UserCommand::ExitGame,
            UserCommand::Pause,
            UserCommand::Reset,
            UserCommand::Fullscreen,
            UserCommand::ScreenShot,
        ] {
            handler.add(event);
        }
        handler
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl EventIHandler for ClientMainApplicationHandler {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        match event {
            UserCommand::ExitGame => {
                ClientMain::set_return_to_intro(true);
                true
            }
            UserCommand::Pause => {
                NeuroNetPause::open();
                true
            }
            UserCommand::ScreenShot => {
                DisplayManager::save_screen_shot();
                true
            }
            UserCommand::Reset => true,
            _ => false,
        }
    }
}

#[derive(Default)]
pub struct ClientMainDataConfigPump {
    pub this: Weak<Self>,
    pub base: DataConfigProgressCallbackBase,
}

impl ClientMainDataConfigPump {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: DataConfigProgressCallbackBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl DataConfigProgressCallback for ClientMainDataConfigPump {
    fn data_config_progress_callback_base(&self) -> &DataConfigProgressCallbackBase {
        &self.base
    }
    fn data_config_progress_callback_rc(&self) -> Rc<dyn DataConfigProgressCallback> {
        self.rc()
    }
    fn progress(&self) -> bool {
        ClientMain::pump_messages()
    }
}
