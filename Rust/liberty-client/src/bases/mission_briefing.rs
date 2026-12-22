use crate::GameState;
use crate::ModalFuture;
use crate::bases::GameEnvironment;
use crate::bases::GameEnvironmentBase;
use crate::bases::GameEnvironmentKind;
use crate::common::DisplayManager;
use crate::common::Mouse;
use crate::common::Required;
use crate::common::Rgba;
use crate::common::Sound;
use crate::interface::InterfaceSound;
use crate::interface::Intro;
use crate::interface::LoadingScreen;
use crate::interface::StaticControl;
use crate::interface::StaticSpec;
use crate::interface::Window3D;
use crate::interface::WindowCommand;
use crate::interface::WindowManager;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetStoryStar;
use crate::screens::Player;
use liberty_engine::mathematics::Vector;
use liberty_game::common::BaseId;
use liberty_game::common::FormattedStringIds;
use liberty_game::common::IdString;
use liberty_game::common::Universe;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static MISSION_BRIEFING_INSTANCE: Rc<MissionBriefing> = MissionBriefing::initial_instance();
}

#[derive(Default)]
pub struct MissionBriefing {
    pub this: Weak<Self>,
    pub base: GameEnvironmentBase,
    pub map_pending: Cell<bool>,
    pub parent_window: RefCell<Option<Rc<StaticControl>>>,
    pub opening_map: Cell<bool>,
    pub done: Cell<bool>,
    pub base_2: Cell<BaseId>,
    pub inactive: Cell<bool>,
}

impl MissionBriefing {
    fn initial_instance() -> Rc<MissionBriefing> {
        MissionBriefing::new()
    }
    pub fn instance() -> Rc<MissionBriefing> {
        MISSION_BRIEFING_INSTANCE.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GameEnvironmentBase::new(),
            map_pending: Cell::new(Default::default()),
            parent_window: RefCell::new(Default::default()),
            opening_map: Cell::new(Default::default()),
            done: Cell::new(Default::default()),
            base_2: Cell::new(Default::default()),
            inactive: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn parent_window(&self) -> Option<Rc<StaticControl>> {
        self.parent_window.borrow().clone()
    }
    pub fn get() -> Rc<dyn GameEnvironment> {
        Self::instance()
    }
    pub fn is_opening_map() -> bool {
        Self::instance().opening_map.get()
    }
    pub fn set_done() {
        Self::instance().done.set(true);
    }
    pub fn set_base(base_id: BaseId) {
        Self::instance().base_2.set(base_id);
    }
    pub fn close(&self) {
        self.inactive.set(true);
        self.done.set(false);
        self.map_pending.set(true);
        Required::require(self.parent_window().as_ref()).hide();
        Player::set_base(BaseId::none());
        NeuroNet::destroy();
        NeuroNetStoryStar::clear_objectives();
    }
    pub fn draw(&self, delta_time: f32) {
        Sound::update_all(None, delta_time);
        if DisplayManager::begin_scene() {
            Intro::clear_screen(Rgba::new_u8_u8_u8_u8(0, 0, 0, 255));
            WindowManager::draw();
            DisplayManager::end_scene();
            DisplayManager::swap_buffers();
        }
    }
    fn update_briefing(&self, delta_time: f32) -> GameState {
        if delta_time == 0.0 || self.done.get() {
            self.draw(delta_time);
            if self.done.get() && InterfaceSound::is_playing() {
                return GameState::None;
            }
        }

        if self.inactive.get() {
            return GameState::None;
        }

        if self.map_pending.get() {
            let parent_window = self.parent_window();
            let objectives = if parent_window.is_none() || Player::get_objective_count() == 0 {
                None
            } else {
                Player::get_objectives()
            };
            let (Some(parent_window), Some(objectives)) = (parent_window, objectives) else {
                NeuroNetStoryStar::clear_objectives();
                return GameState::Space;
            };
            let string_id = objectives.text.string_id.get();
            if string_id == FormattedStringIds::IDS_NONE
                || string_id == FormattedStringIds::IDS_SPACE
            {
                NeuroNetStoryStar::clear_objectives();
                return GameState::Space;
            }

            self.map_pending.set(false);
            NeuroNet::create(false);
            parent_window.show();
            Player::set_base(self.base_2.get());
            self.opening_map.set(true);
            let parent = parent_window.window3_d_rc();
            let Some(map) = WindowManager::create_window(
                Some("NeuroNetNavMap".to_string()),
                Some("NeuroNetNavMap".to_string()),
                Some(&parent),
                None,
            ) else {
                self.opening_map.set(false);
                self.close();
                return GameState::Space;
            };
            map.handle_command(WindowCommand::Show, None, 0);
            map.show();
            self.opening_map.set(false);
            Mouse::set_cursor(Some("arrow"), false);
            Mouse::set_is_enabled(true);
            if let Some(system) = Universe::get_system(Player::system()) {
                let music = system.get_music();
                Sound::play_music(IdString { id: music }, true, -1.0);
            }
        }

        self.draw(delta_time);
        if self.done.get() {
            self.close();
            return GameState::Space;
        }

        LoadingScreen::start();
        Mouse::set_is_enabled(true);
        GameState::None
    }
}

impl GameEnvironment for MissionBriefing {
    fn game_environment_base(&self) -> &GameEnvironmentBase {
        &self.base
    }
    fn game_environment_rc(&self) -> Rc<dyn GameEnvironment> {
        self.rc()
    }
    fn get_kind(&self) -> GameEnvironmentKind {
        GameEnvironmentKind::MissionBriefing
    }
    fn init(&self) {
        self.map_pending.set(true);
        self.opening_map.set(false);
        self.done.set(false);
        self.base_2.set(BaseId::none());
        self.inactive.set(true);
        let window = WindowManager::create_window(
            Some("BriefingParentWindow".to_string()),
            Some("StaticControl".to_string()),
            None,
            None,
        )
        .map(|window| {
            (window as Rc<dyn Any>)
                .downcast::<StaticControl>()
                .expect("The window is not a static control.")
        });
        *self.parent_window.borrow_mut() = window.clone();
        if let Some(window) = window {
            window.initialize(StaticSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\repairblackbox.3db"),
                position: Vector::new(0.0, 0.0, 0.0),
                hardpoint: None,
                size: Vector::new(0.0, 0.0, 0.0),
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: false,
                force_radius: 0,
            });
            window.move_to(Vector::new(-0.62, 0.3, -1.25));
            window.hide();
        }
    }
    fn shutdown(&self) {
        if let Some(window) = self.parent_window() {
            WindowManager::destroy(Some(&window.window3_d_rc()));
            *self.parent_window.borrow_mut() = None;
        }
    }
    fn refresh_view(&self) {}
    fn enter(&self, _skip_arrival: bool) -> ModalFuture<bool> {
        self.inactive.set(false);
        Box::pin(std::future::ready(true))
    }
    fn leave(&self) {
        if !self.map_pending.get()
            && let Some(window) = self.parent_window()
        {
            self.close();
            let child = window.window3_d_base().base.child.borrow().clone();
            if let Some(child) = child {
                child.handle_command(WindowCommand::Hide, None, 0);
            }
        }
    }
    fn update(&self, delta_time: f32) -> ModalFuture<GameState> {
        Box::pin(std::future::ready(self.update_briefing(delta_time)))
    }
}
