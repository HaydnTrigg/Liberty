use crate::common::Letterbox;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::FlyRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::content::bases::BaseInfo;

pub struct StorySceneRoute;

impl StorySceneRoute {
    pub const ROUTE: TestRoute = TestRoute::new("story-scene", || Box::pin(Self::run()));
    pub const SCENE_TIME: u64 = 15000;
    async fn run() {
        FlyRoute::start();
        RouteSteps::when(Player::is_docked).await;
        TestDriver::report("in the base");
        let entered = Autopilot::game_now();
        loop {
            let scenes = BaseInfo::find(Player::get_base())
                .map_or(0, |base| base.running_scenes.borrow().len());
            let letterbox = Letterbox::is_on();
            if scenes > 0 && letterbox {
                TestDriver::report(&format!("{scenes} scene(s) running, the letterbox on"));
                TestDriver::finish(true, None);
            } else if Autopilot::game_now().wrapping_sub(entered) > Self::SCENE_TIME {
                TestDriver::finish(
                    false,
                    Some(&format!(
                        "no scene started ({scenes} running, letterbox {})",
                        if letterbox { "on" } else { "off" }
                    )),
                );
            }
            RouteSteps::when(Player::is_docked).await;
        }
    }
}
