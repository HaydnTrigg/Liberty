use crate::LoginManager;
use crate::interface::CharacterPageButton;
use crate::interface::Intro;
use crate::interface::PilotPageButton;
use crate::interface::RichTextEditWindow;
use crate::interface::UICycle;
use crate::interface::UIRichTextWindow;
use crate::interface::UIShipViewControl;
use crate::interface::UITextMessageButton;
use crate::interface::Window3D;
use crate::interface::WindowCast;
use crate::test::Autopilot;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;

pub struct MultiplayerNewCharacterRoute;

impl MultiplayerNewCharacterRoute {
    pub const ROUTE: TestRoute = TestRoute::new("mp-newchar", || Box::pin(Self::run()));
    pub const SHIP_PAGE_PATH: &str = "Interface\\intro\\PAGE_ShipCreate.page";
    pub const SHIP_PAGE_TIME: u64 = 250;
    pub const NEW_CHARACTER_NAME: &str = "TestPilotNEWCHAR";
    async fn run() {
        RouteSteps::when(TestDriver::find_server).await;
        if !TestDriver::login_server().await {
            return;
        }
        Intro::show_characters();
        RouteSteps::when(Intro::is_character_select_idle).await;
        TestDriver::report("character list shown");
        let Some(page) = Intro::open_page(Self::SHIP_PAGE_PATH) else {
            TestDriver::finish(false, Some("the ship creation page did not load"));
            return;
        };
        let made = page
            .find("Ship")
            .is_some_and(|window| UIShipViewControl::cast_window(&window).is_some())
            && page
                .find("CyclePackage")
                .is_some_and(|window| UICycle::cast_window(&window).is_some())
            && page
                .find("PackageDesc")
                .is_some_and(|window| UIRichTextWindow::cast_window(&window).is_some())
            && page
                .find("OK")
                .is_some_and(|window| UITextMessageButton::cast_window(&window).is_some());
        if !made {
            TestDriver::finish(
                false,
                Some("the ship creation page's windows were not made"),
            );
            return;
        }
        TestDriver::report("ship creation page shown");
        let opened = Autopilot::game_now();
        RouteSteps::when(|| Autopilot::game_now().wrapping_sub(opened) >= Self::SHIP_PAGE_TIME)
            .await;
        Intro::close_page();
        RouteSteps::when(Intro::is_character_select_idle).await;
        Intro::click_character_select(CharacterPageButton::New);
        RouteSteps::when(|| Intro::get_pilot_select().is_some()).await;
        let controls = Intro::get_pilot_select()
            .expect("The new character's page is not shown.")
            .controls();
        if !controls.character_name.window3d_base().visible.get()
            || controls.select_ship.window3d_base().active.get()
        {
            TestDriver::finish(
                false,
                Some("the new character's page is not waiting for a name"),
            );
            return;
        }
        TestDriver::report("new character page shown");
        controls.character_name.reset_text(Self::NEW_CHARACTER_NAME);
        RouteSteps::when(|| {
            Intro::get_pilot_select()
                .is_some_and(|page| page.controls().select_ship.window3d_base().active.get())
        })
        .await;
        TestDriver::report("named");
        Intro::click_pilot_select(PilotPageButton::Back);
        RouteSteps::when(Intro::is_character_select_idle).await;
        if LoginManager::instance()
            .find_character_name(Some(Self::NEW_CHARACTER_NAME))
            .is_some()
        {
            TestDriver::finish(false, Some("Back made a character"));
            return;
        }
        TestDriver::finish(true, None);
    }
}
