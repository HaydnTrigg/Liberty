use crate::PerformanceOptions;
use crate::common::DisplayMode;
use crate::flight::CameraSpeed;
use crate::flight::HudCameraBase;
use crate::interface::Intro;
use crate::interface::IntroState;
use crate::screens::NeuroNetPreferences;
use crate::screens::PreferencesButton;
use crate::test::FramesRoute;
use crate::test::InputRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;

pub struct CameraSpeedRoute;

impl CameraSpeedRoute {
    pub const ROUTE: TestRoute = TestRoute::new("camera-speed", || Box::pin(Self::run()));
    pub const STEP_TIME: u64 = 5000;
    pub const PAGE_SETTLE_TIME: u64 = 500;
    pub const FASTEST_PERCENT: i32 = 100;
    fn applied_is(speed: CameraSpeed) -> bool {
        (HudCameraBase::camera_speed().scale() - speed.scale()).abs() < 0.001
    }
    fn saved_is(speed: CameraSpeed) -> bool {
        let path = PerformanceOptions::get_path(NeuroNetPreferences::PERF_OPTIONS_FILE);
        let saved = std::fs::read_to_string(path).ok().and_then(|text| {
            text.lines().find_map(|line| {
                line.split_once('=')
                    .filter(|(name, _)| name.trim() == PerformanceOptions::CAMERA_SPEED)
                    .and_then(|(_, value)| value.trim().parse::<f32>().ok())
            })
        });
        saved.is_some_and(|share| (share - speed.share()).abs() < 0.005)
    }
    async fn expect(speed: CameraSpeed, what: &str) {
        if !Self::applied_is(speed) || !Self::saved_is(speed) {
            RouteSteps::fail::<()>(&format!(
                "the camera speed is {:.2}, not {:.2}, {what}",
                HudCameraBase::camera_speed().scale(),
                speed.scale()
            ))
            .await;
        }
        TestDriver::report(&format!("camera speed {:.2} {what}", speed.scale()));
    }
    async fn run() {
        RouteSteps::until(
            Intro::is_menu_idle,
            Self::STEP_TIME,
            "the main menu did not show",
        )
        .await;
        Self::expect(CameraSpeed::default(), "by default, applied and saved").await;
        InputRoute::click(
            |target| Intro::get_menu_button_center(IntroState::Options, target),
            "the Options button is not on the screen",
            None,
        )
        .await;
        RouteSteps::until(
            || Intro::get_options().is_some(),
            Self::STEP_TIME,
            "the options did not open",
        )
        .await;
        let general = PreferencesButton::Interface;
        InputRoute::click(
            |target| {
                Intro::get_options().is_some_and(|options| options.tab_center(general.0, target))
            },
            "the General tab is not on the screen",
            None,
        )
        .await;
        RouteSteps::until(
            || {
                Intro::get_options().is_some_and(|options| {
                    options.shown_page.get() == general && !options.page_chosen.get()
                })
            },
            Self::STEP_TIME,
            "the General page did not show",
        )
        .await;
        RouteSteps::wait(Self::PAGE_SETTLE_TIME).await;
        let Some(options) = Intro::get_options() else {
            return RouteSteps::fail("the options closed").await;
        };
        let ids = NeuroNetPreferences::IDS_OPTION_CAMERA_SPEED;
        let row = NeuroNetPreferences::find_interface_row(&options, ids);
        if row < 0 {
            return RouteSteps::fail("the General page has no camera speed row").await;
        }
        let shown = NeuroNetPreferences::get_option_row_value(
            &NeuroNetPreferences::get_page_option(&options, row),
        );
        if shown as i32 != CameraSpeed::default().percent() {
            return RouteSteps::fail(&format!("the camera speed slider is at {shown}")).await;
        }
        TestDriver::report(&format!(
            "the camera speed slider is in row {row} at {shown}"
        ));
        FramesRoute::capture("options").await;
        options.set_slider_option(ids, Self::FASTEST_PERCENT, row);
        NeuroNetPreferences::press(&options, PreferencesButton::Accept);
        Self::expect(CameraSpeed::FASTEST, "after the options were accepted").await;
        PerformanceOptions::require_callback(PerformanceOptions::CAMERA_SPEED)
            .set_value(CameraSpeed::default().share());
        PerformanceOptions::load(NeuroNetPreferences::PERF_OPTIONS_FILE, &DisplayMode::new());
        PerformanceOptions::apply_all();
        Self::expect(CameraSpeed::FASTEST, "loaded back from the options file").await;
        TestDriver::finish(true, None);
    }
}
