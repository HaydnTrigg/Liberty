use crate::interface::Intro;
use crate::test::Autopilot;
use crate::test::FlyRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_rendering::interop::RenderHost;

pub struct FramesRoute;

impl FramesRoute {
    pub const ROUTE: TestRoute = TestRoute {
        prepare: Some(Self::prepare),
        ..TestRoute::new("frames", || Box::pin(Self::run()))
    };
    pub const MENU_TIME: u64 = 1000;
    pub const BASE_TIME: u64 = 1000;
    pub async fn capture(scene: &str) {
        let Some(folder) =
            TestDriver::variable("LIBERTY_USER_DATA").filter(|_| RenderHost::started())
        else {
            TestDriver::finish(false, Some("the frame could not be captured"));
            return std::future::pending().await;
        };
        if !RenderHost::pipeline()
            .borrow_mut()
            .capture_next_frame(Some(&format!("{folder}\\{scene}.bmp")))
        {
            TestDriver::finish(false, Some("print_screen failed"));
            return std::future::pending().await;
        }
        RouteSteps::next().await;
        TestDriver::report(&format!("{scene} captured"));
    }
    fn prepare() {
        Intro::choose_scene(0);
    }
    async fn run() {
        RouteSteps::wait(Self::MENU_TIME).await;
        Self::capture("menu").await;
        FlyRoute::start();
        let mut start = Autopilot::game_now();
        RouteSteps::when(|| {
            let now = Autopilot::game_now();
            if !TestDriver::idle_in_base() {
                start = now;
            }
            now.wrapping_sub(start) > Self::BASE_TIME
        })
        .await;
        Self::capture("base").await;
        RouteSteps::when(TestDriver::launch_and_fly).await;
        Self::capture("space").await;
        TestDriver::finish(true, None);
    }
}
