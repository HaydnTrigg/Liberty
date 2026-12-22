use liberty_game::common::ArchetypeId;
use liberty_game::common::BaseId;
use liberty_game::common::GoodId;

#[derive(Clone, Copy, Default)]
pub struct MarketTestPurchase {
    pub base: BaseId,
    pub good: GoodId,
    pub archetype_id: ArchetypeId,
    pub price: i32,
    pub cash_before: i32,
    pub cargo_before: i32,
}
