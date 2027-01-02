use crate::ClientConfig;
use crate::ClientMain;
use crate::common::DisplayManager;
use crate::interface::Intro;
use crate::interface::IntroState;
use crate::interface::KeyMap;
use crate::interface::MouseRay;
use crate::interface::UIScroll;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::WindowCast;
use crate::interface::WindowControl;
use crate::interface::WindowManager;
use crate::screens::NeuroNetPause;
use crate::screens::NeuroNetPreferences;
use crate::screens::PauseAction;
use crate::screens::PreferencesButton;
use crate::test::FramesRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use glam::Vec3;
use liberty_platform::VirtualKey;
use liberty_platform::interop::Point;
use std::rc::Rc;

pub struct OptionRowsRoute;

impl OptionRowsRoute {
    pub const ROUTE: TestRoute = TestRoute::new("option-rows", || Box::pin(Self::run()));
    pub const SIZES: [(u32, u32); 2] = [(1024, 768), (1920, 1080)];
    const PAGES: [PreferencesButton; 2] = [PreferencesButton::Interface, PreferencesButton::Video];
    const MODE_TIME: u64 = 5000;
    const STEP_FRAMES: u32 = 600;
    const SETTLE_FRAMES: u32 = 90;
    const TOLERANCE: i32 = 2;
    async fn run() {
        RouteSteps::when(Intro::is_menu_idle).await;
        let mut failures = Vec::new();
        for size in Self::SIZES {
            Self::resize(size).await;
            RouteSteps::when(Intro::is_menu_idle).await;
            Intro::choose_menu_button(IntroState::Options);
            Self::measure_pages(Intro::get_options, "menu", size, &mut failures).await;
            TestDriver::post_key(VirtualKey::Escape);
            RouteSteps::when(Intro::is_menu_idle).await;
        }
        if !TestDriver::load_save() {
            return;
        }
        RouteSteps::when(TestDriver::idle_in_base).await;
        for size in Self::SIZES {
            Self::resize(size).await;
            RouteSteps::when(TestDriver::idle_in_base).await;
            KeyMap::send_event(UserCommand::Pause, false);
            Self::frames_until(
                || {
                    if let Some(pause) = WindowManager::find_by_type(Some("NN_Pause"))
                        .and_then(|window| NeuroNetPause::cast_window(&window))
                    {
                        pause.perform_action(PauseAction::Options);
                    }
                    Self::game_options().is_some()
                },
                "the options did not open in the game",
            )
            .await;
            Self::measure_pages(Self::game_options, "game", size, &mut failures).await;
            TestDriver::post_key(VirtualKey::Escape);
            Self::frames_until(
                || WindowManager::find(Some("NN_Preferences")).is_none(),
                "the options did not close in the game",
            )
            .await;
        }
        let failed = failures.join("; ");
        TestDriver::finish(
            failed.is_empty(),
            Some(failed.as_str()).filter(|failed| !failed.is_empty()),
        );
    }
    fn game_options() -> Option<Rc<NeuroNetPreferences>> {
        WindowManager::find(Some("NN_Preferences"))
            .and_then(|window| NeuroNetPreferences::cast_window(&window))
    }
    async fn frames(count: u32) {
        for _ in 0..count {
            RouteSteps::next().await;
        }
    }
    async fn frames_until(mut done: impl FnMut() -> bool, why: &str) {
        for _ in 0..Self::STEP_FRAMES {
            if done() {
                return;
            }
            RouteSteps::next().await;
        }
        RouteSteps::fail::<()>(why).await;
    }
    pub async fn resize((width, height): (u32, u32)) {
        if DisplayManager::screen_width() == width as i32
            && DisplayManager::screen_height() == height as i32
        {
            return;
        }
        let mode = ClientConfig::current().display.as_ref().duplicate();
        mode.width.set(width);
        mode.height.set(height);
        DisplayManager::set_display_mode(ClientMain::main_window(), &mode);
        RouteSteps::until(
            || {
                DisplayManager::screen_width() == width as i32
                    && DisplayManager::screen_height() == height as i32
            },
            Self::MODE_TIME,
            &format!("the window did not become {width}x{height}"),
        )
        .await;
        Self::frames(Self::SETTLE_FRAMES).await;
    }
    async fn measure_pages(
        options: fn() -> Option<Rc<NeuroNetPreferences>>,
        place: &str,
        (width, height): (u32, u32),
        failures: &mut Vec<String>,
    ) {
        Self::frames_until(|| options().is_some(), "the options did not open").await;
        Self::frames(Self::SETTLE_FRAMES).await;
        for page in Self::PAGES {
            if let Some(window) = options() {
                NeuroNetPreferences::press(&window, page);
            }
            Self::frames_until(
                || {
                    options().is_some_and(|options| {
                        options.shown_page.get() == page && !options.page_chosen.get()
                    })
                },
                "the options page did not show",
            )
            .await;
            Self::frames(Self::SETTLE_FRAMES).await;
            for scrolled in [false, true] {
                let Some(window) = options() else {
                    return RouteSteps::fail("the options closed").await;
                };
                if scrolled {
                    if window.offered_option_count() <= NeuroNetPreferences::OPTION_ROW_COUNT {
                        continue;
                    }
                    window.scroll_options(i32::MAX);
                    Self::frames(Self::SETTLE_FRAMES).await;
                }
                let name = format!(
                    "{place}-{}{}-{width}x{height}",
                    page.0,
                    if scrolled { "-scrolled" } else { "" }
                );
                Self::measure(&window, &name, failures);
                FramesRoute::capture(&name).await;
                Self::frames(Self::SETTLE_FRAMES).await;
                if page == PreferencesButton::Interface && scrolled {
                    Self::check_choice_arrows(&window, &name, failures);
                }
                if scrolled {
                    window.scroll_options(0);
                    Self::frames(Self::SETTLE_FRAMES).await;
                }
            }
        }
    }
    fn pixel(point: Vec3) -> Point {
        let mut pixel = Point::default();
        MouseRay::world_to_pixel(point, &mut pixel);
        pixel
    }
    fn pixel_y(point: Vec3) -> i32 {
        Self::pixel(point).y
    }
    fn check_choice_arrows(
        window: &Rc<NeuroNetPreferences>,
        name: &str,
        failures: &mut Vec<String>,
    ) {
        let row = NeuroNetPreferences::find_interface_row(
            window,
            NeuroNetPreferences::IDS_OPTION_NETWORK_QUALITY,
        );
        if row < 0 {
            return failures.push(format!("{name}: there is no network quality row"));
        }
        let controls = window.controls();
        let cycle = controls.option_choices[row as usize].cycle.clone();
        let base = cycle.ui_scroll_base();
        let to_world = base.inverse.get().inverse();
        let middle = to_world.transform_point3(Vec3::new(
            base.width.get() * 0.5,
            -base.height.get() * 0.5,
            0.0,
        ));
        let x = Self::pixel(middle).x;
        let row_y = Self::scroll_center_y(controls.option_scrolls[row as usize].as_ref());
        let arrow = Self::pixel(to_world.transform_point3(Vec3::new(0.0, -base.width.get(), 0.0)))
            .y
            - Self::pixel(to_world.transform_point3(Vec3::ZERO)).y;
        let camera = WindowManager::camera();
        for (y, rectangle, which) in [
            (row_y - arrow / 2, &base.up_arrow, "up"),
            (row_y + arrow / 2, &base.down, "down"),
        ] {
            let ray = MouseRay::screen_to_world(&camera, x as f32, y as f32).normalize();
            let hit = rectangle.contains(cycle.to_plane(ray));
            if !hit {
                failures.push(format!(
                    "{name}: a click at {x}, {y}, on the network quality row's {which} arrow, would miss it"
                ));
            }
            TestDriver::report(&format!(
                "{name}: a click at {x}, {y} on the network quality row's {which} arrow would {} it",
                if hit { "hit" } else { "miss" }
            ));
        }
    }
    fn control_y(control: &dyn WindowControl) -> i32 {
        Self::pixel_y(control.get_position())
    }
    fn scroll_center_y(scroll: &dyn UIScroll) -> i32 {
        let base = scroll.ui_scroll_base();
        let center = Vec3::new(base.width.get() * 0.5, -base.height.get() * 0.5, 0.0);
        Self::pixel_y(base.inverse.get().inverse().transform_point3(center))
    }
    fn measure(window: &Rc<NeuroNetPreferences>, name: &str, failures: &mut Vec<String>) {
        let controls = window.controls();
        let mut rows = Vec::new();
        let mut label_ys = Vec::new();
        for row in 0..NeuroNetPreferences::OPTION_ROW_COUNT as usize {
            let label = &controls.option_texts[row];
            if !label.window3d_base().visible.get() {
                continue;
            }
            let label_y = Self::control_y(label.as_ref());
            label_ys.push((row, label_y));
            let reference_text = Self::control_y(controls.option_toggle_texts[row].as_ref());
            let reference_center = Self::scroll_center_y(controls.option_scrolls[row].as_ref());
            let choice = &controls.option_choices[row];
            let shown = if choice.text.window3d_base().visible.get() {
                let text = Self::control_y(choice.text.as_ref()) - reference_text;
                let cycle = Self::scroll_center_y(choice.cycle.as_ref()) - reference_center;
                let r#box = Self::control_y(choice.r#box.as_ref()) - reference_center;
                if [text, cycle, r#box]
                    .iter()
                    .any(|offset| offset.abs() > Self::TOLERANCE)
                {
                    failures.push(format!(
                        "{name} row {row}: the choice's text, cycle and box are {text}, {cycle} and {box} px off the row"
                    ));
                }
                format!("choice text {text:+} cycle {cycle:+} box {box:+}")
            } else if controls.option_scrolls[row].window3d_base().visible.get() {
                "slider".to_string()
            } else if controls.option_toggles[row].window3d_base().visible.get() {
                "toggle".to_string()
            } else {
                "label".to_string()
            };
            rows.push(format!(
                "{row}: label {label_y} text {} center {} {shown}",
                reference_text - label_y,
                reference_center - label_y
            ));
        }
        let pitches: Vec<i32> = label_ys
            .windows(2)
            .filter(|pair| pair[1].0 == pair[0].0 + 1)
            .map(|pair| pair[1].1 - pair[0].1)
            .collect();
        if let (Some(low), Some(high)) = (pitches.iter().min(), pitches.iter().max())
            && high - low > Self::TOLERANCE
        {
            failures.push(format!("{name}: the rows are {low} to {high} px apart"));
        }
        TestDriver::report(&format!("{name}: {}", rows.join("; ")));
    }
}
