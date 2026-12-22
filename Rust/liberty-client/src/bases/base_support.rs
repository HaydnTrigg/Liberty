use crate::GameState;
use crate::bases::BaseCameraImpl;
use crate::bases::CharacterScripts;
use crate::bases::DeformableModel;
use crate::bases::HotspotBase;
use crate::bases::HotspotMouse;
use crate::bases::LightBulb;
use crate::bases::LocationController;
use crate::bases::MissionBriefing;
use crate::bases::RoomShips;
use crate::bases::ScriptSequenceController;
use crate::bases::SupportObjectBase;
use crate::common::ArchetypeCache;
use crate::common::ArchetypeClientIniSound;
use crate::common::DisplayManager;
use crate::common::FrameTiming;
use crate::common::Letterbox;
use crate::common::ModelLibraryRegister;
use crate::common::Mouse;
use crate::common::OpenGl;
use crate::common::ScreenFade;
use crate::common::Sound;
use crate::common::SoundPersistence;
use crate::common::SoundViewMode;
use crate::interface::LoadingScreen;
use crate::interface::WindowManager;
use crate::screens::NeuroNetArrivalText;
use crate::screens::Player;
use liberty_engine::cameras::IRenderCamera;
use liberty_game::common::BaseId;
use liberty_game::common::LoadingProgress;
use liberty_game::common::RoomId;
use liberty_game::common::RtcSlider;
use liberty_graphics::CompareFunction;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::rc::Rc;

thread_local! {
    static BASE_SUPPORT_EXIT_REQUESTED: Cell<bool> = Cell::new(Default::default());
    static BASE_SUPPORT_SPACEFLIGHT_REQUESTED: Cell<bool> = Cell::new(Default::default());
    static BASE_SUPPORT_LAUNCH_REQUESTED: Cell<bool> = Cell::new(Default::default());
    static BASE_SUPPORT_FROZEN_UNTIL_FRAME: Cell<u32> = Cell::new(Default::default());
    static BASE_SUPPORT_TIME_REMAINDER: Cell<f32> = Cell::new(Default::default());
    static BASE_SUPPORT_SCRIPT_DURATION: Cell<u32> = Cell::new(Default::default());
}

pub struct BaseSupport;

