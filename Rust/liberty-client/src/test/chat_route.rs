use crate::ClientConfig;
use crate::ClientMain;
use crate::common::DisplayManager;
use crate::interface::BaseRichTextWindow;
use crate::interface::Window3D;
use crate::screens::Chat;
use crate::screens::ChatTextInputDisplay;
use crate::screens::find_window;
use crate::test::FlyRoute;
use crate::test::FramesRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;

pub struct ChatRoute;

impl ChatRoute {
    pub const ROUTE: TestRoute = TestRoute::new("chat", || Box::pin(Self::run()));
    const WIDE_SIZE: (u32, u32) = (1856, 1000);
    const MODE_TIME: u64 = 5000;
    const SETTLE_TIME: u64 = 1000;
    const CENTRE_TOLERANCE: i32 = 2;
    async fn run() {
        FlyRoute::start();
        RouteSteps::when(TestDriver::launch_and_fly).await;
        let mode = ClientConfig::current().display.as_ref().duplicate();
        mode.width.set(Self::WIDE_SIZE.0);
        mode.height.set(Self::WIDE_SIZE.1);
        DisplayManager::set_display_mode(ClientMain::main_window(), &mode);
        RouteSteps::until(
            || DisplayManager::screen_width() == Self::WIDE_SIZE.0 as i32,
            Self::MODE_TIME,
            "the window did not widen",
        )
        .await;
        RouteSteps::wait(Self::SETTLE_TIME).await;
        FramesRoute::capture("space").await;
        RouteSteps::wait(Self::SETTLE_TIME).await;
        Chat::set_input_open(true);
        RouteSteps::wait(Self::SETTLE_TIME).await;
        FramesRoute::capture("chat").await;
        RouteSteps::wait(Self::SETTLE_TIME).await;
        let Some(input) = find_window::<ChatTextInputDisplay>("CTID")
            .filter(|input| input.window3d_base().visible.get())
        else {
            return RouteSteps::fail("the chat input did not open").await;
        };
        let screen = input.base_rich_text_window_base().screen_rectangle.get();
        let width = DisplayManager::screen_width();
        let spans = format!(
            "the chat input spans x {}..{} of {width}",
            screen.left, screen.right
        );
        if (screen.left + screen.right - width).abs() > Self::CENTRE_TOLERANCE {
            return RouteSteps::fail(&format!("{spans}, not the middle")).await;
        }
        TestDriver::report(&spans);
        TestDriver::finish(true, None);
    }
}
