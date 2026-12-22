use liberty_game::common::ObjectId;

#[derive(Clone, Copy, Default)]
pub struct CommodityBase {
    pub space_object_id: ObjectId,
    pub price: i32,
    pub stocked: bool,
}