impl BaseSupport {
    pub fn exit_requested() -> bool {
        BASE_SUPPORT_EXIT_REQUESTED.with(Cell::get)
    }
    pub fn set_exit_requested(value: bool) {
        BASE_SUPPORT_EXIT_REQUESTED.with(|cell| cell.set(value));
    }
    pub fn spaceflight_requested() -> bool {
        BASE_SUPPORT_SPACEFLIGHT_REQUESTED.with(Cell::get)
    }
    pub fn set_spaceflight_requested(value: bool) {
        BASE_SUPPORT_SPACEFLIGHT_REQUESTED.with(|cell| cell.set(value));
    }
    pub fn launch_requested() -> bool {
        BASE_SUPPORT_LAUNCH_REQUESTED.with(Cell::get)
    }
    pub fn set_launch_requested(value: bool) {
        BASE_SUPPORT_LAUNCH_REQUESTED.with(|cell| cell.set(value));
    }
    pub fn frozen_until_frame() -> u32 {
        BASE_SUPPORT_FROZEN_UNTIL_FRAME.with(Cell::get)
    }
    pub fn set_frozen_until_frame(value: u32) {
        BASE_SUPPORT_FROZEN_UNTIL_FRAME.with(|cell| cell.set(value));
    }
    pub fn time_remainder() -> f32 {
        BASE_SUPPORT_TIME_REMAINDER.with(Cell::get)
    }
    pub fn set_time_remainder(value: f32) {
        BASE_SUPPORT_TIME_REMAINDER.with(|cell| cell.set(value));
    }
    pub fn script_duration() -> u32 {
        BASE_SUPPORT_SCRIPT_DURATION.with(Cell::get)
    }
    pub fn set_script_duration(value: u32) {
        BASE_SUPPORT_SCRIPT_DURATION.with(|cell| cell.set(value));
    }
    fn render_camera() -> Option<Rc<dyn IRenderCamera>> {
        LocationController::get_camera().map(|camera| camera as Rc<dyn IRenderCamera>)
    }
    pub fn startup() {
        LocationController::instance().startup();
        CharacterScripts::load_script_paths();
        CharacterScripts::load_default_scripts();
    }
    pub fn shutdown() {
        CharacterScripts::shutdown_instance();
        LocationController::instance().shutdown();
        SupportObjectBase::clear_all();
        ArchetypeCache::instance().release();
        HotspotBase::report_leaks();
    }
    pub async fn enter_base(base: BaseId, location: RoomId, skip_arrival: bool) {
        let controller = LocationController::instance();
        LoadingScreen::show();
        controller.reset();
        controller.changing_location.set(true);
        Self::set_script_duration(0);
        Player::set_base(base);
        Player::set_location(location);
        MissionBriefing::set_base(base);
        LightBulb::load_textures();
        ArchetypeClientIniSound::load_persistent(SoundPersistence::Gameflow);
        LoadingProgress::refresh();
        Sound::set_view_mode(SoundViewMode::CutScene);
        LoadingProgress::refresh();
        ScreenFade::set_alpha_f32(1.0);
        ScreenFade::fade(0.0, (1.0 / ScreenFade::duration() as f64) as f32);
        LoadingProgress::refresh();
        HotspotMouse::initialize();
        Mouse::set_cursor(Some("arrow"), false);
        LoadingProgress::refresh();
        ScriptSequenceController::instance().init();
        Self::set_time_remainder(0.0);
        LoadingProgress::refresh();
        Self::set_spaceflight_requested(false);
        Self::set_launch_requested(false);
        Self::set_exit_requested(false);
        RoomShips::set_landing(!skip_arrival);
        controller.base_entered.set(true);
        LoadingProgress::refresh();

        if location == RoomId::none() {
            controller.enter_base_at_start(base).await;
        } else {
            controller.enter_base(base).await;
            controller.play_room_sounds(location);
            controller.go_to_location(location).await;
        }
        LoadingProgress::refresh();

        let room = controller.get_current_room();
        if room
            .as_ref()
            .is_none_or(|room| !room.character_selected.get())
            && !skip_arrival
        {
            if room.is_some_and(|room| !room.has_landing_script()) {
                Self::set_script_duration(0);
            }
            NeuroNetArrivalText::show_base_arrival(Self::script_duration() as f32 * 0.001);
        }
        LoadingProgress::refresh();

        FrameTiming::set_frame_rate_cap(RtcSlider::get_fps_cap());
    }
    pub fn leave_base() {
        FrameTiming::set_frame_rate_cap(RtcSlider::get_default_fps_cap());
        LocationController::instance().leave_current_base();
        ScriptSequenceController::instance().shutdown();
        DeformableModel::release_shared();
        CharacterScripts::reset_scripts();
        Sound::shutdown();
        ArchetypeClientIniSound::release_persistent(SoundPersistence::Gameflow);
        LightBulb::release_textures();
        ArchetypeCache::instance().release();
        Player::set_base(BaseId::none());
        Player::set_location(RoomId::none());
    }
    pub async fn frame() -> GameState {
        let mut elapsed = FrameTiming::get_delta();
        if FrameTiming::frame_count() as u32 <= Self::frozen_until_frame() {
            elapsed = 0.0;
        }

        if !FrameTiming::is_game_suspended() {
            Self::update(elapsed).await;
            ModelLibraryRegister::update(elapsed as f32);
        } else {
            HotspotMouse::mouse_leave();
        }

        if DisplayManager::begin_scene() {
            DisplayManager::begin_world();
            OpenGl::set_viewport_to_camera(None);
            OpenGl::clear_color(0.0, 0.0, 0.0, 1.0);
            OpenGl::clear(true, true);
            LocationController::instance().draw_current_room();
            DisplayManager::end_world();
            OpenGl::clear(false, true);
            OpenGl::depth_function(CompareFunction::LessEqual);
            WindowManager::draw();
            if !FrameTiming::is_suspended() {
                ScreenFade::draw(Self::render_camera().as_ref());
            }
            DisplayManager::end_scene();
            DisplayManager::swap_buffers();
        }
        LoadingScreen::start();
        Sound::set_view_mode(SoundViewMode::CutScene);
        Sound::update_all(Self::render_camera().as_ref(), elapsed as f32);

        let mut result = GameState::None;
        if Self::spaceflight_requested() {
            result = GameState::Briefing;
        } else if Self::exit_requested() {
            result = GameState::Quit;
        }
        if Self::launch_requested() {
            Self::set_launch_requested(false);
            result = GameState::Launch;
        }
        result
    }
    pub fn freeze_time() {
        Self::set_frozen_until_frame((FrameTiming::frame_count() + 2) as u32);
    }
    pub fn launch_ship() {
        Self::set_launch_requested(true);
    }
    pub fn refresh_view() {
        if let Some(camera) = LocationController::get_camera() {
            Letterbox::refresh();
            let camera: Rc<dyn BaseCameraImpl> = camera;
            Letterbox::update(Some(&camera));
        }
    }
    pub fn end_in_spaceflight() {
        ScreenFade::set_alpha_f32(1.0);
        Self::set_spaceflight_requested(true);
    }
    pub async fn update(elapsed: f64) {
        let time = (Self::time_remainder() as f64 + elapsed) as f32;
        let milliseconds = (time as f64 * 1000.0).floor();
        Self::set_time_remainder((time as f64 - milliseconds * 0.001) as f32);
        ScriptSequenceController::instance().update(FloatConversion::double_to_int(milliseconds));

        let seconds = elapsed as f32;
        LocationController::instance().update(seconds).await;

        let mut node = SupportObjectBase::all().first();
        while let Some(current) = node {
            let object = current.value();
            if !object.support_object_base().skip_update.get() {
                object.update(elapsed);
            }
            node = current.next();
        }

        let camera =
            LocationController::get_camera().map(|camera| camera as Rc<dyn BaseCameraImpl>);
        Letterbox::update(camera.as_ref());
        ScreenFade::update(seconds);
        HotspotMouse::update();

        if Letterbox::target() == 0.0
            && Letterbox::amount() == 0.0
            && ScreenFade::target() == 0.0
            && ScreenFade::alpha() == 0.0
            && LocationController::get_room().is_some_and(|room| !room.camera_moving.get())
            && !Mouse::is_enabled()
        {
            Mouse::set_is_enabled(true);
        }
    }
}
