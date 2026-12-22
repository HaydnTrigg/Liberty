use crate::bases::LocationController;
use crate::bases::LocationMarketGood;
use crate::flight::SpaceRandom;
use liberty_game::common::BaseData;
use liberty_game::common::GoodId;
use liberty_game::common::GoodList;
use liberty_game::common::GoodType;
use liberty_game::common::MarketGoodInfo;
use liberty_game::common::TransactionType;
use liberty_platform::FloatConversion;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LocationMarket {
    pub this: Weak<Self>,
    pub goods: RefCell<BTreeMap<GoodId, Rc<LocationMarketGood>>>,
}

impl LocationMarket {
    pub const MAX_PRICE: f32 = 9999999.0;
    pub const UNLIMITED_COUNT: i32 = 2130706432;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            goods: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn find_good(&self, good: GoodId) -> Option<Rc<LocationMarketGood>> {
        self.goods.borrow().get(&good).cloned()
    }
    pub fn init(&self, variance: f32, base: Option<&Rc<BaseData>>) {
        let definitions = GoodList::get().goods.borrow().clone();
        for definition in definitions {
            let good = LocationMarketGood::new();
            if let Some(entry) = Self::get_market_good(base, definition.good_id.get()) {
                good.entry.copy_from(&entry);
            } else {
                good.entry.good_id.set(definition.good_id.get());
                good.entry.price.set(definition.price.get());
                good.entry.minimum.set(0);
                good.entry.stock.set(0);
                good.entry.transaction.set(TransactionType::BuysAndSells);
            }
            good.count.set(0);
            if good.entry.minimum.get() != 0 && good.entry.stock.get() > 0 {
                good.count.set(Self::UNLIMITED_COUNT);
            }
            good.price_scale
                .set(SpaceRandom::range(1.0 - variance, 1.0 + variance));
            if let Some(existing) = self.find_good(definition.good_id.get()) {
                existing.copy_from(&good);
            } else {
                self.goods
                    .borrow_mut()
                    .insert(definition.good_id.get(), good);
            }
        }
    }
    pub fn find_goods(&self, list: &mut Vec<Rc<LocationMarketGood>>, category: GoodType) -> i32 {
        let mut count = 0;
        for good in self.goods.borrow().values() {
            if good.count.get() > 0 && Self::is_category(good.entry.good_id.get(), category) {
                list.push(good.clone());
                count += 1;
            }
        }
        count
    }
    pub fn get_price(&self, good: GoodId) -> f32 {
        let Some(entry) = self.find_good(good) else {
            return 0.0;
        };
        let mut price =
            FloatConversion::float_to_int(entry.entry.price.get() * entry.price_scale.get()) as f32;
        if price > Self::MAX_PRICE {
            price = Self::MAX_PRICE;
        }
        if price < 0.0 {
            price = 1.0;
        }
        price
    }
    pub fn get_transaction_type(&self, good: GoodId) -> Option<TransactionType> {
        self.find_good(good)
            .map(|entry| entry.entry.transaction.get())
    }
    pub fn get_required_level(&self, good: GoodId) -> f32 {
        self.find_good(good)
            .map_or(0.0, |entry| entry.entry.required_level.get())
    }
    pub fn get_required_reputation(&self, good: GoodId) -> f32 {
        self.find_good(good)
            .map_or(-1.0, |entry| entry.entry.required_reputation.get())
    }
    pub fn get_market_good(
        base: Option<&Rc<BaseData>>,
        good: GoodId,
    ) -> Option<Rc<MarketGoodInfo>> {
        let base_data = base
            .cloned()
            .unwrap_or_else(|| LocationController::instance().required_current_base_data());
        base_data.market.borrow().get(&good).cloned()
    }
    pub fn is_category(good: GoodId, category: GoodType) -> bool {
        GoodList::find_by_id(good).is_some_and(|definition| definition.r#type.get() == category)
    }
}
