use liberty_game::common::Csys;
use liberty_game::common::PetalCategory;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct PropDescription {
    pub this: Weak<Self>,
    pub archetype: RefCell<Option<String>>,
    pub name: RefCell<Option<String>>,
    pub category: Cell<PetalCategory>,
    pub csys: Rc<Csys>,
    pub loadout: RefCell<String>,
}

impl PropDescription {
    pub fn new() -> Rc<Self> {
        let csys = Csys::new();
        csys.set_identity();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            archetype: RefCell::new(Some(String::new())),
            name: RefCell::new(Some(String::new())),
            category: Cell::new(PetalCategory::None),
            csys,
            loadout: RefCell::new(String::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_archetype(&self) -> String {
        self.archetype
            .borrow()
            .clone()
            .expect("The prop has no template name.")
    }
    pub fn loadout(&self) -> String {
        self.loadout.borrow().clone()
    }
    pub fn set_loadout(&self, value: String) {
        *self.loadout.borrow_mut() = value;
    }
}
