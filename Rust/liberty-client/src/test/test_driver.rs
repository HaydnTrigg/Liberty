use crate::ClientConfig;
use crate::ClientMain;
use crate::GameState;
use crate::ListServer;
use crate::LoginManager;
use crate::ServerInfo;
use crate::WaitResult;
use crate::bases::BaseSupport;
use crate::bases::GameEnvironment;
use crate::bases::Gameflow;
use crate::bases::LocationController;
use crate::bases::MissionBriefing;
use crate::bases::NavBar;
use crate::bases::ShipObject;
use crate::common::FormattedStringExtensionsTrait;
use crate::common::Letterbox;
use crate::flight::Hud;
use crate::flight::PlayerControls;
use crate::flight::Space;
use crate::interface::Intro;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::interface::WindowManager;
use crate::screens::Player;
use crate::test::AccountIdRoute;
use crate::test::AlchemyRoute;
use crate::test::AttitudeRoute;
use crate::test::AudioRoute;
use crate::test::Autopilot;
use crate::test::BackgroundRoute;
use crate::test::BarRoute;
use crate::test::BenchmarkRoute;
use crate::test::CameraRoute;
use crate::test::CameraSpeedRoute;
use crate::test::CensusRoute;
use crate::test::ChatRoute;
use crate::test::CockpitRoute;
use crate::test::CollideRoute;
use crate::test::CollisionLog;
use crate::test::CombatRoute;
use crate::test::ContrabandRoute;
use crate::test::CruiseStrafeKillRoute;
use crate::test::DeathRoute;
use crate::test::DockRoute;
use crate::test::DockingRoute;
use crate::test::FlyRoute;
use crate::test::FormationJitterRoute;
use crate::test::FramesRoute;
use crate::test::FreeplayRoute;
use crate::test::FriendlyFireRoute;
use crate::test::GateCheck;
use crate::test::GateRoute;
use crate::test::InputRoute;
use crate::test::JitterLog;
use crate::test::JumpRoute;
use crate::test::LaneAttackRoute;
use crate::test::LevelProgressRoute;
use crate::test::LevelUpRoute;
use crate::test::MeetRoute;
use crate::test::MenuRoute;
use crate::test::MissionAcceptRoute;
use crate::test::MissionBattleRoute;
use crate::test::MissionRunRoute;
use crate::test::MoviesRoute;
use crate::test::MultiplayerEquipmentRoute;
use crate::test::MultiplayerForgeryRoute;
use crate::test::MultiplayerMenuRoute;
use crate::test::MultiplayerNewCharacterRoute;
use crate::test::MultiplayerPreviewRoute;
use crate::test::MultiplayerRelogRoute;
use crate::test::MultiplayerRoute;
use crate::test::MultiplayerTradeRoute;
use crate::test::NetworkQualityRoute;
use crate::test::NeuroNetWindowsRoute;
use crate::test::NewGameRoute;
use crate::test::OptionRowsRoute;
use crate::test::PauseRoute;
use crate::test::RamRoute;
use crate::test::RelocateRoute;
use crate::test::RouteSteps;
use crate::test::SinglePlayerMissionRoute;
use crate::test::SinglePlayerSaveRoute;
use crate::test::SinglePlayerSessionsRoute;
use crate::test::SolarFireRoute;
use crate::test::StoryRoute;
use crate::test::StorySceneRoute;
use crate::test::StreamCheck;
use crate::test::SubTargetRoute;
use crate::test::Surroundings;
use crate::test::TestRoute;
use crate::test::ThnRoute;
use crate::test::TradeLaneRoute;
use crate::test::TradeRunRoute;
use crate::test::VendorsRoute;
use crate::test::WaypointRoute;
use crate::test::WreckRunRoute;
use glam::Vec3;
use liberty_files::file_systems::FileSystem;
use liberty_game::TestCommand;
use liberty_game::common::ArchetypeId;
use liberty_game::common::CharacterId;
use liberty_game::common::EquippedObject;
use liberty_game::common::FormattedText;
use liberty_game::common::ObjectId;
use liberty_game::common::RoomId;
use liberty_game::common::SystemId;
use liberty_game::common::ai::BehaviorType;
use liberty_game::server::MissionMessageType;
use liberty_game::server::NewCharacterRequest;
use liberty_platform::Keyboard;
use liberty_platform::Log;
use liberty_platform::LogSeverity;
use liberty_platform::MessageBox;
use liberty_platform::VirtualKey;
use liberty_platform::WindowMessage;
use liberty_platform::clock;
use liberty_platform::eq_ignore_case;
use liberty_platform::interop::user32;
use liberty_rendering::interop::RenderHost;
use liberty_video::MoviePlayer;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static TEST_DRIVER_GUN_AIM: Cell<Option<Vec3>> = const { Cell::new(None) };
    static TEST_DRIVER_MISSION_RESULT: Cell<Option<MissionMessageType>> = const { Cell::new(None) };
    static TEST_DRIVER_MISSION_RESULTS: RefCell<Vec<(MissionMessageType, String)>> = const { RefCell::new(Vec::new()) };
    static TEST_DRIVER_DIED: Cell<bool> = const { Cell::new(false) };
    static TEST_DRIVER_ROUTE_TIME: u64 = TestDriver::variable("LIBERTY_TEST_TIME").and_then(|time| time.parse::<u64>().ok()).map_or(50000, |seconds| seconds * 1000);
    static TEST_DRIVER_ROUTE: Cell<Option<TestRoute>> = const { Cell::new(None) };
    static TEST_DRIVER_ROUTE_NAME: RefCell<String> = const { RefCell::new(String::new()) };
    static TEST_DRIVER_ROLE: RefCell<String> = const { RefCell::new(String::new()) };
    static TEST_DRIVER_STARTED: Cell<bool> = const { Cell::new(false) };
    static TEST_DRIVER_DONE: Cell<bool> = const { Cell::new(false) };
    static TEST_DRIVER_ROUTE_START: Cell<u64> = const { Cell::new(0) };
    static TEST_DRIVER_FLY_STEP: Cell<TestDriverFlyStep> = const { Cell::new(TestDriverFlyStep::FlyToBase) };
    static TEST_DRIVER_FLY_STEP_START: Cell<u64> = const { Cell::new(0) };
    static TEST_DRIVER_FLIGHT_START: Cell<Vec3> = Cell::new(Vec3::default());
    static TEST_DRIVER_BRIEFING_CONTINUED: Cell<bool> = const { Cell::new(false) };
    static TEST_DRIVER_FIND_START: Cell<Option<u64>> = const { Cell::new(None) };
    static TEST_DRIVER_FOUND_SERVER: RefCell<Option<Rc<ServerInfo>>> = const { RefCell::new(None) };
    static TEST_DRIVER_SCENE_FRAMES: RefCell<[Vec<f64>; 3]> = const { RefCell::new([Vec::new(), Vec::new(), Vec::new()]) };
    static TEST_DRIVER_SCENE_FRAMES_SEEN: Cell<[i32; 3]> = const { Cell::new([0; 3]) };
    static TEST_DRIVER_FRAME_SCENE: Cell<TestDriverFrameScene> = const { Cell::new(TestDriverFrameScene::SceneNone) };
    static TEST_DRIVER_FRAME_START: Cell<f64> = const { Cell::new(0.0) };
    static TEST_DRIVER_FRAME_SWAP: Cell<f64> = const { Cell::new(0.0) };
    static TEST_DRIVER_INACTIVE_FRAMES: Cell<u32> = const { Cell::new(0) };
}

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
#[repr(i32)]
pub enum TestDriverFlyStep {
    FlyToBase = 0,
    FlyInBase = 1,
    FlyLaunching = 2,
    FlyFlying = 3,
}

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
#[repr(i32)]
pub enum TestDriverFrameScene {
    SceneNone = -1,
    SceneMenu = 0,
    SceneBase = 1,
    SceneSpace = 2,
}

