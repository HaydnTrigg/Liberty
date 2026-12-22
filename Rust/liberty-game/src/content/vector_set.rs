use crate::content::VectorSet;
use crate::content::VectorSetItem;
use std::rc::Rc;

pub struct VectorSets;

impl VectorSets {
    pub fn intersection<T: VectorSetItem>(
        first: &Rc<VectorSet<T>>,
        second: &Rc<VectorSet<T>>,
    ) -> Rc<VectorSet<T>> {
        let result = VectorSet::new();
        let values = first.base.borrow().clone();
        for value in &values {
            if second.contains(value) {
                result.add_unique(value);
            }
        }
        result
    }
}
