use crate::content::MissionVendorOffer;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BaseVisit {
    pub this: Weak<Self>,
    pub news: RefCell<Vec<u32>>,
    pub offers: RefCell<Vec<Rc<MissionVendorOffer>>>,
}

impl BaseVisit {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            news: RefCell::new(Default::default()),
            offers: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
