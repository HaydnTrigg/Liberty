use crate::common::Mouse;
use crate::interface::Intro;
use crate::interface::IntroState;
use crate::screens::PreferencesButton;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_platform::VirtualKey;
use liberty_platform::input::Mouse as PlatformMouse;
use liberty_platform::interop::Point;

pub struct InputRoute;

impl InputRoute {
    pub const ROUTE: TestRoute = TestRoute::new("input", || Box::pin(Self::run()));
    pub const STEP_TIME: u64 = 5000;
    pub const PAGE_SETTLE_TIME: u64 = 300;
    pub const MAX_MOVE_PER_FRAME: i32 = 8;
    pub const TAB_COUNT: i32 = 4;
    pub fn move_to(target: Point) -> bool {
        let position = Mouse::position();
        let pixels_per_count = PlatformMouse::pixels_per_count();
        let counts = |delta: i32| {
            ((delta as f32 / pixels_per_count).round() as i32)
                .clamp(-Self::MAX_MOVE_PER_FRAME, Self::MAX_MOVE_PER_FRAME)
        };
        let (counts_x, counts_y) = (counts(target.x - position.x), counts(target.y - position.y));
        if counts_x == 0 && counts_y == 0 {
            return true;
        }
        PlatformMouse::inject(counts_x, counts_y, 0);
        false
    }
    pub async fn click(
        mut find: impl FnMut(&mut Point) -> bool,
        missing: &str,
        reached: Option<&str>,
    ) {
        let mut target = Point::default();
        RouteSteps::when(|| {
            if !find(&mut target) {
                TestDriver::finish(false, Some(missing));
                return false;
            }
            Self::move_to(target)
        })
        .await;
        if let Some(reached) = reached {
            TestDriver::report(reached);
        }
        PlatformMouse::inject_button(0, true);
        RouteSteps::next().await;
        PlatformMouse::inject_button(0, false);
    }
    async fn run() {
        Self::click(
            |target| Intro::get_menu_button_center(IntroState::Options, target),
            "the Options button is not on the screen",
            Some("the mouse on Options"),
        )
        .await;
        RouteSteps::until(
            || Intro::get_options().is_some(),
            Self::STEP_TIME,
            "the options did not open",
        )
        .await;
        TestDriver::report("options open");
        RouteSteps::wait(Self::PAGE_SETTLE_TIME).await;
        for tab in 0..Self::TAB_COUNT {
            Self::click(
                |target| {
                    Intro::get_options().is_some_and(|options| options.tab_center(tab, target))
                },
                "the options' tab is not on the screen",
                None,
            )
            .await;
            let page = PreferencesButton(tab);
            RouteSteps::until(
                || {
                    Intro::get_options().is_some_and(|options| {
                        options.shown_page.get() == page && !options.page_chosen.get()
                    })
                },
                Self::STEP_TIME,
                &format!("the options page {tab} did not show"),
            )
            .await;
            TestDriver::report(&format!("options page {tab}"));
            RouteSteps::wait(Self::PAGE_SETTLE_TIME).await;
        }
        TestDriver::post_key(VirtualKey::Escape);
        RouteSteps::until(
            Intro::is_menu_idle,
            2 * Self::STEP_TIME,
            "Escape did not bring the main menu back",
        )
        .await;
        TestDriver::finish(true, None);
    }
}
