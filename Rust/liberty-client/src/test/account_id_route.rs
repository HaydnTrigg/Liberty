use crate::LoginManager;
use crate::common::Mouse;
use crate::interface::AccountPageButton;
use crate::interface::Intro;
use crate::interface::IntroState;
use crate::interface::KeyMap;
use crate::interface::MouseRay;
use crate::interface::RichTextEditWindow;
use crate::interface::ServerPageButton;
use crate::interface::UIPageIUIPage;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::WindowCast;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowManager;
use crate::screens::NeuroNetError;
use crate::screens::NeuroNetPause;
use crate::screens::NeuroNetPreferences;
use crate::screens::PauseAction;
use crate::screens::PreferencesButton;
use crate::screens::PromptAnswer;
use crate::screens::find_window_by_type;
use crate::test::FramesRoute;
use crate::test::InputRoute;
use crate::test::MultiplayerMenuRoute;
use crate::test::OptionRowsRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_files::file_systems::FileSystem;
use liberty_game::MD5Hash;
use liberty_game::common::PlayerAccount;
use liberty_platform::interop::Point;
use std::rc::Rc;

pub struct AccountIdRoute;

impl AccountIdRoute {
    pub const ROUTE: TestRoute = TestRoute::new("account-id", || Box::pin(Self::run()));
    const SHOW_TIME: u64 = 10000;
    const GAME_TIME: u64 = 30000;
    const DIALOG_SETTLE_FRAMES: u32 = 30;
    const AWAY_PIXELS: i32 = 300;
    const NEW_RAW_KEY: &str = "0123abcd-4567ef01-89abcdef-fedcba98";
    async fn run() {
        LoginManager::set_use_internet(false);
        TestDriver::report("creating an account");
        Intro::choose_menu_button(IntroState::Multiplayer);
        RouteSteps::until(
            || MultiplayerMenuRoute::notice().is_some(),
            Self::SHOW_TIME,
            "the notice was not shown",
        )
        .await;
        if let Some(notice) = MultiplayerMenuRoute::notice() {
            notice.close(PromptAnswer::Yes);
        }
        Self::wait_for_page(IntroState::Account).await;
        Intro::get_page_account_select().accept();
        Self::wait_for_page(IntroState::Servers).await;
        let Some(first_key) = PlayerAccount::text_key().filter(|_| PlayerAccount::exists()) else {
            return RouteSteps::end(false, "the first account was not saved").await;
        };
        if Intro::get_page_server_select().find("AccountID").is_some() {
            return RouteSteps::end(false, "the server list has an account ID button").await;
        }
        RouteSteps::wait(TestDriver::SETTLE_TIME).await;
        TestDriver::capture("account-id-servers");

        TestDriver::report("returning to the main menu");
        Intro::get_page_server_select().handle_command(
            WindowCommand::TextMessageButtonClicked,
            None::<&Rc<dyn WindowControl>>,
            ServerPageButton::Back.0,
        );
        Self::wait_for_menu().await;

        TestDriver::report("opening the account ID page from the options");
        InputRoute::click(
            |target| Intro::get_menu_button_center(IntroState::Options, target),
            "the Options button is not on the screen",
            None,
        )
        .await;
        Self::wait_for_options().await;
        Self::capture_sizes("account-id-options").await;
        Self::open_account_page().await;
        let page = Intro::get_page_account_select();
        if page.entered_key() != first_key {
            return RouteSteps::end(false, "the account ID page did not show the saved ID").await;
        }
        Self::capture_sizes("account-id").await;

        TestDriver::report("going back to the options");
        page.handle_command(
            WindowCommand::TextMessageButtonClicked,
            None::<&Rc<dyn WindowControl>>,
            AccountPageButton::Back.0,
        );
        Self::wait_for_options().await;

        TestDriver::report("changing the account ID");
        Self::open_account_page().await;
        let page = Intro::get_page_account_select();
        let new_key = PlayerAccount::text_key_from(Self::NEW_RAW_KEY);
        page.controls().account_id.set_text(&new_key.to_uppercase());
        page.accept();
        RouteSteps::until(
            || MultiplayerMenuRoute::notice().is_some(),
            Self::SHOW_TIME,
            "the change warning was not shown",
        )
        .await;
        RouteSteps::wait(TestDriver::SETTLE_TIME).await;
        TestDriver::capture("account-id-warning");
        if let Some(warning) = MultiplayerMenuRoute::notice() {
            warning.close(PromptAnswer::Yes);
        }
        Self::wait_for_options().await;
        if PlayerAccount::text_key().as_deref() != Some(new_key.as_str()) {
            return RouteSteps::end(false, "the new account ID was not saved").await;
        }
        let account = PlayerAccount::new();
        if !account.load_account()
            || !account.verify_account()
            || account.get_account_name_string() != Some(Self::account_name(&new_key))
        {
            return RouteSteps::end(false, "the new account ID does not log in").await;
        }

        TestDriver::report("entering an invalid account ID");
        Self::open_account_page().await;
        let page = Intro::get_page_account_select();
        if page.entered_key() != new_key {
            return RouteSteps::end(false, "the account ID page did not show the new ID").await;
        }
        let mut invalid_key: Vec<char> = new_key.chars().collect();
        if let Some(last) = invalid_key.last_mut() {
            *last = if *last == '0' { '1' } else { '0' };
        }
        let invalid_key: String = invalid_key.into_iter().collect();
        page.controls().account_id.set_text(&invalid_key);
        page.accept();
        Self::wait_for_error("the invalid account ID was not rejected").await;
        TestDriver::capture("account-id-invalid");
        Self::close_error();
        RouteSteps::wait(TestDriver::SETTLE_TIME).await;
        if PlayerAccount::text_key().as_deref() != Some(new_key.as_str())
            || Intro::get_intro_focus().state.get() != IntroState::Account
        {
            return RouteSteps::end(false, "the invalid account ID changed the account").await;
        }

        TestDriver::report("exporting the account ID");
        page.export();
        Self::wait_for_error("the export was not reported").await;
        TestDriver::capture("account-id-export");
        Self::close_error();
        let exported =
            PlayerAccount::export_path().and_then(|path| FileSystem::read_all_bytes(&path).ok());
        if exported.as_deref() != Some(new_key.to_uppercase().as_bytes()) {
            return RouteSteps::end(false, "the exported file does not hold the account ID").await;
        }

        TestDriver::report("returning to the main menu from the options");
        page.handle_command(
            WindowCommand::TextMessageButtonClicked,
            None::<&Rc<dyn WindowControl>>,
            AccountPageButton::Back.0,
        );
        Self::wait_for_options().await;
        if let Some(options) = Intro::get_options() {
            NeuroNetPreferences::press(&options, PreferencesButton::Accept);
        }
        Self::wait_for_menu().await;

        TestDriver::report("opening the options in the game");
        if !TestDriver::load_save() {
            return;
        }
        RouteSteps::until(
            TestDriver::idle_in_base,
            Self::GAME_TIME,
            "the save did not load",
        )
        .await;
        KeyMap::send_event(UserCommand::Pause, false);
        RouteSteps::until(
            || {
                if let Some(pause) = WindowManager::find_by_type(Some("NN_Pause"))
                    .and_then(|window| NeuroNetPause::cast_window(&window))
                {
                    pause.perform_action(PauseAction::Options);
                }
                Self::game_options().is_some()
            },
            Self::SHOW_TIME,
            "the options did not open in the game",
        )
        .await;
        RouteSteps::wait(TestDriver::SETTLE_TIME).await;
        TestDriver::capture("account-id-game-options");
        let Some(options) = Self::game_options() else {
            return RouteSteps::end(false, "the options closed in the game").await;
        };
        if options.controls().account_button.is_some() {
            return RouteSteps::end(false, "the game's options have an account ID entry").await;
        }
        TestDriver::finish(true, None);
    }
    async fn capture_sizes(name: &str) {
        for size in OptionRowsRoute::SIZES {
            OptionRowsRoute::resize(size).await;
            RouteSteps::wait(TestDriver::SETTLE_TIME).await;
            let scene = format!("{name}-{}x{}", size.0, size.1);
            FramesRoute::capture(&scene).await;
            let path = TestDriver::variable("LIBERTY_USER_DATA")
                .map(|folder| format!("{folder}\\{scene}.bmp"))
                .unwrap_or_default();
            RouteSteps::until(
                || FileSystem::exists(&path),
                Self::SHOW_TIME,
                "the frame was not captured",
            )
            .await;
        }
        OptionRowsRoute::resize(OptionRowsRoute::SIZES[0]).await;
    }
    fn game_options() -> Option<Rc<NeuroNetPreferences>> {
        find_window_by_type::<NeuroNetPreferences>("NN_Preferences")
            .filter(|options| options.in_game.get())
    }
    fn account_tab_center(target: &mut Point) -> bool {
        Intro::get_options()
            .and_then(|options| options.controls().account_button.clone())
            .and_then(|button| button.as_control())
            .is_some_and(|button| {
                MouseRay::world_to_pixel(button.mouse_area_transform().translation, target)
            })
    }
    async fn open_account_page() {
        let mut away = Point::default();
        if Self::account_tab_center(&mut away) {
            away.x += Self::AWAY_PIXELS;
            RouteSteps::when(|| InputRoute::move_to(away)).await;
        }
        InputRoute::click(
            Self::account_tab_center,
            "the account ID entry is not in the options",
            None,
        )
        .await;
        RouteSteps::until_why(
            || MultiplayerMenuRoute::is_page_idle(IntroState::Account),
            Self::SHOW_TIME,
            || {
                let intro = Intro::get_intro_focus();
                let options = Intro::get_options();
                format!(
                    "the account ID page was not shown: state {:?}, previous {:?}, options (shown, pressed, changed, question, slide, chosen) {:?}, mouse {:?}",
                    intro.state.get(),
                    intro.previous_state.get(),
                    options.map(|options| (
                        options.shown_page.get(),
                        options.pressed_button.get(),
                        options.page_changed.get(),
                        options.question_shown.get(),
                        options.tab_slide.get(),
                        options.page_chosen.get()
                    )),
                    Mouse::position()
                )
            },
        )
        .await;
    }
    async fn wait_for_menu() {
        RouteSteps::until(
            Intro::is_menu_idle,
            Self::SHOW_TIME,
            "the main menu was not shown",
        )
        .await;
    }
    async fn wait_for_options() {
        RouteSteps::until(
            || {
                let intro = Intro::get_intro_focus();
                intro.state.get() == IntroState::Options
                    && intro.previous_state.get() == IntroState::Options
                    && Intro::get_options().is_some_and(|options| {
                        options.tab_slide.get() >= 1.0 && !options.page_chosen.get()
                    })
            },
            Self::SHOW_TIME,
            "the options were not shown",
        )
        .await;
    }
    async fn wait_for_page(state: IntroState) {
        RouteSteps::until(
            || MultiplayerMenuRoute::is_page_idle(state),
            Self::SHOW_TIME,
            "the page was not shown",
        )
        .await;
    }
    async fn wait_for_error(why: &str) {
        RouteSteps::until(
            || find_window_by_type::<NeuroNetError>("NN_Error").is_some(),
            Self::SHOW_TIME,
            why,
        )
        .await;
        for _ in 0..Self::DIALOG_SETTLE_FRAMES {
            RouteSteps::next().await;
        }
    }
    fn close_error() {
        if let Some(error) = find_window_by_type::<NeuroNetError>("NN_Error") {
            error.close();
        }
    }
    fn account_name(key: &str) -> String {
        let name = MD5Hash::new();
        PlayerAccount::add_string(&name, key);
        name.compute_value();
        name.as_string()
    }
}
