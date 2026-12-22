use super::IdentityKey;

pub trait ListExtensions<T> {
    fn remove_last(&mut self, element: &T)
    where
        T: IdentityKey;

    fn swap_elements(&mut self, first_index: i32, second_index: i32);
}

impl<T> ListExtensions<T> for Vec<T> {
    fn remove_last(&mut self, element: &T)
    where
        T: IdentityKey,
    {
        let index = self
            .iter()
            .rposition(|candidate| candidate.is_same(element))
            .expect("Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'index')");
        self.remove(index);
    }

    fn swap_elements(&mut self, first_index: i32, second_index: i32) {
        self.swap(first_index as usize, second_index as usize);
    }
}
