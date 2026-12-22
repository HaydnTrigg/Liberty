use crate::bases::LocationController;
use crate::bases::NavBar;
use crate::interface::WindowManager;
use crate::screens::NeuroNet;
use crate::test::Autopilot;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::common::HotspotBehavior;
use liberty_game::common::RoomId;
use liberty_platform::VirtualKey;

struct Vendor {
    room: &'static str,
    entry_behavior: HotspotBehavior,
    name: &'static str,
    dealer: bool,
}

pub struct VendorsRoute;

impl VendorsRoute {
    pub const ROUTE: TestRoute = TestRoute::new("vendors", || Box::pin(Self::run(&Self::VENDORS)));
    pub const DEALERS: TestRoute =
        TestRoute::new("dealers", || Box::pin(Self::run(&Self::DEALER_VENDORS)));
    pub const ROOM_TIME: u64 = 15000;
    pub const SETTLE_TIME: u64 = 300;
    pub const WINDOW_TIME: u64 = 8000;
    const VENDORS: [Vendor; 3] = [
        Vendor {
            room: "Bar",
            entry_behavior: HotspotBehavior::MissionVendor,
            name: "NN_MissionVendor",
            dealer: false,
        },
        Vendor {
            room: "Bar",
            entry_behavior: HotspotBehavior::NewsVendor,
            name: "NN_News",
            dealer: false,
        },
        Vendor {
            room: "ShipDealer",
            entry_behavior: HotspotBehavior::StartShipDealer,
            name: "NN_ShipTrader",
            dealer: false,
        },
    ];
    const DEALER_VENDORS: [Vendor; 2] = [
        Vendor {
            room: "Trader",
            entry_behavior: HotspotBehavior::StartDealer,
            name: "NN_Dealer",
            dealer: true,
        },
        Vendor {
            room: "Equipment",
            entry_behavior: HotspotBehavior::StartEquipDealer,
            name: "NN_Dealer",
            dealer: true,
        },
    ];
    async fn run(vendors: &'static [Vendor]) {
        if !TestDriver::load_save() {
            return;
        }
        TestDriver::report("save loaded");
        RouteSteps::when(TestDriver::idle_in_base).await;
        TestDriver::report("in the base");
        let controller = LocationController::instance();
        let mut room = RoomId::none();
        for (index, vendor) in vendors.iter().enumerate() {
            let place = TestDriver::find_room(vendor.room);
            if index == 0 || place != room {
                room = place;
                if room == RoomId::none() {
                    TestDriver::finish(
                        false,
                        Some(&format!("the save's base has no room {}", vendor.room)),
                    );
                    return;
                }
                if controller.current_room.get() != room {
                    controller.go_to_location_later(room, 0.0, true);
                }
                RouteSteps::until(
                    || Self::idle(room),
                    Self::ROOM_TIME,
                    &Self::failure(vendor, "get its room"),
                )
                .await;
                TestDriver::report(&format!("in the {}", vendor.room));
            }
            let mut start = Autopilot::game_now();
            RouteSteps::when(|| {
                if !Self::idle(room) {
                    start = Autopilot::game_now();
                }
                Autopilot::game_now().wrapping_sub(start) > Self::SETTLE_TIME
            })
            .await;
            NavBar::select_entry_of_behavior(vendor.entry_behavior);
            RouteSteps::until(
                || Self::is_open(vendor),
                Self::WINDOW_TIME,
                &Self::failure(vendor, "open"),
            )
            .await;
            TestDriver::report(&format!("{} open in the {}", vendor.name, vendor.room));
            TestDriver::post_key(VirtualKey::Escape);
            RouteSteps::until(
                || Self::is_closed(vendor),
                Self::WINDOW_TIME,
                &Self::failure(vendor, "close"),
            )
            .await;
        }
        TestDriver::finish(true, None);
    }
    fn failure(vendor: &Vendor, what: &str) -> String {
        format!("{} did not {what} in the {}", vendor.name, vendor.room)
    }
    fn is_shown(name: &str) -> bool {
        WindowManager::find(Some(name)).is_some_and(|window| window.window3_d_base().visible.get())
    }
    fn idle(room: RoomId) -> bool {
        let controller = LocationController::instance();
        TestDriver::idle_in_base()
            && controller.current_room.get() == room
            && controller.is_room_loaded(room)
            && WindowManager::find(Some("NavBar")).is_some()
            && !NavBar::is_animating()
            && !NavBar::is_vendor_open()
            && !NeuroNet::is_window_open()
            && WindowManager::find(Some("NN_Dealer")).is_none()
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
