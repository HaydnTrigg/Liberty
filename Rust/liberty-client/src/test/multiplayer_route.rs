use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;

pub struct MultiplayerRoute;

impl MultiplayerRoute {
    pub const ROUTE: TestRoute = TestRoute::new("multiplayer", || Box::pin(Self::run()));
    async fn run() {
        RouteSteps::join_server().await;
        RouteSteps::when(TestDriver::launch_and_fly).await;
        TestDriver::finish(true, None);
    }
}
