use liberty_game::common::MarketGoodInfo;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct LocationMarketGood {
    pub this: Weak<Self>,
    pub entry: Rc<MarketGoodInfo>,
    pub count: Cell<i32>,
    pub price_scale: Cell<f32>,
    pub buyable: Cell<bool>,
}

impl LocationMarketGood {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            entry: MarketGoodInfo::new(),
            count: Cell::new(0),
            price_scale: Cell::new(0.0),
            buyable: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<LocationMarketGood>) {
        self.entry.copy_from(&other.entry);
        self.count.set(other.count.get());
        self.price_scale.set(other.price_scale.get());
        self.buyable.set(other.buyable.get());
    }
}
