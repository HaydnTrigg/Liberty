use crate::flight::Space;
use crate::interface::Intro;
use crate::interface::IntroState;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;

pub struct NewGameRoute;

impl NewGameRoute {
    pub const ROUTE: TestRoute = TestRoute::new("newgame", || Box::pin(Self::run()));
    async fn run() {
        Intro::choose_menu_button(IntroState::NewGame);
        TestDriver::report("new game");
        RouteSteps::when(|| {
            TestDriver::in_environment(&Space::get_environment())
                && !Space::is_loading()
                && Space::get_player().is_some()
        })
        .await;
        TestDriver::finish(true, None);
    }
}
