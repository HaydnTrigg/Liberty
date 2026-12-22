use crate::common::GoodId;
use crate::common::TransactionType;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MarketGoodInfo {
    pub this: Weak<Self>,
    pub good_id: Cell<GoodId>,
    pub price: Cell<f32>,
    pub minimum: Cell<i32>,
    pub stock: Cell<i32>,
    pub transaction: Cell<TransactionType>,
    pub required_level: Cell<f32>,
    pub required_reputation: Cell<f32>,
}

impl MarketGoodInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            price: Cell::new(1.0),
            required_reputation: Cell::new(-1.0),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<MarketGoodInfo>) {
        self.good_id.set(other.good_id.get());
        self.price.set(other.price.get());
        self.minimum.set(other.minimum.get());
        self.stock.set(other.stock.get());
        self.transaction.set(other.transaction.get());
        self.required_level.set(other.required_level.get());
        self.required_reputation
            .set(other.required_reputation.get());
    }
    pub fn is_sold_by_base(good: &Rc<MarketGoodInfo>) -> bool {
        good.transaction.get() == TransactionType::BuysAndSells
            || good.transaction.get() == TransactionType::SellsOnly
    }
    pub fn is_bought_by_base(good: &Rc<MarketGoodInfo>) -> bool {
        good.transaction.get() == TransactionType::BuysAndSells
            || good.transaction.get() == TransactionType::BuysOnly
    }
}
