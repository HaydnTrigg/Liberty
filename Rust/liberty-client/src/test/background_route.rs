use crate::ClientConfig;
use crate::test::FlyRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::common::ServerClock;
use liberty_game::common::Timing;

pub struct BackgroundRoute;

impl BackgroundRoute {
    pub const ROUTE: TestRoute = TestRoute::new("background", || Box::pin(Self::run()));
    pub const INACTIVE_FRAMES: u32 = 180;
    pub const SETTLE_TIME: u64 = 1000;
    pub const ANSWER_TIME: u64 = 10000;
    pub const MOST_LEAD_CHANGE: f64 = 0.25;
    fn server_lead() -> f64 {
        ServerClock::batch_time() - Timing::get_global_time()
    }
    async fn run() {
        FlyRoute::start();
        RouteSteps::when(TestDriver::launch_and_fly).await;
        RouteSteps::until(
            || ServerClock::batch_time() > 0.0,
            Self::ANSWER_TIME,
            "the server sent no time",
        )
        .await;
        ClientConfig::current().run_inactive.set(false);
        RouteSteps::wait(Self::SETTLE_TIME).await;
        let lead = Self::server_lead();
        TestDriver::deactivate(Self::INACTIVE_FRAMES);
        RouteSteps::until(
            || TestDriver::inactive_frames_left() == 0,
            Self::ANSWER_TIME,
            "the game did not stop while inactive",
        )
        .await;
        RouteSteps::wait(Self::SETTLE_TIME).await;
        let change = Self::server_lead() - lead;
        TestDriver::report(&format!(
            "the server's clock moved {change:.3} s more than the client's over {} inactive frames",
            Self::INACTIVE_FRAMES
        ));
        if change.abs() > Self::MOST_LEAD_CHANGE {
            RouteSteps::fail::<()>("the server ran while the client was inactive").await;
        }
        TestDriver::finish(true, None);
    }
}
