use crate::bases::CharacterObject;
use liberty_game::common::CharacterPlacementInfo;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CharacterPlacement {
    pub this: Weak<Self>,
    pub place: Rc<CharacterPlacementInfo>,
    pub character: RefCell<Option<Rc<CharacterObject>>>,
}

impl CharacterPlacement {
    pub fn new(place: Rc<CharacterPlacementInfo>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            place,
            character: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
