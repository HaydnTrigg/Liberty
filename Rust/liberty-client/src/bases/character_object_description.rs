use liberty_game::common::CharacterPlacementInfo;
use liberty_game::common::CharacterProperties;
use liberty_game::common::Csys;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CharacterObjectDescription {
    pub this: Weak<Self>,
    pub properties: Rc<CharacterProperties>,
    pub place: RefCell<Option<Rc<CharacterPlacementInfo>>>,
    pub index: Cell<i32>,
    pub unplaced: Cell<bool>,
    pub csys: Rc<Csys>,
}

impl CharacterObjectDescription {
    pub fn new() -> Rc<Self> {
        let csys = Csys::new();
        csys.set_identity();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            properties: CharacterProperties::new(),
            place: RefCell::new(None),
            index: Cell::new(-1),
            unplaced: Cell::new(false),
            csys,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
