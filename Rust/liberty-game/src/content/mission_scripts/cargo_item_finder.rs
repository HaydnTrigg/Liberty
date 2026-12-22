use crate::common::GoodId;
use crate::common::SubObjectIds;
use crate::server::GameApiCargoEnumerator;
use crate::server::GameApiCargoEnumeratorBase;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CargoItemFinder {
    pub this: Weak<Self>,
    pub base: GameApiCargoEnumeratorBase,
    pub good: GoodId,
    pub found: Cell<bool>,
    pub id: Cell<u16>,
}

impl CargoItemFinder {
    pub fn new(good: GoodId) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GameApiCargoEnumeratorBase::new(),
            good,
            found: Cell::new(false),
            id: Cell::new(SubObjectIds::NONE),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl GameApiCargoEnumerator for CargoItemFinder {
    fn game_api_cargo_enumerator_base(&self) -> &GameApiCargoEnumeratorBase {
        &self.base
    }
    fn game_api_cargo_enumerator_rc(&self) -> Rc<dyn GameApiCargoEnumerator> {
        self.rc()
    }
    fn cargo(&self, good: GoodId, id: u16) {
        if good == self.good && !self.found.get() {
            self.id.set(id);
            self.found.set(true);
        }
    }
}
