use crate::screens::Player;
use crate::test::DockRoute;
use crate::test::FlyRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::common::ObjectId;
use liberty_game::common::SystemId;

pub struct JumpRoute;

impl JumpRoute {
    pub const ROUTE: TestRoute = TestRoute::new("jump", || Box::pin(Self::run()));
    pub fn nearest_gate() -> ObjectId {
        DockRoute::nearest_object(|object| object.goto_system.get() != SystemId::none())
    }
    async fn run() {
        FlyRoute::start();
        RouteSteps::when(TestDriver::in_control_in_space).await;
        let start_system = Player::system();
        let gate = Self::nearest_gate();
        if gate == ObjectId::none() {
            TestDriver::finish(false, Some("the system has no jump gate or hole"));
        } else if TestDriver::dock_with(gate) {
            TestDriver::report("in space, docking with the gate");
        }
        RouteSteps::when(|| TestDriver::in_control_in_space() && Player::system() != start_system)
            .await;
        TestDriver::finish(true, None);
    }
}
