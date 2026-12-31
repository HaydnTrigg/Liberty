use crate::bases::CharacterObject;
use crate::bases::CharacterVendor;
use crate::bases::LocationController;
use crate::bases::NavBar;
use crate::bases::RoomObject;
use crate::bases::ScriptSequenceController;
use crate::bases::SupportObject;
use crate::interface::WindowManager;
use crate::screens::NeuroNet;
use crate::screens::OfferAnswer;
use crate::test::Autopilot;
use crate::test::RoomCheck;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::TestCommand;
use liberty_game::common::HotspotBehavior;
use liberty_game::common::RoomId;
use liberty_platform::VirtualKey;
use liberty_platform::eq_ignore_case;
use std::rc::Rc;

struct Vendor {
    room: &'static str,
    entry_behavior: HotspotBehavior,
    name: &'static str,
    dealer: bool,
    optional: bool,
}

pub struct VendorsRoute;

impl VendorsRoute {
    pub const ROUTE: TestRoute =
        TestRoute::new("vendors", || Box::pin(Self::run(Some("Bar,ShipDealer"))));
    pub const DEALERS: TestRoute =
        TestRoute::new("dealers", || Box::pin(Self::run(Some("Trader,Equipment"))));
    pub const BASE_ROOMS: TestRoute = TestRoute::new("base-rooms", || Box::pin(Self::run(None)));
    pub const WAIT_TIME: u64 = 60000;
    pub const SETTLE_TIME: u64 = 300;
    pub const ANSWER_TIME: u64 = 3000;
    pub const TALK_TIME: u64 = 120000;
    pub const EQUIPMENT_DEALER: usize = 3;
    const VENDORS: [Vendor; 5] = [
        Vendor {
            room: "Bar",
            entry_behavior: HotspotBehavior::MissionVendor,
            name: "NN_MissionVendor",
            dealer: false,
            optional: false,
        },
        Vendor {
            room: "Bar",
            entry_behavior: HotspotBehavior::NewsVendor,
            name: "NN_News",
            dealer: false,
            optional: true,
        },
        Vendor {
            room: "Trader",
            entry_behavior: HotspotBehavior::StartDealer,
            name: "NN_Dealer",
            dealer: true,
            optional: false,
        },
        Vendor {
            room: "Equipment",
            entry_behavior: HotspotBehavior::StartEquipDealer,
            name: "NN_Dealer",
            dealer: true,
            optional: false,
        },
        Vendor {
            room: "ShipDealer",
            entry_behavior: HotspotBehavior::StartShipDealer,
            name: "NN_ShipTrader",
            dealer: false,
            optional: false,
        },
    ];
    async fn run(rooms: Option<&'static str>) {
        let Some(rooms) = rooms
            .map(str::to_string)
            .or_else(|| TestDriver::variable("LIBERTY_TEST_ROOMS"))
        else {
            return RouteSteps::fail("LIBERTY_TEST_ROOMS is not set").await;
        };
        TestDriver::command(TestCommand::Seed(TestDriver::seed()));
        if !TestDriver::load_save() {
            return;
        }
        TestDriver::report("save loaded");
        RouteSteps::when(TestDriver::idle_in_base).await;
        TestDriver::report("in the base");
        let mut talked = Vec::new();
        for place in rooms.split(',') {
            Self::enter(place).await;
            let room = LocationController::instance().required_current_room();
            Self::check(place, &room).await;
            if !talked.contains(&room.room.get()) {
                talked.push(room.room.get());
                for character in Self::talkers(&room) {
                    Self::talk(place, &room, &character).await;
                }
            }
            for vendor in Self::VENDORS
                .iter()
                .filter(|vendor| eq_ignore_case(vendor.room, place))
            {
                Self::open(vendor).await;
                Self::check(place, &room).await;
            }
        }
        TestDriver::finish(true, None);
    }
    fn failure(vendor: &Vendor, what: &str) -> String {
        format!("{} did not {what} in the {}", vendor.name, vendor.room)
    }
    fn is_shown(name: &str) -> bool {
        WindowManager::find(Some(name)).is_some_and(|window| window.window3d_base().visible.get())
    }
    fn is_in(place: &str) -> bool {
        let Some(nav_bar) = NavBar::find_open() else {
            return false;
        };
        let virtual_room = nav_bar.virtual_room.borrow().clone();
        let room = if virtual_room.is_empty() {
            TestDriver::find_room(place)
        } else if eq_ignore_case(&virtual_room, place) {
            LocationController::instance().current_room.get()
        } else {
            RoomId::none()
        };
        room != RoomId::none() && LocationController::instance().current_room.get() == room
    }
    fn idle() -> bool {
        let controller = LocationController::instance();
        TestDriver::idle_in_base()
            && controller.is_room_loaded(controller.current_room.get())
            && controller
                .get_current_room()
                .is_some_and(|room| !room.camera_moving.get())
            && NavBar::find_open().is_some_and(|nav_bar| nav_bar.usable())
            && !NavBar::is_animating()
            && !NavBar::is_vendor_open()
            && !NeuroNet::is_window_open()
            && WindowManager::find(Some("NN_Dealer")).is_none()
    }
    async fn settle(why: &str) {
        let mut start = Autopilot::game_now();
        RouteSteps::until(
            || {
                Self::answer_offers();
                if !Self::idle() {
                    start = Autopilot::game_now();
                }
                Autopilot::game_now().wrapping_sub(start) > Self::SETTLE_TIME
            },
            Self::TALK_TIME,
            why,
        )
        .await;
    }
    fn go(place: &str) -> bool {
        if NavBar::click_entry(|entry| {
            entry.is_room.get()
                && entry
                    .name
                    .borrow()
                    .as_deref()
                    .is_some_and(|name| eq_ignore_case(name, place))
        }) {
            return true;
        }
        let room = TestDriver::find_room(place);
        if room != RoomId::none() {
            LocationController::instance().go_to_location_later(room, 0.0, true);
        }
        room != RoomId::none()
    }
    async fn arrive(place: &str) {
        let controller = LocationController::instance();
        RouteSteps::until_why(
            || Self::is_in(place) && Self::idle(),
            Self::WAIT_TIME,
            || {
                let room = controller
                    .get_room_data(controller.current_room.get())
                    .and_then(|room| room.nickname.borrow().clone());
                let virtual_room =
                    NavBar::find_open().map(|nav_bar| nav_bar.virtual_room.borrow().clone());
                format!("the {place} was not entered (in {room:?}, virtual room {virtual_room:?})")
            },
        )
        .await;
        TestDriver::report(&format!("in the {place}"));
        Self::settle(&format!("the {place} did not settle")).await;
    }
    async fn enter(place: &str) {
        Self::settle(&format!("the base did not settle before the {place}")).await;
        if Self::is_in(place) {
            return;
        }
        if !Self::go(place) {
            let start = LocationController::instance()
                .get_current_base_data()
                .and_then(|base| {
                    LocationController::instance().get_room_data(base.start_location.get())
                })
                .and_then(|room| room.nickname.borrow().clone())
                .unwrap_or_default();
            if !Self::go(&start) {
                return RouteSteps::fail(&format!("the base has no way to the {place}")).await;
            }
            Self::arrive(&start).await;
            if !Self::go(place) {
                return RouteSteps::fail(&format!("the base has no way to the {place}")).await;
            }
        }
        Self::arrive(place).await;
    }
    async fn check(place: &str, room: &Rc<RoomObject>) {
        let base = room.universe_base().get_nickname().unwrap_or_default();
        match RoomCheck::characters(room)
            .and_then(|characters| RoomCheck::objects(room).map(|objects| (characters, objects)))
        {
            Ok((characters, objects)) => TestDriver::report(&format!(
                "{characters} characters and {objects} scene objects in the {place}"
            )),
            Err(why) => RouteSteps::fail(&format!("{base} {place}: {why}")).await,
        }
    }
    fn talkers(room: &RoomObject) -> Vec<Rc<CharacterObject>> {
        let mut characters: Vec<Rc<CharacterObject>> = room
            .characters
            .borrow()
            .iter()
            .flatten()
            .filter(|character| {
                matches!(
                    character.vendor.get(),
                    CharacterVendor::None | CharacterVendor::Bartender
                ) && character
                    .hotspot
                    .borrow()
                    .as_ref()
                    .is_some_and(|hotspot| hotspot.base.enabled.get())
            })
            .cloned()
            .collect();
        characters
            .sort_by_key(|character| (character.place_index.get(), character.properties.get_key()));
        characters
    }
    async fn talk(place: &str, room: &Rc<RoomObject>, character: &Rc<CharacterObject>) {
        let name = RoomCheck::name(&character.properties);
        TestDriver::report(&format!("talking to {name}"));
        character.on_hotspot_click();
        let start = Autopilot::game_now();
        RouteSteps::when(|| {
            !Self::idle() || Autopilot::game_now().wrapping_sub(start) > Self::ANSWER_TIME
        })
        .await;
        if Self::idle() {
            TestDriver::report(&format!("{name} did not answer"));
        }
        Self::settle(&format!("the talk with {name} did not end")).await;
        Self::check(place, room).await;
    }
    fn answer_offers() {
        for sequence in ScriptSequenceController::instance().sequences.values() {
            let dialogs = [
                (
                    sequence.offer_dialog.borrow().clone(),
                    sequence.offer_dialog_answered.get(),
                ),
                (
                    sequence.information_dialog.borrow().clone(),
                    sequence.information_dialog_closed.get(),
                ),
            ];
            for dialog in dialogs
                .into_iter()
                .filter_map(|(dialog, answered)| dialog.filter(|_| !answered))
            {
                let callback = dialog.callback.borrow().clone();
                if let Some(callback) = callback {
                    let accept = dialog.accept_only.get();
                    TestDriver::report(if accept {
                        "accepting the offer"
                    } else {
                        "declining the offer"
                    });
                    callback(if accept {
                        OfferAnswer::Accepted
                    } else {
                        OfferAnswer::Declined
                    });
                }
            }
        }
    }
    pub async fn show_vendor(index: usize) {
        let vendor = &Self::VENDORS[index];
        Self::enter(vendor.room).await;
        if !Self::show(vendor).await {
            RouteSteps::fail::<()>(&Self::failure(vendor, "show")).await;
        }
    }
    pub async fn close_vendor(index: usize) {
        Self::close(&Self::VENDORS[index]).await;
    }
    async fn open(vendor: &Vendor) {
        if Self::show(vendor).await {
            Self::close(vendor).await;
        }
    }
    async fn show(vendor: &Vendor) -> bool {
        if !NavBar::click_entry(|entry| {
            !entry.is_room.get() && entry.behavior.get() == vendor.entry_behavior
        }) {
            if vendor.optional {
                TestDriver::report(&format!("no {} in the {}", vendor.name, vendor.room));
                return false;
            }
            return RouteSteps::fail(&Self::failure(vendor, "show")).await;
        }
        RouteSteps::until(
            || {
                Self::answer_offers();
                Self::is_open(vendor)
            },
            Self::TALK_TIME,
            &Self::failure(vendor, "open"),
        )
        .await;
        TestDriver::report(&format!("{} open in the {}", vendor.name, vendor.room));
        true
    }
    async fn close(vendor: &Vendor) {
        TestDriver::post_key(VirtualKey::Escape);
        RouteSteps::until(
            || Self::is_closed(vendor),
            Self::WAIT_TIME,
            &Self::failure(vendor, "close"),
        )
        .await;
        Self::settle(&Self::failure(vendor, "settle after closing")).await;
    }
    fn is_open(asked: &Vendor) -> bool {
        Self::is_shown(asked.name)
            && !NavBar::is_animating()
            && (!asked.dealer || (NeuroNet::is_window_open() && Self::is_shown("NN_Inventory")))
    }
    fn is_closed(asked: &Vendor) -> bool {
        WindowManager::find(Some(asked.name)).is_none()
            && !NavBar::is_animating()
            && !NeuroNet::is_window_open()
    }
}
