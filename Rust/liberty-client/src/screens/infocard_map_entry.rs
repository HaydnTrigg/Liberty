use liberty_game::common::StringId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct InfocardMapEntry {
    pub this: Weak<Self>,
    pub infocard: Cell<StringId>,
    pub trades_equipment: Cell<i32>,
    pub trades_goods: Cell<i32>,
    pub trades_ships: Cell<i32>,
}

impl InfocardMapEntry {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            infocard: Cell::new(Default::default()),
            trades_equipment: Cell::new(Default::default()),
            trades_goods: Cell::new(Default::default()),
            trades_ships: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
