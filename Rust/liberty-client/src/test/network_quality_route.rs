use crate::PerformanceOptions;
use crate::bases::ScriptSequence;
use crate::flight::ObjectKind;
use crate::flight::PlayerControls;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::FlyRoute;
use crate::test::RouteSteps;
use crate::test::StreamCheck;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::common::NetworkQuality;
use liberty_game::common::ServerClock;
use liberty_game::server::ServerModule;

pub struct NetworkQualityRoute;

impl NetworkQualityRoute {
    pub const ROUTE: TestRoute = TestRoute::new("network-quality", || Box::pin(Self::run()));
    pub const MULTIPLAYER: TestRoute =
        TestRoute::new("mp-network-quality", || Box::pin(Self::run_multiplayer()));
    const ANSWER_TIME: u64 = 5000;
    const MEASURE_TIME: f64 = 8.0;
    const LOCAL_SHARE: u64 = 5;
    const LOCAL_SHARE_OF: u64 = 4;
    async fn run() {
        FlyRoute::start();
        Self::switch(false).await;
    }
    async fn run_multiplayer() {
        ScriptSequence::set_transition_scripts(0.0);
        RouteSteps::join_server().await;
        Self::switch(true).await;
    }
    fn server_quality() -> Option<NetworkQuality> {
        ServerModule::is_loaded().then(|| {
            ServerModule::current()
                .players
                .get(Player::client_id())
                .network_quality
                .get()
        })
    }
    fn ships() -> usize {
        Autopilot::objects(ObjectKind::Ship).len() - 1
    }
    async fn choose(quality: NetworkQuality) -> u64 {
        PerformanceOptions::require_callback(PerformanceOptions::NETWORK_QUALITY)
            .set_value(quality.value());
        if let Some(before) = Self::server_quality() {
            RouteSteps::until_why(
                || Self::server_quality() == Some(quality),
                Self::ANSWER_TIME,
                || {
                    format!(
                        "the option changed from {} to {} network quality, but the server still uses {}",
                        before.name(),
                        quality.name(),
                        Self::server_quality().unwrap_or(before).name()
                    )
                },
            )
            .await;
            TestDriver::report(&format!(
                "the server went from {} to {} network quality for the player",
                before.name(),
                quality.name()
            ));
        }
        let start = StreamCheck::updates();
        let start_time = ServerClock::batch_time();
        RouteSteps::when(|| ServerClock::batch_time() - start_time > Self::MEASURE_TIME).await;
        let updates = StreamCheck::updates() - start;
        TestDriver::report(&format!(
            "at {} network quality the client received {updates} updates in {} s of server time from {} ships",
            quality.name(),
            Self::MEASURE_TIME,
            Self::ships()
        ));
        updates
    }
    async fn switch(remote: bool) {
        RouteSteps::when(TestDriver::launch_and_fly).await;
        Autopilot::protect();
        PlayerControls::set_throttle(0.0);
        let high = Self::choose(NetworkQuality::High).await;
        let low = Self::choose(NetworkQuality::Low).await;
        if remote && low >= high {
            RouteSteps::fail::<()>(&format!(
                "the client received {low} updates at Low network quality, no fewer than the {high} at High"
            ))
            .await;
        }
        if !remote && low * Self::LOCAL_SHARE < high * Self::LOCAL_SHARE_OF {
            RouteSteps::fail::<()>(&format!(
                "the local client received {low} updates at Low network quality and {high} at High, though it gets every object every tick"
            ))
            .await;
        }
        TestDriver::finish(true, None);
    }
}
