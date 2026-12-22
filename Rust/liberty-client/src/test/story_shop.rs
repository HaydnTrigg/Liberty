use crate::bases::LocationController;
use crate::bases::LocationMarket;
use crate::common::ResourceStrings;
use crate::flight::WeaponGroups;
use crate::screens::NeuroNetInventoryBase;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::MarketTest;
use crate::test::TestDriver;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeId;
use liberty_game::common::CacheString;
use liberty_game::common::EquipmentItem;
use liberty_game::common::GoodList;
use liberty_game::common::GoodType;
use liberty_game::common::RoomId;
use liberty_game::content::StoryState;
use liberty_platform::FloatConversion;
use liberty_platform::eq_ignore_case;
use std::fmt;
use std::rc::Rc;

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum TradeKind {
    SellMounted,
    BuyMounted,
    SellCommodities,
    BuyCargo,
    SellCargo,
}

pub struct Trade {
    kind: TradeKind,
    room: &'static str,
    archetype: &'static str,
    hardpoint: &'static str,
    count: i32,
}

impl Trade {
    const EQUIPMENT: &str = "Equipment";
    const COMMODITIES: &str = "Trader";
    pub const fn sell_mounted(hardpoint: &'static str) -> Trade {
        Self {
            kind: TradeKind::SellMounted,
            room: Self::EQUIPMENT,
            archetype: "",
            hardpoint,
            count: 1,
        }
    }
    pub const fn buy_mounted(archetype: &'static str, hardpoint: &'static str) -> Trade {
        Self {
            kind: TradeKind::BuyMounted,
            room: Self::EQUIPMENT,
            archetype,
            hardpoint,
            count: 1,
        }
    }
    pub const fn sell_cargo(archetype: &'static str) -> Trade {
        Self {
            kind: TradeKind::SellCargo,
            room: Self::EQUIPMENT,
            archetype,
            hardpoint: "",
            count: i32::MAX,
        }
    }
    pub const fn buy_cargo(archetype: &'static str, count: i32) -> Trade {
        Self {
            kind: TradeKind::BuyCargo,
            room: Self::COMMODITIES,
            archetype,
            hardpoint: "",
            count,
        }
    }
    pub const fn sell_commodities() -> Trade {
        Self {
            kind: TradeKind::SellCommodities,
            room: Self::COMMODITIES,
            archetype: "",
            hardpoint: "",
            count: 1,
        }
    }
}

impl fmt::Display for Trade {
    fn fmt(&self, formatter: &mut fmt::Formatter<'_>) -> fmt::Result {
        let Trade {
            kind,
            room,
            archetype,
            hardpoint,
            count,
        } = self;
        write!(
            formatter,
            "Trade {{ Kind = {kind:?}, Room = {room}, Archetype = {archetype}, Hardpoint = {hardpoint}, Count = {count} }}"
        )
    }
}

pub struct Shop {
    pub base: &'static str,
    pub state: StoryState,
    pub trades: &'static [Trade],
}

type TradeDone = Box<dyn Fn() -> bool>;

#[derive(Default)]
pub struct StoryShop {
    open: bool,
    trade: usize,
    done: Option<TradeDone>,
    issued: u64,
}

