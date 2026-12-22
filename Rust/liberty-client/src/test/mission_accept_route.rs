use crate::test::FlyRoute;
use crate::test::MissionTest;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;

pub struct MissionAcceptRoute;

impl MissionAcceptRoute {
    pub const ROUTE: TestRoute = TestRoute::new("mission-accept", || Box::pin(Self::run()));
    pub const MULTIPLAYER: TestRoute =
        TestRoute::new("mp-mission", || Box::pin(Self::run_multiplayer()));
    async fn run() {
        FlyRoute::start();
        MissionTest::accept_first_job().await;
        TestDriver::finish(true, None);
    }
    async fn run_multiplayer() {
        RouteSteps::join_server().await;
        MissionTest::accept_first_job().await;
        TestDriver::finish(true, None);
    }
}
