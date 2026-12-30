use crate::bases::ScriptSequence;
use crate::common::FrameTiming;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::test::FlyRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::common::ServerClock;
use liberty_platform::VirtualKey;

pub struct PauseRoute;

impl PauseRoute {
    pub const ROUTE: TestRoute = TestRoute::new("pause", || Box::pin(Self::run()));
    pub const MULTIPLAYER: TestRoute =
        TestRoute::new("mp-pause", || Box::pin(Self::run_multiplayer()));
    pub const PAUSE_TIME: u64 = 3000;
    pub const ANSWER_TIME: u64 = 10000;
    async fn run() {
        FlyRoute::start();
        Self::pause(true).await;
    }
    async fn run_multiplayer() {
        ScriptSequence::set_transition_scripts(0.0);
        RouteSteps::join_server().await;
        Self::pause(false).await;
    }
    async fn server_time_after(time: f64, why: &str) {
        RouteSteps::until(|| ServerClock::batch_time() > time, Self::ANSWER_TIME, why).await;
    }
    async fn pause(stops: bool) {
        RouteSteps::when(TestDriver::launch_and_fly).await;
        Self::server_time_after(0.0, "the server sent no time").await;
        KeyMap::send_event(UserCommand::Pause, false);
        RouteSteps::until(
            FrameTiming::is_suspended,
            Self::ANSWER_TIME,
            "the pause menu did not open",
        )
        .await;
        RouteSteps::wait(500).await;
        let paused_at = ServerClock::batch_time();
        RouteSteps::wait(Self::PAUSE_TIME).await;
        let moved = ServerClock::batch_time() - paused_at;
        TestDriver::report(&format!("the server time moved {moved:.3} s while paused"));
        if (moved > 0.0) == stops {
            RouteSteps::fail::<()>(if stops {
                "the server's clock ran while the only player paused"
            } else {
                "the server's clock stopped while a multiplayer player paused"
            })
            .await;
        }
        TestDriver::post_key(VirtualKey::Escape);
        RouteSteps::until(
            || !FrameTiming::is_suspended(),
            Self::ANSWER_TIME,
            "the pause menu did not close",
        )
        .await;
        Self::server_time_after(
            ServerClock::batch_time(),
            "the server's clock did not run again",
        )
        .await;
        TestDriver::report("the server's clock runs again");
        TestDriver::finish(true, None);
    }
}
