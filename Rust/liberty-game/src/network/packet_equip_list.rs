use crate::network::PacketEquipItem;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PacketEquipList {
    pub this: Weak<Self>,
    items: RefCell<Vec<Rc<PacketEquipItem>>>,
}

impl PacketEquipList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            items: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_items(&self) -> Vec<Rc<PacketEquipItem>> {
        self.items.borrow().clone()
    }
    pub fn append_copies(&self, other: &Rc<PacketEquipList>) {
        let sources = other.items.borrow().clone();
        for source in sources {
            let item = PacketEquipItem::new();
            *item.hardpoint.borrow_mut() = source.hardpoint.borrow().clone();
            item.archetype_id.set(source.archetype_id.get());
            item.status.set(source.status.get());
            item.count.set(source.count.get());
            item.sub_object_id.set(source.sub_object_id.get());
            item.equipped.set(source.equipped.get());
            item.temporary.set(source.temporary.get());
            self.items.borrow_mut().push(item);
        }
    }
    pub fn add(&self, item: &Rc<PacketEquipItem>) {
        self.items.borrow_mut().push(item.clone());
    }
}