pub struct TestDriver;

impl TestDriver {
    pub const SETTLE_TIME: u64 = 500;
    pub const FIND_TIME: u64 = 5000;
    pub const MAX_PING: u32 = 1000;
    pub const FLY_DISTANCE: f32 = 100.0;
    pub const FRAME_WARMUP: i32 = 30;
    pub const TEST_ACCOUNT: &str = "LibertyTestAccount";
    pub const TEST_CHARACTER: &str = "TestPilot";
    const BITMAP_HEADERS_SIZE: u32 = 14 + 40;
    const BITMAP_INFO_SIZE: u32 = 40;
    pub const DEFAULT_TEST_SERVER_NAME: &str = "LibertyTest";
    pub const TEST_SERVER_DESCRIPTION: &str = "Liberty test routes";
    const SCENE_NAMES: [&str; 3] = ["menu", "base", "space"];
    const FINISH_CHECKS: [fn() -> Option<String>; 1] = [AudioRoute::check_audio];
    const ROUTES: &[TestRoute] = &[
        MenuRoute::ROUTE,
        NewGameRoute::ROUTE,
        FreeplayRoute::ROUTE,
        LevelProgressRoute::ROUTE,
        LevelUpRoute::ROUTE,
        LevelUpRoute::MULTIPLAYER_ROUTE,
        FlyRoute::ROUTE,
        SolarFireRoute::ROUTE,
        MultiplayerRoute::ROUTE,
        InputRoute::ROUTE,
        MeetRoute::ROUTE,
        MoviesRoute::ROUTE,
        ThnRoute::ROUTE,
        AudioRoute::ROUTE,
        FramesRoute::ROUTE,
        MultiplayerTradeRoute::ROUTE,
        MultiplayerRelogRoute::ROUTE,
        MultiplayerEquipmentRoute::ROUTE,
        MultiplayerForgeryRoute::ROUTE,
        SinglePlayerSaveRoute::ROUTE,
        NeuroNetWindowsRoute::ROUTE,
        NeuroNetWindowsRoute::MULTIPLAYER,
        VendorsRoute::ROUTE,
        VendorsRoute::DEALERS,
        VendorsRoute::BASE_ROOMS,
        BarRoute::ROUTE,
        DockRoute::ROUTE,
        JumpRoute::ROUTE,
        CollideRoute::ROUTE,
        RamRoute::ROUTE,
        CombatRoute::ROUTE,
        CombatRoute::MULTIPLAYER,
        CruiseStrafeKillRoute::ROUTE,
        CruiseStrafeKillRoute::MULTIPLAYER,
        AlchemyRoute::ROUTE,
        MissionAcceptRoute::ROUTE,
        MissionBattleRoute::ROUTE,
        DockRoute::MULTIPLAYER,
        MissionAcceptRoute::MULTIPLAYER,
        SinglePlayerMissionRoute::ROUTE,
        TradeLaneRoute::ROUTE,
        LaneAttackRoute::ROUTE,
        DockingRoute::ROUTE,
        GateRoute::ROUTE,
        MissionRunRoute::ROUTE,
        TradeRunRoute::ROUTE,
        WreckRunRoute::ROUTE,
        DeathRoute::ROUTE,
        FriendlyFireRoute::ROUTE,
        ContrabandRoute::ROUTE,
        CensusRoute::ROUTE,
        SinglePlayerSessionsRoute::ROUTE,
        StorySceneRoute::ROUTE,
        MultiplayerNewCharacterRoute::ROUTE,
        MultiplayerPreviewRoute::ROUTE,
        MultiplayerMenuRoute::ROUTE,
        AccountIdRoute::ROUTE,
        AttitudeRoute::ROUTE,
        AttitudeRoute::MULTIPLAYER,
        PauseRoute::ROUTE,
        PauseRoute::MULTIPLAYER,
        BackgroundRoute::ROUTE,
        WaypointRoute::ROUTE,
        WaypointRoute::BACKGROUND,
        WaypointRoute::MULTIPLAYER,
        WaypointRoute::MULTIPLAYER_BACKGROUND,
        RelocateRoute::ROUTE,
        RelocateRoute::MULTIPLAYER,
        ChatRoute::ROUTE,
        CockpitRoute::ROUTE,
        NetworkQualityRoute::ROUTE,
        NetworkQualityRoute::MULTIPLAYER,
        OptionRowsRoute::ROUTE,
        FormationJitterRoute::MULTIPLAYER,
        FormationJitterRoute::LEAD,
        BenchmarkRoute::ROUTE,
        StoryRoute::ROUTE,
        CameraRoute::ROUTE,
        CameraSpeedRoute::ROUTE,
        SubTargetRoute::ROUTE,
        SubTargetRoute::MULTIPLAYER,
    ];
    pub fn variable(name: &str) -> Option<String> {
        std::env::var(name).ok().filter(|value| !value.is_empty())
    }
    pub fn seed() -> i32 {
        Self::variable("LIBERTY_TEST_SEED")
            .and_then(|seed| seed.parse().ok())
            .unwrap_or(0)
    }
    pub fn milliseconds() -> u64 {
        (clock::timestamp() * 1000.0) as u64
    }
    pub fn route_time() -> u64 {
        TEST_DRIVER_ROUTE_TIME.with(|time| *time)
    }
    pub fn route_name() -> String {
        TEST_DRIVER_ROUTE_NAME.with(|cell| cell.borrow().clone())
    }
    pub fn done() -> bool {
        TEST_DRIVER_DONE.get()
    }
    pub fn mission_results() -> Vec<(MissionMessageType, String)> {
        TEST_DRIVER_MISSION_RESULTS.with(|cell| cell.borrow().clone())
    }
    pub fn scene_frame_count(scene: TestDriverFrameScene) -> i32 {
        TEST_DRIVER_SCENE_FRAMES.with(|frames| frames.borrow()[scene as usize].len() as i32)
    }
    pub async fn join_server() -> bool {
        if !Self::login_server().await {
            return false;
        }

        let manager = LoginManager::instance();
        let character = Self::character_name(&Self::role());
        if let Some(old) = manager.find_character_name(Some(&character)) {
            let id = old.id.borrow().clone();
            manager.destroy_character(&id).await;
            if manager.find_character_name(Some(&character)).is_some() {
                Self::finish(false, Some("the old test character was not deleted"));
                return false;
            }
        }

        let faction = manager.new_character_factions.borrow().first().cloned();
        let choices = faction.and_then(|faction| {
            let base = *faction.bases.borrow().first()?;
            let package = *faction.packages.borrow().first()?;
            let pilot = *faction.pilots.borrow().first()?;
            Some((faction.id.get(), base, package, pilot))
        });
        let Some((nickname, base, package, pilot)) = choices else {
            Self::finish(false, Some("no new character choices"));
            return false;
        };
        let request = NewCharacterRequest::new();
        *request.name.borrow_mut() = character
            .chars()
            .take(NewCharacterRequest::MAX_NAME_LENGTH as usize + 1)
            .collect();
        request.nickname.set(nickname);
        request.base_2.set(base);
        request.package.set(package);
        request.pilot.set(pilot);
        manager.create_new_character(&request).await;
        let Some(made) = manager.find_character_name(Some(&character)) else {
            Self::finish(false, Some("the test character was not made"));
            return false;
        };
        Self::report("character made");
        let id = made.id.borrow().clone();
        Intro::start_game(id);
        true
    }
    pub fn set_fly_step(step: TestDriverFlyStep) {
        TEST_DRIVER_FLY_STEP.set(step);
    }
    pub fn set_briefing_continued(continued: bool) {
        TEST_DRIVER_BRIEFING_CONTINUED.set(continued);
    }
    pub fn launch_and_fly() -> bool {
        let now = Autopilot::game_now();
        match TEST_DRIVER_FLY_STEP.get() {
            TestDriverFlyStep::FlyToBase => {
                if Self::idle_in_base() {
                    Self::enter_fly(TestDriverFlyStep::FlyInBase, "in the base");
                }
            }
            TestDriverFlyStep::FlyInBase => {
                if !Self::idle_in_base() {
                    TEST_DRIVER_FLY_STEP_START.set(now);
                } else if now.wrapping_sub(TEST_DRIVER_FLY_STEP_START.get()) > Self::SETTLE_TIME {
                    Self::launch();
                }
            }
            TestDriverFlyStep::FlyLaunching => {
                if !TEST_DRIVER_BRIEFING_CONTINUED.get()
                    && Self::in_environment(&MissionBriefing::get())
                    && WindowManager::find(Some("NeuroNetNavMap")).is_some()
                {
                    KeyMap::send_event(UserCommand::Cancel, false);
                    TEST_DRIVER_BRIEFING_CONTINUED.set(true);
                    Self::report("the mission's briefing continued");
                } else if Self::in_control_in_space() {
                    TEST_DRIVER_FLIGHT_START.set(Autopilot::player_object().get_position());
                    PlayerControls::set_throttle(1.0);
                    Self::enter_fly(TestDriverFlyStep::FlyFlying, "in space, full throttle");
                }
            }
            TestDriverFlyStep::FlyFlying => {
                if let Some(player) = Space::get_player()
                    && (player.get_position() - TEST_DRIVER_FLIGHT_START.get()).length()
                        > Self::FLY_DISTANCE
                    && Self::scene_frame_count(TestDriverFrameScene::SceneSpace)
                        >= Self::fly_frames()
                {
                    TEST_DRIVER_FLY_STEP.set(TestDriverFlyStep::FlyToBase);
                    return true;
                }
            }
        }
        false
    }
    pub fn in_environment(environment: &Rc<dyn GameEnvironment>) -> bool {
        ClientMain::with_current_environment(|cell| {
            cell.borrow().as_ref().is_some_and(|current| {
                std::ptr::addr_eq(Rc::as_ptr(current), Rc::as_ptr(environment))
            })
        })
    }
    pub fn in_control_in_space() -> bool {
        if !Self::in_environment(&Space::get_environment())
            || Space::is_loading()
            || Letterbox::is_on()
        {
            return false;
        }
        Autopilot::find_player_ship()
            .is_some_and(|ship| !ship.equipped_object_base().control_exclusion.get().player())
    }
    pub fn idle_in_base() -> bool {
        Self::in_environment(&Gameflow::get()) && Player::is_docked() && !Letterbox::is_on()
    }
    pub fn find_room(nickname: &str) -> RoomId {
        let Some(base) = LocationController::instance().get_base_data(Player::get_base()) else {
            return RoomId::none();
        };
        base.get_const_room_data_list()
            .iter()
            .find(|room| {
                room.nickname
                    .borrow()
                    .as_deref()
                    .is_some_and(|name| eq_ignore_case(name, nickname))
            })
            .map_or(RoomId::none(), |room| room.room_id.get())
    }
    pub fn dock_with(object: ObjectId) -> bool {
        Hud::target_object(object, 0);
        KeyMap::send_event(UserCommand::ManeuverDock, false);
        if Autopilot::find_player_ship()
            .is_none_or(|ship| Autopilot::behavior(&ship) != BehaviorType::Dock)
        {
            Self::finish(false, Some("the ship did not take the dock"));
            return false;
        }
        true
    }
    pub fn start() {
        TEST_DRIVER_ROUTE_START.set(Self::milliseconds());
        let Some(name) = Self::variable("LIBERTY_TEST") else {
            return;
        };
        MessageBox::set_unattended(true);
        TEST_DRIVER_ROLE.with(|cell| {
            *cell.borrow_mut() = Self::variable("LIBERTY_TEST_ROLE").unwrap_or_default()
        });
        let route = Self::ROUTES
            .iter()
            .rfind(|route| eq_ignore_case(route.name, &name));
        TEST_DRIVER_ROUTE_NAME.with(|cell| *cell.borrow_mut() = name);
        let Some(route) = route else {
            TEST_DRIVER_ROUTE.set(Some(MenuRoute::ROUTE));
            Self::finish(false, Some("unknown route"));
            return;
        };
        TEST_DRIVER_ROUTE.set(Some(*route));
        Self::report("started");
        CollisionLog::install();
        Self::show_in_title(None);
        if let Some(prepare) = route.prepare {
            prepare();
        }
    }
    pub fn show_in_title(detail: Option<&str>) {
        if let Some(test_case) = Self::variable("LIBERTY_TEST_NAME") {
            let title = detail.map_or_else(
                || format!("Liberty - {test_case}"),
                |detail| format!("Liberty - {test_case} - {detail}"),
            );
            user32::set_window_text_w(ClientMain::main_window(), &title);
        }
    }
    pub fn deactivate(frames: u32) {
        TEST_DRIVER_INACTIVE_FRAMES.set(frames);
        user32::post_message_w(ClientMain::main_window(), WindowMessage::ActivateApp, 0, 0);
    }
    pub fn inactive_frames_left() -> u32 {
        TEST_DRIVER_INACTIVE_FRAMES.get()
    }
    pub fn inactive_frame() {
        let left = TEST_DRIVER_INACTIVE_FRAMES.get();
        if left == 0 {
            return;
        }
        TEST_DRIVER_INACTIVE_FRAMES.set(left - 1);
        if left == 1 {
            Self::activate();
        }
    }
    pub fn activate() {
        user32::post_message_w(ClientMain::main_window(), WindowMessage::ActivateApp, 1, 0);
    }
    pub fn post_key(key: VirtualKey) {
        Keyboard::post_press(ClientMain::main_window(), key);
    }
    pub fn capture_pixels() -> Option<(Vec<u32>, i32, i32)> {
        let window = ClientMain::main_window();
        let mut client = Default::default();
        if !user32::get_client_rect(window, &mut client) || client.right <= 0 || client.bottom <= 0
        {
            return None;
        }
        let (width, height) = (client.right, client.bottom);
        if !RenderHost::started() {
            return None;
        }
        let (frame_width, frame_height, frame) = RenderHost::pipeline()
            .try_borrow_mut()
            .ok()?
            .read_frame_pixels()?;
        let mut pixels = vec![0u32; (width * height) as usize];
        for y in 0..frame_height.min(height) {
            for x in 0..frame_width.min(width) {
                pixels[(y * width + x) as usize] = frame[(y * frame_width + x) as usize];
            }
        }
        Some((pixels, width, height))
    }
    pub fn capture(name: &str) -> bool {
        let Some(folder) = Self::variable("LIBERTY_USER_DATA") else {
            return false;
        };
        let Some((pixels, width, height)) = Self::capture_pixels() else {
            return false;
        };

        let image_size = pixels.len() as u32 * 4;
        let off_bits = Self::BITMAP_HEADERS_SIZE;
        let mut file = b"BM".to_vec();
        for value in [off_bits + image_size, 0, off_bits, Self::BITMAP_INFO_SIZE] {
            file.extend_from_slice(&value.to_le_bytes());
        }
        file.extend_from_slice(&width.to_le_bytes());
        file.extend_from_slice(&(-height).to_le_bytes());
        file.extend_from_slice(&1u16.to_le_bytes());
        file.extend_from_slice(&32u16.to_le_bytes());
        for value in [0, image_size, 0, 0, 0, 0] {
            file.extend_from_slice(&value.to_le_bytes());
        }
        file.extend(pixels.iter().flat_map(|pixel| pixel.to_le_bytes()));
        FileSystem::write_all_bytes(&format!("{folder}\\{name}.bmp"), &file).is_ok()
    }
    pub fn character_name(character_role: &str) -> String {
        Self::with_role(Self::TEST_CHARACTER, character_role)
    }
    pub fn is_running() -> bool {
        TEST_DRIVER_ROUTE.get().is_some()
    }
    pub fn skips_movies() -> bool {
        TEST_DRIVER_ROUTE
            .get()
            .is_some_and(|route| route.movie.is_none())
    }
    pub fn movie_update(movie: &MoviePlayer) {
        let Some(update) = TEST_DRIVER_ROUTE.get().and_then(|route| route.movie) else {
            return;
        };
        if Self::done() {
            return;
        }
        if Self::out_of_time() {
            Self::finish(false, Some("out of time"));
            return;
        }
        update(movie);
    }
    fn out_of_time() -> bool {
        Self::milliseconds().wrapping_sub(TEST_DRIVER_ROUTE_START.get()) > Self::route_time()
    }
    pub async fn update() {
        let Some(route) = TEST_DRIVER_ROUTE.get() else {
            return;
        };
        if Self::done() {
            return;
        }

        if Self::out_of_time() {
            Self::finish(false, Some("out of time"));
            return;
        }
        if ClientMain::server_connection_lost() {
            Self::finish(false, Some("the connection to the server was lost"));
            return;
        }

        Self::time_frame();

        if !TEST_DRIVER_STARTED.get() {
            if Self::reach_idle_menu() {
                Self::report("main menu");
                TEST_DRIVER_STARTED.set(true);
                if Self::account().is_some() {
                    if !Self::login_server().await {
                        return;
                    }
                    Self::command(TestCommand::Trust);
                    Self::command(TestCommand::OpenGates);
                    if route.skips_menu {
                        if !Self::load_save() {
                            return;
                        }
                        RouteSteps::start(Box::pin(async move {
                            RouteSteps::when(|| {
                                Player::is_docked() || Player::system() != SystemId::none()
                            })
                            .await;
                            (route.run)().await;
                        }))
                        .await;
                        return;
                    }
                }
                RouteSteps::start((route.run)()).await;
            }
        } else {
            GateCheck::update();
            StreamCheck::update();
            JitterLog::update();
            RouteSteps::step().await;
        }
    }
    pub fn swap_timed(start: f64) {
        TEST_DRIVER_FRAME_SWAP.set(TEST_DRIVER_FRAME_SWAP.get() + clock::timestamp() - start);
    }
    pub fn report(text: &str) {
        Self::print(&format!("{}: {text}", Self::route_name()));
    }
    pub fn finish(passed: bool, why: Option<&str>) {
        if Self::done() {
            return;
        }
        Self::report_frames();
        let why = if passed {
            Self::FINISH_CHECKS.iter().find_map(|check| check())
        } else {
            Some(why.unwrap_or("").to_string())
        };
        match why {
            None => Self::print(&format!("PASS {}", Self::route_name())),
            Some(why) => {
                Surroundings::report();
                Self::print(&format!("FAIL {}: {why}", Self::route_name()));
            }
        }
        TEST_DRIVER_DONE.set(true);
        user32::post_message_w(ClientMain::main_window(), WindowMessage::Close, 0, 0);
    }
    pub fn reach_idle_menu() -> bool {
        Intro::is_menu_idle()
    }
    pub fn gun_aim() -> Option<Vec3> {
        TEST_DRIVER_GUN_AIM.get()
    }
    pub fn set_gun_aim(value: Option<Vec3>) {
        TEST_DRIVER_GUN_AIM.set(value);
    }
    pub fn mission_result() -> Option<MissionMessageType> {
        TEST_DRIVER_MISSION_RESULT.get()
    }
    pub fn mission_message(kind: MissionMessageType, message: &Rc<FormattedText>) {
        if matches!(
            kind,
            MissionMessageType::Succeeded
                | MissionMessageType::Success
                | MissionMessageType::Failed
                | MissionMessageType::Failure
        ) {
            TEST_DRIVER_MISSION_RESULT.set(Some(kind));
            let mut text = String::new();
            message.format(&mut text, 255);
            TEST_DRIVER_MISSION_RESULTS.with(|results| results.borrow_mut().push((kind, text)));
        }
    }
    pub fn died() -> bool {
        TEST_DRIVER_DIED.get()
    }
    pub fn set_died(value: bool) {
        TEST_DRIVER_DIED.set(value);
    }
    pub async fn boot_into_save() -> Option<GameState> {
        let route = TEST_DRIVER_ROUTE
            .get()
            .filter(|route| route.skips_menu && Self::account().is_none())?;
        if !Self::start_save().await {
            Self::finish(
                false,
                Some("the save LIBERTY_TEST_SAVE could not be started"),
            );
            return Some(GameState::Quit);
        }
        Self::report("started in the save");
        TEST_DRIVER_STARTED.set(true);
        RouteSteps::start((route.run)()).await;
        Some(if Player::is_docked() {
            GameState::Base
        } else {
            GameState::Space
        })
    }
    async fn start_save() -> bool {
        let Some(file) = Self::save_file() else {
            return false;
        };
        let manager = LoginManager::instance();
        let ini_file = ClientConfig::current().ini_file.borrow().clone();
        ListServer::join_and_login(&ini_file).await
            && manager.request_characters().await != WaitResult::None
            && manager
                .select_character(&CharacterId::new_name(Some(&file)))
                .await
    }
    pub fn save_file() -> Option<String> {
        Self::variable("LIBERTY_TEST_SAVE").filter(|file| file.encode_utf16().count() < 64)
    }
    pub fn load_save() -> bool {
        let Some(file) = Self::save_file() else {
            Self::finish(false, Some("LIBERTY_TEST_SAVE is not set"));
            return false;
        };
        let id = CharacterId::new_name(Some(&file));
        if LoginManager::instance().find_character(&id).is_none() {
            Self::finish(false, Some("the save is not in the save list"));
            return false;
        }
        Intro::start_game(id);
        true
    }
    pub fn find_server() -> bool {
        let port = Self::test_port();
        if port == 0 {
            return false;
        }
        let lan = std::env::var_os("LIBERTY_TEST_LAN").is_some();
        let list_server = std::env::var("LIBERTY_TEST_LIST_SERVER").ok();
        let manager = LoginManager::instance();
        if TEST_DRIVER_FIND_START.get().is_none() {
            LoginManager::set_enumerate_lan(lan);
            LoginManager::set_use_internet(list_server.is_some());
            LoginManager::with_list_server_address(|cell| {
                *cell.borrow_mut() = list_server.clone().unwrap_or_default()
            });
            Intro::begin_multiplayer();
            if list_server.is_none() && !lan {
                manager.add_server_address(Some(&format!("127.0.0.1:{port}")));
            }
            manager.refresh_server_lists();
            TEST_DRIVER_FIND_START.set(Some(Self::milliseconds()));
            let place = match &list_server {
                Some(list_server) => format!("the list server {list_server}"),
                None if lan => "the local network".to_string(),
                None => "127.0.0.1".to_string(),
            };
            Self::report(&format!("enumerating {place}"));
        }

        manager.update_server_lists();
        let servers = manager.servers.borrow().clone();
        for server in &servers {
            if server.port.get() != port
                || (lan && !server.lan.get())
                || *server.name.borrow() != Self::test_server_name()
                || server.ping.get() >= ServerInfo::PING_NOT_ASKED
            {
                continue;
            }
            if *server.description.borrow() != Self::TEST_SERVER_DESCRIPTION
                || !server.allow_new_players.get()
                || server.requires_password.get()
                || server.ping.get() > Self::MAX_PING
            {
                let why = format!(
                    "the server's answer is not the test server's (new players {}, password {}, ping {})",
                    i32::from(server.allow_new_players.get()),
                    i32::from(server.requires_password.get()),
                    server.ping.get()
                );
                Self::finish(false, Some(&why));
                return false;
            }
            let found = ServerInfo::new();
            found.copy_from(server);
            TEST_DRIVER_FOUND_SERVER.with(|cell| *cell.borrow_mut() = Some(found));
            Self::report(&format!(
                "found {}, ping {} ms",
                server.name.borrow(),
                server.ping.get()
            ));
            return true;
        }
        if Self::milliseconds().wrapping_sub(TEST_DRIVER_FIND_START.get().unwrap_or_default())
            > Self::FIND_TIME
        {
            let mut why = "the server did not answer the enumeration (answered:".to_string();
            for server in &servers {
                why += &format!(
                    " {}:{}{}",
                    server.address.borrow(),
                    server.port.get(),
                    if server.lan.get() { " lan" } else { "" }
                );
            }
            why += ")";
            Self::finish(false, Some(&why));
        }
        false
    }
    pub async fn login_server() -> bool {
        let found = TEST_DRIVER_FOUND_SERVER.with(|cell| cell.borrow().clone());
        let server = match found {
            Some(found) => ServerInfo::duplicate(&found),
            None => {
                let server = ServerInfo::new();
                server.set_address("127.0.0.1".to_string());
                server.port.set(Self::test_port());
                server.valid.set(true);
                if server.port.get() == 0 {
                    return false;
                }
                server
            }
        };

        Intro::begin_multiplayer();
        let manager = LoginManager::instance();
        manager.set_server(Some(&server));
        manager.server_password.borrow_mut().clear();
        Player::reset();
        let ini_file = ClientConfig::current().ini_file.borrow().clone();
        if !ListServer::connect(&ini_file) {
            Self::finish(false, Some("RemoteServer.dll did not start"));
            return false;
        }
        let joined = manager.join_server(true).await;
        if joined != WaitResult::Received {
            Self::finish(
                false,
                Some(&format!("the server was not joined ({})", joined.0)),
            );
            return false;
        }
        Self::report("joined");

        *manager.account_name.borrow_mut() =
            Self::account().unwrap_or_else(|| Self::with_role(Self::TEST_ACCOUNT, &Self::role()));
        manager.new_player.set(true);
        if manager.login().await != WaitResult::Received {
            Self::finish(
                false,
                Some(&format!(
                    "the login was refused ({})",
                    manager.login_response.get() as i32
                )),
            );
            return false;
        }
        manager.reset();
        Self::report("logged in");

        manager.load_new_characters();
        if manager.request_characters().await != WaitResult::Received {
            Self::finish(false, Some("no character list"));
            return false;
        }
        true
    }
    pub fn account() -> Option<String> {
        Self::variable("LIBERTY_TEST_ACCOUNT")
    }
    pub fn command(command: TestCommand) {
        ClientMain::server().test_command(Player::client_id(), command);
    }
    pub fn role() -> String {
        TEST_DRIVER_ROLE.with(|cell| cell.borrow().clone())
    }
    pub fn with_role(name: &str, with_role: &str) -> String {
        name.chars()
            .chain(with_role.chars().flat_map(char::to_uppercase))
            .collect()
    }
    pub fn test_server_name() -> String {
        Self::variable("LIBERTY_TEST_SERVER")
            .unwrap_or_else(|| Self::DEFAULT_TEST_SERVER_NAME.to_string())
    }
    pub fn test_port() -> u32 {
        let Some(port) = Self::variable("LIBERTY_TEST_PORT") else {
            Self::finish(false, Some("LIBERTY_TEST_PORT is not set"));
            return 0;
        };
        port.parse().unwrap_or(0)
    }
    pub fn print(line: &str) {
        Log::write(LogSeverity::Notice, &format!("LIBERTY_TEST {line}"));
    }
    pub fn current_scene() -> TestDriverFrameScene {
        if Self::in_control_in_space() {
            TestDriverFrameScene::SceneSpace
        } else if Self::idle_in_base() {
            TestDriverFrameScene::SceneBase
        } else if ClientMain::in_intro() {
            TestDriverFrameScene::SceneMenu
        } else {
            TestDriverFrameScene::SceneNone
        }
    }
    pub fn time_frame() {
        let now = clock::timestamp();
        let scene = Self::current_scene();
        if scene != TestDriverFrameScene::SceneNone && scene == TEST_DRIVER_FRAME_SCENE.get() {
            let mut seen = TEST_DRIVER_SCENE_FRAMES_SEEN.get();
            seen[scene as usize] += 1;
            TEST_DRIVER_SCENE_FRAMES_SEEN.set(seen);
            if seen[scene as usize] > Self::FRAME_WARMUP {
                let time =
                    (now - TEST_DRIVER_FRAME_START.get() - TEST_DRIVER_FRAME_SWAP.get()) * 1000.0;
                TEST_DRIVER_SCENE_FRAMES
                    .with(|frames| frames.borrow_mut()[scene as usize].push(time));
            }
        }
        TEST_DRIVER_FRAME_SCENE.set(scene);
        TEST_DRIVER_FRAME_START.set(now);
        TEST_DRIVER_FRAME_SWAP.set(0.0);
    }
    pub fn report_frames() {
        let scenes = TEST_DRIVER_SCENE_FRAMES.with(|frames| frames.borrow().clone());
        for (name, mut frames) in Self::SCENE_NAMES.iter().zip(scenes) {
            if (frames.len() as i32) < Self::FRAME_WARMUP {
                continue;
            }
            let total: f64 = frames.iter().sum();
            frames.sort_by(f64::total_cmp);
            Self::report(&format!(
                "{name} frames: {}, mean {:.3} ms, median {:.3} ms",
                frames.len(),
                total / frames.len() as f64,
                frames[frames.len() / 2]
            ));
        }
    }
    pub fn fly_frames() -> i32 {
        Self::variable("LIBERTY_TEST_FLY_FRAMES")
            .and_then(|frames| frames.parse().ok())
            .unwrap_or(0)
    }
    pub fn enter_fly(next: TestDriverFlyStep, what: &str) {
        TEST_DRIVER_FLY_STEP.set(next);
        TEST_DRIVER_FLY_STEP_START.set(Autopilot::game_now());
        Self::report(what);
    }
    pub fn launch() {
        if Player::ship_archetype() == ArchetypeId::none() {
            Self::finish(false, Some("no ship to launch"));
            return;
        }
        match ShipObject::get_player() {
            Some(ship) => ship.launch(),
            None => BaseSupport::end_in_spaceflight(),
        }
        NavBar::close();
        TEST_DRIVER_BRIEFING_CONTINUED.set(false);
        Self::enter_fly(TestDriverFlyStep::FlyLaunching, "launching");
    }
}
