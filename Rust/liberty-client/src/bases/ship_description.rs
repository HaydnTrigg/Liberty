use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ArchetypeShip;
use liberty_game::common::EquipmentItemList;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ShipDescription {
    pub this: Weak<Self>,
    pub ship: Rc<ArchetypeShip>,
    pub position: Vector,
    pub orientation: Matrix3,
    pub launch_script: RefCell<Option<String>>,
    pub casts_shadow: bool,
    pub floor_height: f32,
    pub equipment: Rc<EquipmentItemList>,
}

impl ShipDescription {
    pub fn new(
        ship: Rc<ArchetypeShip>,
        equipment: Rc<EquipmentItemList>,
        position: Vector,
        orientation: Matrix3,
        casts_shadow: bool,
        floor_height: f32,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ship,
            position,
            orientation,
            launch_script: RefCell::new(None),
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
