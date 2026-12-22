use crate::bases::Gameflow;
use crate::bases::ScriptSequence;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::FlyRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::common::BaseId;
use liberty_game::common::ObjectId;
use liberty_game::common::Universe;
use liberty_game::common::UniverseStarSystemSystemObject;
use std::rc::Rc;

pub struct DockRoute;

impl DockRoute {
    pub const ROUTE: TestRoute = TestRoute::new("dock", || Box::pin(Self::run()));
    pub const MULTIPLAYER: TestRoute =
        TestRoute::new("mp-dock", || Box::pin(Self::run_multiplayer()));
    pub fn nearest_dock(base: BaseId) -> ObjectId {
        Self::nearest_object(|object| object.dock_with.get() == base)
    }
    pub fn nearest_object(
        accepts: impl Fn(&Rc<UniverseStarSystemSystemObject>) -> bool,
    ) -> ObjectId {
        let position = Autopilot::player_object().get_position();
        let mut nearest = ObjectId::none();
        let mut nearest_distance = 0.0;
        let Some(system) = Universe::get_system(Player::system()) else {
            return nearest;
        };
        let object = UniverseStarSystemSystemObject::new();
        for index in 0..system.get_object_count() {
            if !system.get_object(index as i32, &object) || !accepts(&object) {
                continue;
            }
            let distance = (object.position.get() - position).magnitude();
            if nearest == ObjectId::none() || distance < nearest_distance {
                nearest = ObjectId::from_nickname(Some(&object.nickname.borrow()));
                nearest_distance = distance;
            }
        }
        nearest
    }
    async fn run() {
        FlyRoute::start();
        Self::fly_out_and_dock().await;
    }
    async fn run_multiplayer() {
        ScriptSequence::set_transition_scripts(0.0);
        RouteSteps::join_server().await;
        Self::fly_out_and_dock().await;
    }
    async fn fly_out_and_dock() {
        let mut launch_base = BaseId::none();
        RouteSteps::when(|| {
            if Player::is_docked() {
                launch_base = Player::get_base();
            }
            TestDriver::launch_and_fly()
        })
        .await;
        let dock = Self::nearest_dock(launch_base);
        if dock == ObjectId::none() {
            RouteSteps::fail::<()>("the base launched from has no dock in the system").await;
        }
        if !TestDriver::dock_with(dock) {
            return;
        }
        TestDriver::report("docking");
        RouteSteps::when(|| TestDriver::in_environment(&Gameflow::get()) && Player::is_docked())
            .await;
        TestDriver::finish(
            Player::get_base() == launch_base,
            Some("docked in another base"),
        );
    }
}
