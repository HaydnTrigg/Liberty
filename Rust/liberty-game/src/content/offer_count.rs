#[derive(Clone, Copy, Default)]
pub struct OfferCount {
    pub min_offers: i32,
    pub max_offers: i32,
}

impl OfferCount {
    pub fn new() -> Self {
        Self {
            min_offers: 0,
            max_offers: 0,
        }
    }
}
