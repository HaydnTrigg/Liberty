use crate::LoginManager;
use crate::interface::Intro;
use crate::interface::IntroState;
use crate::interface::Window3D;
use crate::interface::same_window;
use crate::screens::NeuroNetPrompt;
use crate::screens::PromptAnswer;
use crate::screens::find_window_by_type;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::common::PlayerAccount;
use std::rc::Rc;

pub struct MultiplayerMenuRoute;

impl MultiplayerMenuRoute {
    pub const ROUTE: TestRoute = TestRoute::new("mp-menu", || Box::pin(Self::run()));
    const SHOW_TIME: u64 = 10000;
    async fn run() {
        let returning = PlayerAccount::exists();
        TestDriver::report(if returning {
            "choosing Multiplayer with an account"
        } else {
            "choosing Multiplayer without an account"
        });
        LoginManager::set_use_internet(false);
        Intro::choose_menu_button(IntroState::Multiplayer);
        if returning {
            RouteSteps::until(
                || {
                    if Self::notice().is_some() {
                        TestDriver::finish(
                            false,
                            Some("the notice was shown to a player with an account"),
                        );
                    }
                    Self::is_page_idle(IntroState::Servers)
                },
                Self::SHOW_TIME,
                "the server list was not shown",
            )
            .await;
        } else {
            RouteSteps::until(
                || Self::notice().is_some(),
                Self::SHOW_TIME,
                "the notice was not shown",
            )
            .await;
            RouteSteps::wait(TestDriver::SETTLE_TIME).await;
            TestDriver::capture("notice");
            TestDriver::report("accepting the notice");
            if let Some(notice) = Self::notice() {
                notice.close(PromptAnswer::Yes);
            }
            RouteSteps::until(
                || Self::is_page_idle(IntroState::Account),
                Self::SHOW_TIME,
                "the account page was not shown",
            )
            .await;
        }
        RouteSteps::wait(TestDriver::SETTLE_TIME).await;
        TestDriver::capture(if returning { "servers" } else { "account" });
        TestDriver::finish(true, None);
    }
    pub fn notice() -> Option<Rc<NeuroNetPrompt>> {
        find_window_by_type::<NeuroNetPrompt>("NN_Prompt")
    }
    pub fn is_page_idle(state: IntroState) -> bool {
        let intro = Intro::get_intro_focus();
        let (page, time): (Rc<dyn Window3D>, f64) = if state == IntroState::Servers {
            let page = Intro::get_page_server_select();
            let time = page.time.get();
            (page, time)
        } else {
            let page = Intro::get_page_account_select();
            let time = page.time.get();
            (page, time)
        };
        let open_page = intro.open_page.borrow().clone();
        intro.state.get() == state
            && intro.previous_state.get() == state
            && same_window(open_page.as_ref(), Some(&page))
            && time >= 2.0
    }
}
