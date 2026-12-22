use std::any::Any;

pub trait IReferenceCounted: Any {
    fn reference_count(&self) -> i32;
    fn set_reference_count(&self, value: i32);
    fn delete(&self) {}
    fn add_reference(&self) {
        self.set_reference_count(self.reference_count().wrapping_add(1));
    }
    fn release(&self) {
        let count = self.reference_count().wrapping_sub(1);
        self.set_reference_count(count);
        if count == 0 {
            self.delete();
        }
    }
}