impl StoryShop {
    const TRADE_TIME: u64 = 10000;
    pub fn run(&mut self, shop: &'static Shop) -> bool {
        if !self.open {
            self.open = true;
            TestDriver::report(&format!("shopping at {}", shop.base));
        }
        let Some(trade) = shop.trades.get(self.trade) else {
            *self = Self::default();
            TestDriver::report(&format!(
                "shopping at {} done; {} credits",
                shop.base,
                Player::cash()
            ));
            return true;
        };
        let Some(done) = &self.done else {
            let controller = LocationController::instance();
            let room = TestDriver::find_room(trade.room);
            if room != RoomId::none() && room != controller.current_room.get() {
                controller.go_to_location_later(room, 0.0, true);
                return false;
            }
            if room != RoomId::none() && !controller.is_room_loaded(room) {
                return false;
            }
            self.done = Some(Self::issue(trade));
            self.issued = Autopilot::game_now();
            return false;
        };
        if done() {
            self.done = None;
            self.trade += 1;
        } else if Autopilot::game_now().wrapping_sub(self.issued) > Self::TRADE_TIME {
            TestDriver::finish(false, Some(&format!("the trade {trade} did not happen")));
        }
        false
    }
    fn issue(trade: &'static Trade) -> TradeDone {
        let controller = LocationController::instance();
        let market = controller.require_market(controller.current_base.get());
        let archetype = ArchetypeId::from_nickname(Some(trade.archetype));
        match trade.kind {
            TradeKind::SellMounted => Self::sell_mounted(trade, &market),
            TradeKind::BuyMounted => Self::buy_mounted(trade, &market, archetype),
            TradeKind::BuyCargo => Self::buy_cargo(trade, &market, archetype),
            TradeKind::SellCargo => Self::sell_all(trade, &market, move |item| {
                item.get_archetype_id() == archetype && !item.is_equipped()
            }),
            TradeKind::SellCommodities => Self::sell_all(trade, &market, |item| {
                GoodList::find_by_id(GoodList::get_good_id(item.get_archetype_id()))
                    .is_some_and(|info| info.r#type.get() == GoodType::Commodity)
            }),
        }
    }
    fn sell_mounted(trade: &'static Trade, market: &Rc<LocationMarket>) -> TradeDone {
        let hardpoint = trade.hardpoint;
        let item = Self::mounted(hardpoint);
        let good = item
            .as_ref()
            .and_then(|item| market.find_good(GoodList::get_good_id(item.get_archetype_id())));
        let (Some(item), Some(good)) = (item, good) else {
            return Self::failed(trade, "there is nothing to sell there");
        };
        let paid = NeuroNetInventoryBase::used_price(FloatConversion::float_to_int(
            market.get_price(good.entry.good_id.get()) * item.get_status(),
        ));
        WeaponGroups::instance().remove_weapon(Some(&item.get_hardpoint().value()));
        good.count.set(good.count.get() + 1);
        TestDriver::report(&format!(
            "selling the {} on {hardpoint} for {paid} credits",
            Self::good_name(item.get_archetype_id())
        ));
        Player::request_add_cash(paid);
        Player::request_remove_item(item.get_id(), 1);
        Box::new(|| Self::mounted(hardpoint).is_none())
    }
    fn buy_mounted(
        trade: &'static Trade,
        market: &Rc<LocationMarket>,
        archetype: ArchetypeId,
    ) -> TradeDone {
        let hardpoint = trade.hardpoint;
        let good = GoodList::get_good_id(archetype);
        let price = FloatConversion::float_to_int(market.get_price(good));
        let Some(stock) = market
            .find_good(good)
            .filter(|stock| stock.count.get() > 0 && price <= Player::cash())
        else {
            return Self::failed(
                trade,
                &format!(
                    "the base does not sell it or it costs more than {} credits",
                    Player::cash()
                ),
            );
        };
        stock.count.set(stock.count.get() - 1);
        Player::request_mount_item(archetype, &CacheString::from(hardpoint), 1.0);
        WeaponGroups::instance().add_weapon(0, hardpoint);
        Player::request_remove_cash(price);
        TestDriver::report(&format!(
            "buying a {} for {price} credits, mounted on {hardpoint}",
            Self::good_name(archetype)
        ));
        Box::new(move || {
            Self::mounted(hardpoint).is_some_and(|item| item.get_archetype_id() == archetype)
        })
    }
    fn buy_cargo(
        trade: &'static Trade,
        market: &Rc<LocationMarket>,
        archetype: ArchetypeId,
    ) -> TradeDone {
        let count = trade.count;
        let good = GoodList::get_good_id(archetype);
        let price = FloatConversion::float_to_int(market.get_price(good)) * count;
        let Some(stock) = market
            .find_good(good)
            .filter(|stock| stock.count.get() >= count && price <= Player::cash())
        else {
            return Self::failed(
                trade,
                &format!(
                    "the base does not sell {count} or they cost more than {} credits",
                    Player::cash()
                ),
            );
        };
        let held = MarketTest::cargo_count(archetype);
        stock.count.set(stock.count.get() - count);
        Player::request_add_cargo(archetype, count, 1.0);
        Player::request_remove_cash(price);
        TestDriver::report(&format!(
            "buying {count} {} for {price} credits",
            Self::good_name(archetype)
        ));
        Box::new(move || MarketTest::cargo_count(archetype) == held + count)
    }
    fn sell_all(
        trade: &'static Trade,
        market: &Rc<LocationMarket>,
        wanted: impl Fn(&Rc<EquipmentItem>) -> bool + 'static,
    ) -> TradeDone {
        let items = Self::items();
        let mut sold = 0;
        for item in items.iter().filter(|item| wanted(item)) {
            let name = Self::good_name(item.get_archetype_id());
            let Some(good) = market.find_good(GoodList::get_good_id(item.get_archetype_id()))
            else {
                return Self::failed(trade, &format!("the base does not buy {name}"));
            };
            let count = item.count.get();
            let paid = FloatConversion::float_to_int(
                market.get_price(good.entry.good_id.get()) * count as f32,
            );
            good.count.set(good.count.get() + count);
            TestDriver::report(&format!("selling {count} {name} for {paid} credits"));
            Player::request_add_cash(paid);
            Player::request_remove_item(item.get_id(), count);
            sold += 1;
        }
        if sold == 0 {
            return Self::failed(trade, "there is nothing to sell");
        }
        Box::new(move || !Self::items().iter().any(&wanted))
    }
    fn failed(trade: &Trade, why: &str) -> TradeDone {
        TestDriver::finish(
            false,
            Some(&format!("the trade {trade} cannot be made: {why}")),
        );
        Box::new(|| false)
    }
    fn items() -> Vec<Rc<EquipmentItem>> {
        Player::equipment().equip.borrow().clone()
    }
    fn mounted(hardpoint: &str) -> Option<Rc<EquipmentItem>> {
        Self::items().into_iter().find(|item| {
            item.is_equipped() && eq_ignore_case(&item.get_hardpoint().value(), hardpoint)
        })
    }
    fn good_name(archetype: ArchetypeId) -> String {
        Archetype::get_equipment(archetype).map_or_else(
            || format!("0x{:08x}", archetype.value),
            |equipment| ResourceStrings::load_copy(equipment.archetype_root_base().ids_name.get()),
        )
    }
}
