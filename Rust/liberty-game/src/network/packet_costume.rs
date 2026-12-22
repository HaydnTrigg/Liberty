use crate::common::Costume;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PacketCostume {
    pub this: Weak<Self>,
    pub head: Cell<u32>,
    pub body: Cell<u32>,
    pub left_hand: Cell<u32>,
    pub right_hand: Cell<u32>,
    pub accessory_count: Cell<u32>,
    pub accessories: RefCell<Vec<u32>>,
}

impl PacketCostume {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            head: Cell::new(0),
            body: Cell::new(0),
            left_hand: Cell::new(0),
            right_hand: Cell::new(0),
            accessory_count: Cell::new(0),
            accessories: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Costume) -> Rc<PacketCostume> {
        self.head.set(other.head);
        self.body.set(other.body);
        self.left_hand.set(other.left_hand);
        self.right_hand.set(other.right_hand);
        self.accessory_count.set(other.accessory_count() as u32);
        let source = other.accessories();
        *self.accessories.borrow_mut() = source[..other.accessory_count() as usize].to_vec();
        self.rc()
    }
    pub fn copy_of(source: Option<&Rc<PacketCostume>>) -> Option<Rc<PacketCostume>> {
        let source = source?;

        let copy = PacketCostume::new();
        copy.body.set(source.body.get());
        copy.head.set(source.head.get());
        copy.right_hand.set(source.right_hand.get());
        copy.left_hand.set(source.left_hand.get());
        copy.accessory_count.set(source.accessory_count.get());
        if copy.accessory_count.get() > 0 {
            let accessories = source.accessories.borrow();
            let mut copied = vec![0u32; copy.accessory_count.get() as usize];
            for accessory_index in 0..copy.accessory_count.get() as usize {
                copied[accessory_index] = accessories[accessory_index];
            }
            *copy.accessories.borrow_mut() = copied;
        }
        Some(copy)
    }
}
