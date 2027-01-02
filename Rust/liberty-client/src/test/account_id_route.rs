use crate::LoginManager;
use crate::interface::Intro;
use crate::interface::IntroState;
use crate::interface::RichTextEditWindow;
use crate::interface::ServerPageButton;
use crate::interface::Window3D;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::screens::NeuroNetError;
use crate::screens::PromptAnswer;
use crate::screens::find_window_by_type;
use crate::test::MultiplayerMenuRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_files::file_systems::FileSystem;
use liberty_game::MD5Hash;
use liberty_game::common::PlayerAccount;
use std::rc::Rc;

pub struct AccountIdRoute;

impl AccountIdRoute {
    pub const ROUTE: TestRoute = TestRoute::new("account-id", || Box::pin(Self::run()));
    const SHOW_TIME: u64 = 10000;
    const DIALOG_SETTLE_FRAMES: u32 = 30;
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
        RouteSteps::wait(TestDriver::SETTLE_TIME).await;
        TestDriver::capture("account-id-servers");

        TestDriver::report("opening the account ID page from the server list");
        Self::open_account_page().await;
        let page = Intro::get_page_account_select();
        if page.entered_key() != first_key {
            return RouteSteps::end(false, "the account ID page did not show the saved ID").await;
        }
        RouteSteps::wait(TestDriver::SETTLE_TIME).await;
        TestDriver::capture("account-id");

        TestDriver::report("changing the account ID");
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
        Self::wait_for_page(IntroState::Servers).await;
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
        TestDriver::finish(true, None);
    }
    async fn open_account_page() {
        Intro::get_page_server_select().handle_command(
            WindowCommand::TextMessageButtonClicked,
            None::<&Rc<dyn WindowControl>>,
            ServerPageButton::Account.0,
        );
        Self::wait_for_page(IntroState::Account).await;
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
