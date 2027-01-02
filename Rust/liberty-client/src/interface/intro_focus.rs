use crate::ClientConfig;
use crate::GameState;
use crate::ListServer;
use crate::LoginManager;
use crate::ModalFuture;
use crate::ServerLocation;
use crate::WaitResult;
use crate::bases::BaseCameraImpl;
use crate::bases::BaseSupport;
use crate::bases::GameEnvironment;
use crate::bases::GameEnvironmentBase;
use crate::bases::GameEnvironmentKind;
use crate::bases::LocationController;
use crate::bases::NavBar;
use crate::bases::ScriptSequenceController;
use crate::bases::SupportObjectBase;
use crate::common::DisplayManager;
use crate::common::FrameTiming;
use crate::common::Letterbox;
use crate::common::ModelLibraryRegister;
use crate::common::Mouse;
use crate::common::OpenGl;
use crate::common::ScreenFade;
use crate::common::Sound;
use crate::common::SoundViewMode;
use crate::interface::Image;
use crate::interface::ImageBase;
use crate::interface::Intro;
use crate::interface::IntroReturnMode;
use crate::interface::IntroState;
use crate::interface::LoadingScreen;
use crate::interface::Window3D;
use crate::interface::WindowManager;
use crate::interface::same_window;
use crate::screens::Chat;
use crate::screens::Player;
use liberty_engine::cameras::IRenderCamera;
use liberty_game::common::BaseId;
use liberty_game::common::CharacterId;
use liberty_game::common::LoadingProgress;
use liberty_game::common::PlayerAccount;
use liberty_game::common::RoomId;
use liberty_game::common::Universe;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct IntroFocus {
    pub this: Weak<Self>,
    pub base: GameEnvironmentBase,
    pub state: Cell<IntroState>,
    pub previous_state: Cell<IntroState>,
    pub character: RefCell<CharacterId>,
    pub character_set: Cell<bool>,
    pub image: Rc<Image>,
    pub open_page: RefCell<Option<Rc<dyn Window3D>>>,
    pub bar_made: Cell<bool>,
    pub multiplayer: Cell<bool>,
    pub scene_time: Cell<f32>,
    pub entered_mode: Cell<IntroReturnMode>,
}

