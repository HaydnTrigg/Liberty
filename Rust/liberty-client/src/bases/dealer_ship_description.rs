use glam::{Mat3, Vec3};
use liberty_game::common::ArchetypeShip;
use liberty_game::common::EquipmentItemList;
use std::rc::Rc;
use std::rc::Weak;

pub struct DealerShipDescription {
    pub this: Weak<Self>,
    pub ship: Rc<ArchetypeShip>,
    pub position: Vec3,
    pub orientation: Mat3,
    pub casts_shadow: bool,
    pub floor_height: f32,
    pub equipment: Rc<EquipmentItemList>,
}

impl DealerShipDescription {
    pub fn new(
        ship: Rc<ArchetypeShip>,
        equipment: Rc<EquipmentItemList>,
        position: Vec3,
        orientation: Mat3,
        casts_shadow: bool,
        floor_height: f32,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ship,
            position,
            orientation,
            casts_shadow,
            floor_height,
            equipment,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
