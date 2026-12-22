use liberty_game::common::Csys;
use liberty_rendering::characters::ScriptLinkRef;
use liberty_thorn::ThornIKEvent;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct DeformAim {
    pub this: Weak<Self>,
    pub handle: RefCell<Option<ScriptLinkRef>>,
    pub event: RefCell<Option<Rc<ThornIKEvent>>>,
    pub target: Rc<Csys>,
    pub active: Cell<bool>,
    pub started: Cell<bool>,
}

impl DeformAim {
    pub fn new() -> Rc<Self> {
        let target = Csys::new();
        target.set_identity();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            handle: RefCell::new(None),
            event: RefCell::new(None),
            target,
            active: Cell::new(false),
            started: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
