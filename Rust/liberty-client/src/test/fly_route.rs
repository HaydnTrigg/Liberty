use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;

pub struct FlyRoute;

impl FlyRoute {
    pub const ROUTE: TestRoute = TestRoute::new("fly", || Box::pin(Self::run()));
    async fn run() {
        Self::start();
        RouteSteps::when(TestDriver::launch_and_fly).await;
        TestDriver::finish(true, None);
    }
    pub fn start() {
        if TestDriver::load_save() {
            TestDriver::report("save loaded");
        }
    }
}