impl IntroFocus {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GameEnvironmentBase::new(),
            state: Cell::new(IntroState::None),
            previous_state: Cell::new(IntroState::None),
            character: RefCell::new(CharacterId::new()),
            character_set: Cell::new(false),
            image: Image::new(),
            open_page: RefCell::new(None),
            bar_made: Cell::new(false),
            multiplayer: Cell::new(false),
            scene_time: Cell::new(0.0),
            entered_mode: Cell::new(IntroReturnMode::None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    async fn enter_intro(&self) -> bool {
        ListServer::disconnect();
        Player::clear_group_mission();
        LoginManager::instance().reset();
        self.character_set.set(false);
        self.previous_state.set(IntroState::None);
        self.entered_mode.set(Intro::static_return_mode());
        Intro::set_static_return_mode(IntroReturnMode::None);
        let entered_mode = self.entered_mode.get();
        if entered_mode == IntroReturnMode::None {
            self.state.set(IntroState::Menu);
            if !self.start_single_player().await {
                self.state.set(IntroState::Quit);
            }
        } else if entered_mode == IntroReturnMode::Characters
            || entered_mode == IntroReturnMode::Respawn
        {
            self.state.set(IntroState::Return);
        } else if entered_mode == IntroReturnMode::ServerList {
            self.state.set(IntroState::Servers);
        } else if !self.start_single_player().await {
            self.state.set(IntroState::Quit);
        }

        *self.open_page.borrow_mut() = None;
        let screen_logo = Intro::with_screen_logo(|cell| cell.borrow().clone());
        self.image.load(&screen_logo);

        if !Intro::draw_scripts() || self.entered_mode.get() == IntroReturnMode::Respawn {
            return true;
        }
        LocationController::instance().offline.set(true);
        match Intro::intro_scene() {
            1 => self.start_scene(Some("Intro2_Base")).await,
            2 => self.start_scene(Some("Intro3_Base")).await,
            _ => self.start_scene(Some("Intro1_Base")).await,
        }
        true
    }
    async fn update_intro(&self, delta_time: f32) -> GameState {
        let mut result = GameState::None;
        let mut changed = false;
        while self.state.get() != self.previous_state.get() {
            changed = true;
            LoadingProgress::refresh();
            self.exit_state(self.previous_state.get());
            LoadingProgress::refresh();
            self.previous_state.set(self.state.get());
            self.enter_state(self.state.get()).await;
            LoadingProgress::refresh();
        }

        match self.state.get() {
            IntroState::Menu => {
                let selection = Intro::get_type_select().selection.get();
                if selection != IntroState::None {
                    self.state.set(selection);
                }
            }
            IntroState::Options => {
                let page = Intro::get_page_options();
                if page.is_done() {
                    self.state.set(page.get_next());
                    page.next_state.set(IntroState::None);
                }
            }
            IntroState::Game => {
                result = if Player::is_docked() {
                    GameState::Base
                } else {
                    GameState::Space
                };
            }
            IntroState::Servers => {
                let page = Intro::get_page_server_select();
                if page.next_state.get() != IntroState::None {
                    self.state.set(page.next_state.get());
                    page.next_state.set(IntroState::None);
                }
            }
            IntroState::Account => {
                let page = Intro::get_page_account_select();
                if page.next_state.get() != IntroState::None {
                    self.state.set(page.next_state.get());
                    page.next_state.set(IntroState::None);
                }
            }
            IntroState::Characters => {
                let page = Intro::get_page_character_select();
                if page.gone.get() {
                    if Intro::draw_scripts() {
                        self.stop_scene();
                    }
                    if self.entered_mode.get() == IntroReturnMode::Respawn {
                        LocationController::instance().offline.set(false);
                    }
                    page.load_now.set(true);
                }
                if page.next_state.get() != IntroState::None {
                    self.state.set(page.next_state.get());
                    *self.character.borrow_mut() = page.selected.borrow().clone();
                    self.character_set.set(true);
                }
            }
            IntroState::SingleCharacters => {
                let page = Intro::get_page_character_select_single();
                if page.gone.get() {
                    if Intro::draw_scripts() {
                        self.stop_scene();
                    }
                    page.load_now.set(true);
                }
                if page.next_state.get() != IntroState::None {
                    self.state.set(page.next_state.get());
                    *self.character.borrow_mut() = page.character.borrow().clone();
                    self.character_set.set(true);
                }
            }
            IntroState::NewCharacter => {
                if Intro::get_page_pilot_select().is_done() {
                    self.state
                        .set(Intro::get_page_pilot_select().next_state.get());
                }
            }
            IntroState::Quit => {
                result = GameState::Quit;
            }
            _ => {}
        }

        Sound::set_view_mode(SoundViewMode::CutScene);
        Sound::update_all(None, delta_time);
        if !changed && Intro::draw_scripts() {
            self.update_scene(delta_time).await;
        }
        result
    }
    pub async fn start_single_player(&self) -> bool {
        ListServer::set_location(ServerLocation::Local);
        self.multiplayer.set(false);
        Chat::destroy_message_window();
        let login_manager = LoginManager::instance();
        *login_manager.account_name.borrow_mut() = "SinglePlayer".to_string();
        *login_manager.server_password.borrow_mut() = String::new();
        let ini_file = ClientConfig::current().ini_file.borrow().clone();
        if !ListServer::join(&ini_file).await {
            return false;
        }
        if !ListServer::login().await {
            return false;
        }
        LoginManager::instance().reset();
        LoginManager::instance().load_new_characters();
        LoginManager::instance().request_characters().await != WaitResult::None
    }
    pub async fn start_scene(&self, name: Option<&str>) {
        let base_id = Universe::get_base_id(name);
        Mouse::set_cursor(Some("Arrow"), true);
        Mouse::set_is_enabled(true);
        self.bar_made.set(false);
        Sound::set_view_mode(SoundViewMode::CutScene);
        ScreenFade::set_alpha(1.0);
        ScreenFade::fade(0.0, 1.0 / ScreenFade::duration());
        ScriptSequenceController::instance().init();
        self.scene_time.set(0.0);
        LocationController::instance().reset();
        LocationController::instance()
            .enter_base_at_start(base_id)
            .await;
        NavBar::close();
    }
    pub fn stop_scene(&self) {
        LocationController::instance().leave_current_base();
        ScriptSequenceController::instance().shutdown();
        let base_id = BaseId::none();
        Player::set_base(base_id);
        Player::set_location(RoomId::none());
        ScreenFade::set_alpha(1.0);
        ScreenFade::fade(0.0, 1.0 / ScreenFade::duration());
        LocationController::instance().offline.set(false);
    }
    pub fn close_window(&self) {
        let open_page = self.open_page.borrow().clone();
        if let Some(open_page) = open_page {
            open_page.on_close();
            *self.open_page.borrow_mut() = None;
        }
    }
    pub fn open_window(&self, page: Rc<dyn Window3D>) {
        page.setup(None, None);
        *self.open_page.borrow_mut() = Some(page);
    }
    pub fn exit_state(&self, left: IntroState) {
        match left {
            IntroState::Servers => Intro::set_in_server_select(false),
            IntroState::Options => self.state.set(IntroState::Menu),
            _ => {}
        }
    }
    pub async fn update_scene(&self, delta_time: f32) {
        let mut step = delta_time as f64;
        if step > 0.2 {
            step = 0.2;
        }
        let time = (self.scene_time.get() as f64 + step) as f32;
        let milliseconds = (time as f64 * 1000.0).floor();
        self.scene_time
            .set((time as f64 - milliseconds * 0.001) as f32);
        ScriptSequenceController::instance().update(FloatConversion::double_to_int(milliseconds));
        let step_seconds = step as f32;
        LocationController::instance().update(step_seconds).await;
        for support_object in SupportObjectBase::all().values() {
            if !support_object.support_object_base().skip_update.get() {
                support_object.update(step);
            }
        }
        let camera = LocationController::get_camera();
        Letterbox::update(
            camera
                .map(|camera| camera as Rc<dyn BaseCameraImpl>)
                .as_ref(),
        );
        ScreenFade::update(step_seconds);
        ModelLibraryRegister::update(delta_time);
        if DisplayManager::begin_scene() {
            LoadingScreen::start();
            DisplayManager::begin_world();
            OpenGl::set_viewport_to_camera(None);
            OpenGl::clear_color(0.0, 0.0, 0.0, 1.0);
            OpenGl::clear(true, true);
            LocationController::instance().draw_current_room();
            DisplayManager::end_world();
            self.image.draw_in_layout();
            OpenGl::clear(false, true);
            WindowManager::draw();
            if !FrameTiming::is_suspended() {
                let camera = LocationController::get_camera();
                ScreenFade::draw(
                    camera
                        .map(|camera| camera as Rc<dyn IRenderCamera>)
                        .as_ref(),
                );
            }
            DisplayManager::end_scene();
            DisplayManager::swap_buffers();
        }
        if !self.bar_made.get() {
            LoadingScreen::create_bar();
            LoadingScreen::release_image();
            LoadingScreen::set_clear(false);
            self.bar_made.set(true);
        }
    }
    pub async fn start_game(&self) {
        let mut selected = false;
        LoadingScreen::set_clear(true);
        LoadingScreen::show();
        if Intro::draw_scripts() && self.entered_mode.get() != IntroReturnMode::Respawn {
            self.stop_scene();
        }
        if self.character_set.get() {
            let character = self.character.borrow().clone();
            selected = LoginManager::instance().select_character(&character).await;
        } else if let Some(autosave) = LoginManager::instance().get_autosave_character() {
            let id = autosave.id.borrow().clone();
            selected = LoginManager::instance().select_character(&id).await;
        }
        LoadingProgress::refresh();
        if selected {
            self.state.set(IntroState::Game);
        } else if ListServer::location() == ServerLocation::Remote
            && LoginManager::instance().character_refused()
        {
            self.state.set(IntroState::Characters);
        } else {
            self.state.set(IntroState::Servers);
        }
    }
    pub async fn login(&self) {
        if ListServer::location() == ServerLocation::Local {
            self.state.set(IntroState::SingleCharacters);
            return;
        }

        LoadingScreen::show();
        let account = PlayerAccount::new();
        account.load_account();
        if !account.verify_account() {
            self.state.set(IntroState::Servers);
            return;
        }

        LoginManager::instance().new_player.set(true);
        let key = LoginManager::instance().get_server().key.borrow().clone();
        let signature = account.get_server_signature(&key);
        *LoginManager::instance().account_name.borrow_mut() = signature;
        if ListServer::login().await {
            LoginManager::instance().reset();
            self.state.set(IntroState::Characters);
        } else {
            self.state.set(IntroState::Multiplayer);
        }
    }
    pub async fn enter_state(&self, entered: IntroState) {
        LoadingProgress::refresh();
        match entered {
            IntroState::Menu => {
                if self.multiplayer.get() {
                    ListServer::disconnect();
                    Player::clear_group_mission();
                    LoginManager::instance().reset();
                    if !self.start_single_player().await {
                        self.state.set(IntroState::Quit);
                    }
                }
                Mouse::set_is_enabled(true);
                self.close_window();
                let menu = Intro::get_type_select();
                menu.open();
                *self.open_page.borrow_mut() = Some(menu);
                let no_character = Intro::with_no_character(|cell| cell.borrow().clone());
                *Intro::get_page_character_select().character.borrow_mut() = no_character;
            }
            IntroState::Return => {
                if LoginManager::instance().request_characters().await != WaitResult::None {
                    if self.entered_mode.get() == IntroReturnMode::Characters {
                        self.state.set(IntroState::Characters);
                    } else {
                        let name = Player::with_name(|cell| cell.borrow().clone());
                        let character = LoginManager::instance().find_character_name(Some(&name));
                        if LoginManager::instance()
                            .select_character_character(character.as_ref())
                            .await
                        {
                            self.state.set(IntroState::Game);
                        }
                    }
                }
            }
            IntroState::LoadGame => {
                self.state.set(IntroState::Login);
            }
            IntroState::Multiplayer => {
                Intro::begin_multiplayer();
                self.state.set(IntroState::Servers);
                if !PlayerAccount::exists() {
                    self.state.set(IntroState::Account);
                }
                LoadingScreen::show();
            }
            IntroState::Options => {
                self.close_window();
                self.open_window(Intro::get_page_options());
            }
            IntroState::StartingGame => {
                self.start_game().await;
            }
            IntroState::Servers => {
                let no_character = Intro::with_no_character(|cell| cell.borrow().clone());
                *Intro::get_page_character_select().character.borrow_mut() = no_character;
                LoadingScreen::show();
                ListServer::disconnect();
                self.close_window();
                Mouse::set_is_enabled(true);
                if ListServer::location() == ServerLocation::Remote {
                    Chat::show_message_window(false);
                }
                let page = Intro::get_page_server_select();
                let page_window: Rc<dyn Window3D> = page.clone();
                let open_page = self.open_page.borrow().clone();
                if !same_window(open_page.as_ref(), Some(&page_window)) {
                    LoginManager::instance().refresh_server_lists();
                    self.close_window();
                    if page
                        .loader
                        .load(Some("Interface\\intro\\PAGE_ServerSelect.page"))
                    {
                        page.add_controls();
                        self.open_window(page_window);
                        Intro::set_in_server_select(true);
                    } else {
                        self.state.set(IntroState::Menu);
                    }
                }
            }
            IntroState::Account => {
                self.close_window();
                Mouse::set_is_enabled(true);
                if ListServer::location() == ServerLocation::Remote {
                    Chat::show_message_window(false);
                }
                let page = Intro::get_page_account_select();
                let page_window: Rc<dyn Window3D> = page.clone();
                let open_page = self.open_page.borrow().clone();
                if !same_window(open_page.as_ref(), Some(&page_window)) {
                    self.close_window();
                    if page
                        .loader
                        .load(Some("Interface\\intro\\PAGE_AccountSelect.page"))
                    {
                        page.add_controls();
                        self.open_window(page_window);
                    } else {
                        self.state.set(IntroState::Menu);
                    }
                }
            }
            IntroState::Login => {
                self.login().await;
            }
            IntroState::Characters => {
                Player::reset();
                self.close_window();
                if ListServer::location() == ServerLocation::Remote {
                    Chat::show_message_window(false);
                }
                let page = Intro::get_page_character_select();
                if page
                    .loader
                    .load(Some("Interface\\intro\\PAGE_CharacterSelect.page"))
                {
                    self.open_window(page);
                } else {
                    self.state.set(IntroState::Menu);
                }
            }
            IntroState::SingleCharacters => {
                self.close_window();
                let page = Intro::get_page_character_select_single();
                if page.load(Some("Interface\\intro\\PAGE_CharSelectSingle.page")) {
                    self.open_window(page);
                } else {
                    page.time.set(-2.0);
                    self.state.set(IntroState::Menu);
                }
            }
            IntroState::NewCharacter => {
                self.close_window();
                if !Intro::get_page_pilot_select()
                    .load(Some("Interface\\intro\\PAGE_CharacterCreate.page"))
                {
                    self.state.set(IntroState::Characters);
                } else {
                    *self.open_page.borrow_mut() = Some(Intro::get_page_pilot_select());
                }
            }
            IntroState::CharacterMade => {
                self.state.set(IntroState::Characters);
            }
            IntroState::NewGame | IntroState::Freeplay => match LoginManager::instance()
                .get_new_game_character(entered == IntroState::NewGame)
            {
                None => {
                    Log::error("New game character file not found");
                    self.state.set(IntroState::Menu);
                }
                Some(new_game) => {
                    *self.character.borrow_mut() = new_game.id.borrow().clone();
                    self.character_set.set(true);
                    self.state.set(IntroState::StartingGame);
                }
            },
            _ => {}
        }
        LoadingProgress::refresh();
    }
}

impl GameEnvironment for IntroFocus {
    fn game_environment_base(&self) -> &GameEnvironmentBase {
        &self.base
    }
    fn game_environment_rc(&self) -> Rc<dyn GameEnvironment> {
        self.rc()
    }
    fn get_kind(&self) -> GameEnvironmentKind {
        GameEnvironmentKind::Intro
    }
    fn init(&self) {}
    fn shutdown(&self) {}
    fn refresh_view(&self) {
        BaseSupport::refresh_view();
    }
    fn enter(&self, _skip_arrival: bool) -> ModalFuture<bool> {
        let this = self.rc();
        Box::pin(async move { this.enter_intro().await })
    }
    fn leave(&self) {
        self.close_window();
        Intro::get_type_select().on_close();
        Intro::get_page_character_select().on_close();
        Intro::get_page_character_select_single().on_close();
        Intro::get_page_pilot_select().on_close();
        Intro::get_page_server_select().on_close();
        Intro::get_page_account_select().on_close();
        Intro::get_page_options().on_close();
        self.image.release();
    }
    fn update(&self, delta_time: f32) -> ModalFuture<GameState> {
        let this = self.rc();
        Box::pin(async move { this.update_intro(delta_time).await })
    }
}
