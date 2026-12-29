use crate::ClientMain;
use crate::GameState;
use crate::ModalFuture;
use crate::bases::BaseSupport;
use crate::bases::GameEnvironment;
use crate::bases::GameEnvironmentBase;
use crate::bases::GameEnvironmentKind;
use crate::common::DisplayManager;
use crate::common::Rgba;
use crate::interface::Intro;
use crate::interface::LoadingScreen;
use crate::interface::WindowManager;
use crate::screens::Chat;
use crate::screens::NeuroNet;
use crate::screens::Player;
use liberty_game::common::LoadingProgress;
use liberty_game::common::RoomId;
use liberty_game::server::Saves;
use liberty_game::server::SessionSettings;
use liberty_platform::Log;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static GAMEFLOW_INSTANCE: Rc<Gameflow> = Gameflow::initial_instance();
}

#[derive(Default)]
pub struct Gameflow {
    pub this: Weak<Self>,
    pub base: GameEnvironmentBase,
    pub enter_pending: Cell<bool>,
    pub entered: Cell<bool>,
    pub skip_arrival: Cell<bool>,
}

impl Gameflow {
    fn initial_instance() -> Rc<Gameflow> {
        Gameflow::new()
    }
    pub fn instance() -> Rc<Gameflow> {
        GAMEFLOW_INSTANCE.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GameEnvironmentBase::new(),
            enter_pending: Cell::new(Default::default()),
            entered: Cell::new(Default::default()),
            skip_arrival: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get() -> Rc<dyn GameEnvironment> {
        Self::instance()
    }
    async fn update_base(&self) -> GameState {
        if self.enter_pending.get() {
            self.enter_pending.set(false);
            LoadingProgress::refresh();
            NeuroNet::create(true);
            LoadingProgress::refresh();

            let base = Player::get_base();
            let mut location = Player::location();
            if SessionSettings::current().saves == Saves::Accounts && location != RoomId::none() {
                Log::error(&format!(
                    "Invalid non-empty location {location} in multiplayer"
                ));
                location = RoomId::none();
            }

            if base.is_valid() {
                BaseSupport::enter_base(base, location, self.skip_arrival.get()).await;
            }
            LoadingProgress::refresh();
            self.entered.set(true);

            if SessionSettings::current().max_players > 1 && !ClientMain::return_to_intro() {
                Chat::show_message_window(true);
            }
            LoadingProgress::refresh();
        }

        if !ClientMain::return_to_intro() && self.entered.get() {
            return BaseSupport::frame().await;
        }

        Intro::clear_screen(Rgba::new_u8_u8_u8_u8(0, 0, 0, 255));
        if DisplayManager::begin_scene() {
            if !ClientMain::return_to_intro() {
                WindowManager::draw();
            }
            DisplayManager::end_scene();
            DisplayManager::swap_buffers();
        }

        LoadingScreen::start();
        GameState::None
    }
}

impl GameEnvironment for Gameflow {
    fn game_environment_base(&self) -> &GameEnvironmentBase {
        &self.base
    }
    fn game_environment_rc(&self) -> Rc<dyn GameEnvironment> {
        self.rc()
    }
    fn get_kind(&self) -> GameEnvironmentKind {
        GameEnvironmentKind::Base
    }
    fn init(&self) {
        BaseSupport::startup();
        self.enter_pending.set(false);
        self.entered.set(false);
    }
    fn shutdown(&self) {
        BaseSupport::shutdown();
    }
    fn refresh_view(&self) {
        BaseSupport::refresh_view();
    }
    fn enter(&self, skip_arrival: bool) -> ModalFuture<bool> {
        self.enter_pending.set(true);
        self.entered.set(false);
        self.skip_arrival.set(skip_arrival);
        Box::pin(std::future::ready(true))
    }
    fn leave(&self) {
        BaseSupport::leave_base();
        NeuroNet::destroy();
        self.enter_pending.set(false);
    }
    fn update(&self, _delta_time: f32) -> ModalFuture<GameState> {
        let this = self.rc();
        Box::pin(async move { this.update_base().await })
    }
}
