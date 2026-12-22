use crate::flight::Space;
use crate::interface::Intro;
use crate::interface::IntroState;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::rpc_local::RpcLocalModule;
use crate::test::RouteSteps;
use crate::test::SessionLeaks;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_files::file_systems::FileSystem;
use liberty_game::content::ContentModule;
use liberty_game::content::systems::SystemInfo;
use liberty_game::server::ServerCensus;
use liberty_game::server::ServerModule;

pub struct SinglePlayerSessionsRoute;

impl SinglePlayerSessionsRoute {
    pub const ROUTE: TestRoute = TestRoute::new("sp-sessions", || Box::pin(Self::run()));
    const UNCOMPARED: [&str; 2] = ["game.time = ", ".placements = "];
    fn compared(line: &str) -> &str {
        Self::UNCOMPARED
            .iter()
            .find_map(|key| line.find(key).map(|index| &line[..index + key.len()]))
            .unwrap_or(line)
    }
    fn hold_session() {
        let server = ServerModule::current();
        SessionLeaks::hold("ServerModule", [&server]);
        SessionLeaks::hold("ServerModule.server", [&server.server]);
        SessionLeaks::hold("ServerModule.players", [&server.players]);
        SessionLeaks::hold(
            "ServerModule.players.slots",
            server.players.slots.borrow().iter(),
        );
        SessionLeaks::hold(
            "ServerModule.players.accounts",
            server.players.accounts.borrow().values(),
        );
        SessionLeaks::hold(
            "ServerModule.controller_index",
            server.controller_index.borrow().values(),
        );
        SessionLeaks::hold(
            "ServerModule.asteroid_systems",
            server.asteroid_systems.borrow().values(),
        );
        SessionLeaks::hold(
            "ServerModule.system_map",
            server.system_map.borrow().values(),
        );
        SessionLeaks::hold(
            "ServerModule.global_solar_map",
            server.global_solar_map.borrow().values(),
        );
        SessionLeaks::hold(
            "ServerModule.global_non_solar_map",
            server.global_non_solar_map.borrow().values(),
        );

        let content = ContentModule::current();
        SessionLeaks::hold("ContentModule", [&content]);
        SessionLeaks::hold("ContentModule.base_pop", content.base_pop.borrow().iter());
        SessionLeaks::hold("ContentModule.players", content.players.borrow().values());
        SessionLeaks::hold(
            "ContentModule.base_infos",
            content.base_infos.borrow().values(),
        );
        for base in content.base_infos.borrow().values() {
            SessionLeaks::hold("BaseInfo.rooms", base.rooms.borrow().values());
            SessionLeaks::hold("BaseInfo.npcs", base.npcs.borrow().values());
            SessionLeaks::hold(
                "BaseInfo.running_scenes",
                base.running_scenes.borrow().iter(),
            );
        }
        SessionLeaks::hold(
            "ContentModule.npc_characters",
            content.npc_characters.borrow().values(),
        );
        SessionLeaks::hold(
            "ContentModule.npc_ship_archetypes",
            content.npc_ship_archetypes.borrow().values(),
        );
        SessionLeaks::hold("ContentModule.pilots", content.pilots.borrow().values());
        SessionLeaks::hold(
            "ContentModule.formations",
            content.formations.borrow().values(),
        );
        SessionLeaks::hold("ContentModule.dialogs", content.dialogs.borrow().values());
        SessionLeaks::hold("ContentModule.news", content.news.borrow().iter());
        SessionLeaks::hold("ContentModule.gcs_manager", [&content.gcs_manager]);
        SessionLeaks::hold(
            "ContentModule.gcs_handlers_by_kind",
            content.gcs_handlers_by_kind.borrow().values(),
        );
        SessionLeaks::hold(
            "ContentModule.message_router",
            content.message_router.borrow().iter(),
        );
        let systems = SystemInfo::get_all();
        SessionLeaks::hold("SystemInfo", systems.values());
        for system in systems.values() {
            SessionLeaks::hold("SystemInfo.zones", system.zones.borrow().values());
            SessionLeaks::hold("SystemInfo.ships", system.ships.borrow().iter());
            SessionLeaks::hold("SystemInfo.lanes", system.lanes.borrow().iter());
            SessionLeaks::hold("SystemInfo.npc_objects", system.npc_objects.borrow().iter());
        }

        let transport = RpcLocalModule::current();
        SessionLeaks::hold("RpcLocalModule", [&transport]);
        SessionLeaks::hold("RpcLocalModule.client", [&transport.client]);
        SessionLeaks::hold("RpcLocalModule.server_stub", [&transport.server_stub]);
        SessionLeaks::hold("RpcLocalModule.queue", transport.queue.borrow().iter());
    }
    fn census(session: i32) -> Option<Vec<String>> {
        let Some(folder) = TestDriver::variable("LIBERTY_USER_DATA") else {
            TestDriver::finish(false, Some("LIBERTY_USER_DATA is not set"));
            return None;
        };
        let path = FileSystem::join(&folder, &format!("session-{session}.census.txt"));
        if !ServerCensus::write_census(&path, false) {
            TestDriver::finish(
                false,
                Some(&format!("the census of session {session} was not written")),
            );
            return None;
        }
        let bytes = FileSystem::read_all_bytes(&path).expect("The census cannot be read.");
        Some(
            String::from_utf8_lossy(&bytes)
                .lines()
                .map(str::to_string)
                .collect(),
        )
    }
    fn check_session(session: i32, first: &[String]) -> bool {
        let Some(lines) = Self::census(session) else {
            return false;
        };
        match SessionLeaks::check() {
            Ok(count) => TestDriver::report(&format!(
                "session {session}: the {count} objects of the session before were collected"
            )),
            Err(alive) => {
                TestDriver::finish(
                    false,
                    Some(&format!(
                        "session {session}: {} objects alive from the session before: {}",
                        alive.len(),
                        SessionLeaks::shown(&alive)
                    )),
                );
                return false;
            }
        }
        for index in 0..first.len().max(lines.len()) {
            let expected = first.get(index).map_or("(end)", String::as_str);
            let actual = lines.get(index).map_or("(end)", String::as_str);
            if Self::compared(expected) != Self::compared(actual) {
                TestDriver::finish(
                    false,
                    Some(&format!(
                        "the census of session {session} differs from session 1's at line {}: '{actual}', was '{expected}'",
                        index + 1
                    )),
                );
                return false;
            }
        }
        TestDriver::report(&format!(
            "session {session}: census as session 1's ({} lines)",
            lines.len()
        ));
        true
    }
    async fn quit_to_menu(session: i32) {
        TestDriver::report(&format!("session {session}: quit to the main menu"));
        Self::hold_session();
        KeyMap::send_event(UserCommand::ExitGame, false);
        RouteSteps::when(TestDriver::reach_idle_menu).await;
    }
    async fn run() {
        let Some(first) = Self::census(1) else {
            return;
        };
        TestDriver::report("session 1: census written");
        if !TestDriver::load_save() {
            return;
        }
        TestDriver::report("session 1: save loaded");
        RouteSteps::when(TestDriver::idle_in_base).await;
        TestDriver::report("session 1: in the base");
        Self::quit_to_menu(1).await;
        if !Self::check_session(2, &first) {
            return;
        }
        Intro::choose_menu_button(IntroState::NewGame);
        TestDriver::report("session 2: new game");
        RouteSteps::when(|| {
            TestDriver::in_environment(&Space::get_environment())
                && !Space::is_loading()
                && Space::get_player().is_some()
        })
        .await;
        TestDriver::report("session 2: in space");
        Self::quit_to_menu(2).await;
        if !Self::check_session(3, &first) || !TestDriver::load_save() {
            return;
        }
        TestDriver::report("session 3: save loaded");
        RouteSteps::when(TestDriver::launch_and_fly).await;
        TestDriver::finish(true, None);
    }
}
