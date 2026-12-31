use crate::bases::LocationController;
use crate::screens::Player;
use crate::test::MultiplayerRelogRoute;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::CacheString;
use liberty_game::common::Commerce;
use liberty_game::common::GoodList;
use liberty_game::common::GoodType;
use liberty_game::common::HardpointFit;
use liberty_game::common::MarketGoodInfo;
use liberty_platform::FloatConversion;

struct Mount {
    archetype_id: ArchetypeId,
    hardpoint: CacheString,
    cash_before: i32,
    price: i32,
}

pub struct MultiplayerEquipmentRoute;

impl MultiplayerEquipmentRoute {
    pub const ROUTE: TestRoute = TestRoute::new("mp-equip", || Box::pin(Self::run()));
    pub const SETTLE_TIME: u64 = 2000;
    fn free_hardpoint(archetype_id: ArchetypeId) -> Option<CacheString> {
        let ship = Archetype::get_ship(Player::ship_archetype())?;
        let equipment = Player::equipment();
        ship.hardpoint_types
            .borrow()
            .iter()
            .filter(|places| HardpointFit::fits_type(archetype_id, places.r#type.get()))
            .find_map(|places| {
                places
                    .hardpoints
                    .borrow()
                    .iter()
                    .find(|name| equipment.find_equipment_item(name).is_none())
                    .cloned()
            })
    }
    fn buy_and_mount() -> Option<Mount> {
        let market = LocationController::instance().get_market(Player::get_base());
        let mut goods = Vec::new();
        if let Some(market) = &market {
            market.find_goods(&mut goods, GoodType::Equipment);
        }
        for entry in goods {
            let good = entry.entry.good_id.get();
            let price = FloatConversion::float_to_int(
                market.as_ref().map_or(0.0, |market| market.get_price(good)),
            );
            let Some(info) = GoodList::find_by_id(good) else {
                continue;
            };
            if !MarketGoodInfo::is_sold_by_base(&entry.entry)
                || info.free_ammo_archetype.get() != ArchetypeId::none()
                || price <= 0
                || price > Player::cash()
                || market
                    .as_ref()
                    .is_some_and(|market| Player::is_below_level(market.get_required_level(good)))
            {
                continue;
            }
            let archetype_id = info.archetype_id.get();
            let Some(hardpoint) = Self::free_hardpoint(archetype_id) else {
                continue;
            };
            let cash_before = Player::cash();
            entry.count.set(entry.count.get() - 1);
            Player::request_buy_good(good, 1, Some(&hardpoint));
            TestDriver::report(&format!(
                "bought a 0x{:08x} for {price} credits, mounted on {}",
                good.value,
                hardpoint.get_string()
            ));
            return Some(Mount {
                archetype_id,
                hardpoint,
                cash_before,
                price,
            });
        }
        TestDriver::finish(
            false,
            Some("the base sells no equipment the player can pay for that fits a free hardpoint"),
        );
        None
    }
    async fn run() {
        RouteSteps::join_server().await;
        RouteSteps::when(TestDriver::idle_in_base).await;
        TestDriver::report("in the base");
        Player::request_rank_level();
        RouteSteps::when(|| Player::rank_level() != u32::MAX).await;
        let settle_start = TestDriver::milliseconds();
        let mut mount = None;
        RouteSteps::when(|| {
            if TestDriver::milliseconds() - settle_start > Self::SETTLE_TIME {
                mount = Self::buy_and_mount();
            }
            mount.is_some()
        })
        .await;
        let mount = mount.expect("Nothing was mounted.");
        let mounted = || Player::equipment().find_equipment_item(&mount.hardpoint);
        MultiplayerRelogRoute::answered(
            || mounted().is_some_and(|item| item.get_archetype_id() == mount.archetype_id && item.is_equipped()) && Player::cash() == mount.cash_before - mount.price,
            || {
                format!(
                    "the mount was not reported: {} holds 0x{:08x}, the cash is {} (before {}, price {})",
                    mount.hardpoint.get_string(),
                    mounted().map_or(ArchetypeId::none(), |item| item.get_archetype_id()).value,
                    Player::cash(),
                    mount.cash_before,
                    mount.price
                )
            },
        )
        .await;
        TestDriver::report("the server reports it mounted");
        let item = mounted().expect("The bought item is not mounted.");
        let market = LocationController::instance().get_market(Player::get_base());
        let shown = Commerce::sell_price(
            market.map_or(0.0, |market| {
                market.get_price(GoodList::get_good_id(mount.archetype_id))
            }),
            mount.archetype_id,
            item.get_status(),
            1,
            Player::bought_this_visit(item.get_id()),
        );
        if shown != mount.price {
            RouteSteps::fail::<()>(&format!(
                "the dealer shows {shown} credits for an item bought this visit for {}",
                mount.price
            ))
            .await;
        }
        let cash_before_sale = Player::cash();
        Player::request_sell_good(item.get_id(), 1);
        MultiplayerRelogRoute::answered(
            || mounted().is_none() && Player::cash() == cash_before_sale + shown,
            || {
                format!(
                    "the sale was not reported at the shown {shown} credits: the cash is {} (before {cash_before_sale})",
                    Player::cash()
                )
            },
        )
        .await;
        TestDriver::report(&format!("sold it back for the shown {shown} credits"));
        TestDriver::finish(true, None);
    }
}
