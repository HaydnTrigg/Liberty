use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::content::IReferenceCounted;
use crate::content::bases::IOfferContent;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct BribeOffer {
    pub this: Weak<Self>,
    pub cost: Cell<u32>,
    pub faction: Cell<ReputationGroupId>,
    pub resentful_groups: RefCell<Vec<ReputationGroupId>>,
    pub reputation: Cell<f32>,
    pub text_id: Cell<StringId>,
    pub reference_count: Cell<i32>,
}

impl BribeOffer {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            cost: Cell::new(0),
            faction: Cell::new(ReputationGroupId::default()),
            resentful_groups: RefCell::new(vec![ReputationGroupId::default(); 3]),
            reputation: Cell::new(0.0),
            text_id: Cell::new(StringId::default()),
            reference_count: Cell::new(1),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl IReferenceCounted for BribeOffer {
    fn reference_count(&self) -> i32 {
        self.reference_count.get()
    }
    fn set_reference_count(&self, value: i32) {
        self.reference_count.set(value);
    }
}

impl IOfferContent for BribeOffer {}
