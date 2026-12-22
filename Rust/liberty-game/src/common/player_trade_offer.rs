use crate::common::ClientId;
use crate::common::EquipmentItemList;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct PlayerTradeOffer {
    pub this: Weak<Self>,
    pub target_player: Cell<ClientId>,
    pub target_offer: RefCell<Option<Rc<PlayerTradeOffer>>>,
    pub equipment: Rc<EquipmentItemList>,
    pub money: Cell<u32>,
    pub accepted: Cell<bool>,
}

impl PlayerTradeOffer {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            target_player: Cell::new(ClientId::default()),
            target_offer: RefCell::new(None),
            equipment: EquipmentItemList::new(),
            money: Cell::new(0),
            accepted: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.equipment.delete();
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn get_equipment(&self) -> Rc<EquipmentItemList> {
        self.equipment.clone()
    }
    pub fn get_money_offered(&self) -> u32 {
        self.money.get()
    }
    pub fn get_target_player_id(&self) -> ClientId {
        self.target_player.get()
    }
    pub fn set_target_player_id(&self, id: ClientId) {
        self.target_player.set(id);
    }
    pub fn set_money_offered(&self, amount: u32) {
        self.money.set(amount);
    }
}
