use std::rc::Rc;

pub trait IIndexedVectorListElement {
    fn get_index_in_list(&self, list_slot: i32) -> i32;
    fn set_index_in_list(&self, old_index: i32, new_index: i32);
}

impl<T: ?Sized + IIndexedVectorListElement> IIndexedVectorListElement for Rc<T> {
    fn get_index_in_list(&self, list_slot: i32) -> i32 {
        (**self).get_index_in_list(list_slot)
    }

    fn set_index_in_list(&self, old_index: i32, new_index: i32) {
        (**self).set_index_in_list(old_index, new_index)
    }
}
