use crate::content::TradeLaneRing;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct TradeLaneRings {
    pub this: Weak<Self>,
    pub base: RefCell<Vec<Rc<TradeLaneRing>>>,
}

impl TradeLaneRings {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<TradeLaneRings> {
        let copy = TradeLaneRings::new();
        Self::copy_rings(&self.base.borrow(), &mut copy.base.borrow_mut());
        copy
    }
    pub fn copy_from(&self, other: &Rc<TradeLaneRings>) {
        let source = other.base.borrow().clone();
        Self::copy_rings(&source, &mut self.base.borrow_mut());
    }
    pub fn copy_rings(source: &[Rc<TradeLaneRing>], destination: &mut Vec<Rc<TradeLaneRing>>) {
        destination.clear();
        for ring in source {
            destination.push(TradeLaneRing::duplicate(ring));
        }
    }
    pub fn equals(&self, other: Option<&Rc<TradeLaneRings>>) -> bool {
        let Some(other) = other else {
            return false;
        };
        let rings = self.base.borrow();
        let other_rings = other.base.borrow();
        !rings.is_empty()
            && !other_rings.is_empty()
            && rings[0].ring.get() == other_rings[0].ring.get()
    }
}

impl PartialEq for TradeLaneRings {
    fn eq(&self, other: &Self) -> bool {
        let rings = self.base.borrow();
        let other_rings = other.base.borrow();
        !rings.is_empty()
            && !other_rings.is_empty()
            && rings[0].ring.get() == other_rings[0].ring.get()
    }
}
