use crate::ClientMain;
use crate::bases::LocationController;
use crate::screens::InventoryItems;
use crate::screens::Player;
use crate::test::MultiplayerRelogRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::CacheString;
use liberty_game::common::Commerce;
use liberty_game::common::EquipmentItem;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::GoodId;
use liberty_game::common::GoodInfo;
use liberty_game::common::GoodList;
use liberty_game::common::GoodType;
use liberty_game::common::HardpointFit;
use liberty_game::common::SubObjectIds;
use liberty_game::server::RepairRequest;
use liberty_platform::FloatConversion;
use std::rc::Rc;

#[derive(PartialEq)]
struct Outfit {
    cash: i32,
    ship: ArchetypeId,
    hull: f32,
    items: Vec<(u16, ArchetypeId, String, i32, f32, bool)>,
}

impl Outfit {
    fn describe(&self) -> String {
        let items: Vec<String> = self
            .items
            .iter()
            .map(|(id, archetype, hardpoint, count, status, equipped)| {
                format!("{id}:{archetype}@{hardpoint}x{count}:{status}:{equipped}")
            })
            .collect();
        format!(
            "cash {} ship {} hull {} items [{}]",
            self.cash,
            self.ship,
            self.hull,
            items.join(", ")
        )
    }
    fn now() -> Self {
        Self {
            cash: Player::cash(),
            ship: Player::ship_archetype(),
            hull: Player::hull_status(),
            items: Player::equipment()
                .equip
                .borrow()
                .iter()
                .map(|item| {
                    (
                        item.get_id(),
                        item.get_archetype_id(),
                        item.get_hardpoint().value(),
                        item.get_count(),
                        item.get_status(),
                        item.is_equipped(),
                    )
                })
                .collect(),
        }
    }
}

