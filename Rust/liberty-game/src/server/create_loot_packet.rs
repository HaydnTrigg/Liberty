use crate::common::ObjectId;
use crate::server::CreateLootItem;
use crate::server::space::LootKind;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CreateLootPacket {
    pub this: Weak<Self>,
    pub owner_id: Cell<ObjectId>,
    pub kind: Cell<LootKind>,
    pub items: RefCell<Vec<Rc<CreateLootItem>>>,
    pub count: Cell<u8>,
}

impl CreateLootPacket {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            owner_id: Cell::new(Default::default()),
            kind: Cell::new(Default::default()),
            items: RefCell::new(Default::default()),
            count: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
