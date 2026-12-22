use crate::test::TestDriver;
use crate::test::TestRoute;

pub struct MenuRoute;

impl MenuRoute {
    pub const ROUTE: TestRoute = TestRoute::new("menu", || Box::pin(Self::run()));
    async fn run() {
        TestDriver::finish(true, None);
    }
}