type Forgery = (&'static str, Box<dyn Fn()>);

pub struct MultiplayerForgeryRoute;

impl MultiplayerForgeryRoute {
    pub const ROUTE: TestRoute = TestRoute::new("mp-forge", || Box::pin(Self::run()));
    const SETTLE_TIME: u64 = 2000;
    const MISSING_SLOT: u16 = 0xFFFF;
    fn goods(wanted: impl Fn(&Rc<GoodInfo>, i32) -> bool) -> Option<Rc<GoodInfo>> {
        let market = LocationController::instance().get_market(Player::get_base())?;
        GoodList::get()
            .goods
            .borrow()
            .iter()
            .find(|good| {
                let stocked = market
                    .find_good(good.good_id.get())
                    .map_or(0, |entry| entry.count.get());
                wanted(good, stocked)
            })
            .cloned()
    }
    fn price(good: GoodId) -> i32 {
        LocationController::instance()
            .get_market(Player::get_base())
            .map_or(0, |market| {
                FloatConversion::float_to_int(market.get_price(good))
            })
    }
    fn traded(good: &GoodInfo) -> bool {
        matches!(good.r#type.get(), GoodType::Commodity | GoodType::Equipment)
            && Archetype::get_equipment(good.archetype_id.get()).is_some()
    }
    fn ship_cost(package: &GoodInfo) -> Option<i32> {
        let hull = GoodList::find_by_id(package.hull_good_id.get())?;
        let addons: i32 = package
            .loadout
            .equip
            .borrow()
            .iter()
            .map(|addon| {
                addon.get_count() * Self::price(GoodList::get_good_id(addon.get_archetype_id()))
            })
            .sum();
        Some(
            Self::price(hull.good_id.get())
                - InventoryItems::get_ship_value(Player::ship_archetype())
                - InventoryItems::get_items_value(&Player::equipment(), 0, None)
                + addons,
        )
    }
    async fn buy_ship() {
        let feeling = Commerce::base_feeling(Player::reputation(), Player::get_base());
        let market = LocationController::instance().get_market(Player::get_base());
        let Some(package) = Self::goods(|good, stocked| {
            good.r#type.get() == GoodType::Ship
                && stocked > 0
                && market.as_ref().is_some_and(|market| {
                    market.get_required_reputation(good.good_id.get()) <= feeling
                })
                && GoodList::find_by_id(good.hull_good_id.get())
                    .is_some_and(|hull| hull.ship_archetype_id.get() != Player::ship_archetype())
                && Self::ship_cost(good).is_some_and(|cost| cost <= Player::cash())
        }) else {
            TestDriver::report("the base sells no other ship the player can pay for");
            return;
        };
        let cost = Self::ship_cost(&package).unwrap_or_default();
        let cash = Player::cash();
        let ship = GoodList::require(package.hull_good_id.get())
            .ship_archetype_id
            .get();
        let loadout = EquipmentItemList::duplicate(&package.loadout);
        ClientMain::server().buy_ship(package.good_id.get(), &loadout, Player::client_id());
        MultiplayerRelogRoute::answered(
            || Player::ship_archetype() == ship && Player::cash() == cash - cost,
            || {
                format!(
                    "buying the ship {ship} for {cost} credits was not reported: the ship is {}, the cash {} (before {cash})",
                    Player::ship_archetype(),
                    Player::cash()
                )
            },
        )
        .await;
        TestDriver::report(&format!("bought the ship {ship} for {cost} credits"));
    }
    fn forgeries() -> Vec<Forgery> {
        let mut forgeries: Vec<Forgery> = vec![
            (
                "selling an item the player does not have",
                Box::new(|| Player::request_sell_good(Self::MISSING_SLOT, 1)),
            ),
            (
                "repairing a ship that is not damaged",
                Box::new(|| {
                    let request = RepairRequest {
                        hull: true,
                        groups: vec![Self::MISSING_SLOT],
                        equipment: vec![Self::MISSING_SLOT],
                    };
                    ClientMain::server().repair(&request, Player::client_id());
                }),
            ),
        ];
        if let Some(item) = Player::equipment()
            .equip
            .borrow()
            .iter()
            .find(|item| GoodList::find_by_archetype(item.get_archetype_id()).is_some())
            .cloned()
        {
            let (id, count) = (item.get_id(), item.get_count());
            forgeries.push((
                "selling more of an item than the player has",
                Box::new(move || Player::request_sell_good(id, count + 1000)),
            ));
        }
        if let Some(good) = Self::goods(|good, stocked| Self::traded(good) && stocked <= 0) {
            let good = good.good_id.get();
            forgeries.push((
                "buying a good the base does not sell",
                Box::new(move || Player::request_buy_good(good, 1, None)),
            ));
        }
        if let Some(good) = Self::goods(|good, stocked| {
            Self::traded(good) && stocked > 0 && Self::price(good.good_id.get()) > Player::cash()
        }) {
            let good = good.good_id.get();
            forgeries.push((
                "buying a good the player cannot pay for",
                Box::new(move || Player::request_buy_good(good, 1, None)),
            ));
        }
        if let Some(good) = Self::goods(|good, stocked| {
            good.r#type.get() == GoodType::Equipment
                && stocked > 0
                && Self::price(good.good_id.get()) <= Player::cash()
        }) {
            let good = good.good_id.get();
            forgeries.push((
                "mounting bought equipment on a hardpoint the ship does not have",
                Box::new(move || {
                    Player::request_buy_good(good, 1, Some(&CacheString::from("HpNoSuchHardpoint")))
                }),
            ));
        }
        let ship = Archetype::get_ship(Player::ship_archetype());
        let hardpoint = ship.as_ref().and_then(|ship| {
            ship.hardpoint_types
                .borrow()
                .iter()
                .find_map(|places| places.hardpoints.borrow().first().map(CacheString::value))
        });
        let unfit = |item: &Rc<EquipmentItem>| {
            item.is_internal()
                && ship
                    .as_ref()
                    .zip(hardpoint.as_ref())
                    .is_some_and(|(ship, hardpoint)| {
                        !HardpointFit::fits_hardpoint(ship, item.get_archetype_id(), hardpoint)
                    })
        };
        let item = Player::equipment()
            .equip
            .borrow()
            .iter()
            .find(|item| unfit(item))
            .cloned();
        if let (Some(item), Some(hardpoint)) = (item, hardpoint) {
            let id = item.get_id();
            let hardpoint = CacheString::from(hardpoint.as_str());
            forgeries.push((
                "mounting cargo on a hardpoint it does not fit",
                Box::new(move || Player::request_mount_item(id, &hardpoint)),
            ));
        }
        if let Some(package) = Self::goods(|good, stocked| {
            good.r#type.get() == GoodType::Ship
                && stocked > 0
                && !good.loadout.equip.borrow().is_empty()
        }) {
            let package_id = package.good_id.get();
            forgeries.push((
                "taking more of a ship package's equipment than it has",
                Box::new(move || {
                    let loadout = EquipmentItemList::new();
                    for addon in package.loadout.equip.borrow().iter() {
                        let item = EquipmentItem::duplicate(addon);
                        item.id.set(SubObjectIds::NONE);
                        item.make_internal();
                        item.set_count(item.get_count() + 100);
                        loadout.equip.borrow_mut().push(item);
                    }
                    ClientMain::server().buy_ship(package_id, &loadout, Player::client_id());
                }),
            ));
        }
        forgeries
    }
    async fn rejected(name: &str, forge: &dyn Fn()) {
        let before = Outfit::now();
        let version = Player::equipment_version();
        forge();
        MultiplayerRelogRoute::answered(
            || Player::equipment_version() != version,
            || format!("the server did not answer {name}"),
        )
        .await;
        let after = Outfit::now();
        if after != before {
            RouteSteps::fail::<()>(&format!(
                "{name} changed the player: {} became {}",
                before.describe(),
                after.describe()
            ))
            .await;
        }
        TestDriver::report(&format!("the server rejected {name}"));
    }
    async fn run() {
        RouteSteps::join_server().await;
        RouteSteps::when(TestDriver::idle_in_base).await;
        RouteSteps::wait(Self::SETTLE_TIME).await;
        let forgeries = Self::forgeries();
        if forgeries.len() < 8 {
            RouteSteps::fail::<()>(&format!(
                "only {} forged requests could be made here",
                forgeries.len()
            ))
            .await;
        }
        for (name, forge) in &forgeries {
            Self::rejected(name, forge.as_ref()).await;
        }
        Self::buy_ship().await;
        let Some(good) =
            Self::goods(|good, stocked| good.r#type.get() == GoodType::Commodity && stocked > 0)
        else {
            return RouteSteps::fail("the base sells no commodity").await;
        };
        TestDriver::launch();
        RouteSteps::when(TestDriver::in_control_in_space).await;
        let good = good.good_id.get();
        Self::rejected("buying while in space", &move || {
            Player::request_buy_good(good, 1, None)
        })
        .await;
        TestDriver::finish(true, None);
    }
}
