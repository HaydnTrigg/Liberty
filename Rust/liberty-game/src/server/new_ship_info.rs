use crate::common::ClientId;
use crate::common::SubObjectIdsEquipmentIdMaker;
use crate::server::ShipCreateInfo;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct NewShipInfo {
    pub this: Weak<Self>,
    pub info: Rc<ShipCreateInfo>,
    pub equipment_id_maker: Rc<SubObjectIdsEquipmentIdMaker>,
    pub flagged_client: Cell<ClientId>,
}

impl NewShipInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            info: ShipCreateInfo::new(),
            equipment_id_maker: SubObjectIdsEquipmentIdMaker::new(),
            flagged_client: Cell::new(ClientId::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
