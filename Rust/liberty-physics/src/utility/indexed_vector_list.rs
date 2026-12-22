use super::{IIndexedVectorListElement, IdentityKey};

pub struct IndexedVectorList<T> {
    elements: Vec<T>,
}

impl<T: Clone + IIndexedVectorListElement + IdentityKey> IndexedVectorList<T> {
    pub fn new(capacity: i32) -> IndexedVectorList<T> {
        IndexedVectorList {
            elements: Vec::with_capacity(capacity as usize),
        }
    }

    pub fn count(&self) -> i32 {
        self.elements.len() as i32
    }

    pub fn get(&self, index: i32) -> T {
        self.elements[index as usize].clone()
    }

    pub fn clear(&mut self) {
        self.elements.clear();
    }

    pub fn index_of(&self, element: &T) -> i32 {
        let first_list_index = element.get_index_in_list(0);
        if first_list_index >= 0
            && first_list_index < self.count()
            && self.elements[first_list_index as usize].is_same(element)
        {
            return first_list_index;
        }
        element.get_index_in_list(1)
    }

    pub fn add(&mut self, element: T) {
        element.set_index_in_list(-1, self.count());
        self.elements.push(element);
    }

    pub fn swap_elements(&mut self, first_index: i32, second_index: i32) {
        let first = self.elements[first_index as usize].clone();
        let second = self.elements[second_index as usize].clone();
        self.elements[first_index as usize] = second.clone();
        self.elements[second_index as usize] = first.clone();
        first.set_index_in_list(first_index, second_index);
        second.set_index_in_list(second_index, first_index);
    }

    pub fn remove_and_allow_resort(&mut self, element: &T) {
        let index = self.index_of(element);
        let last_index = self.count() - 1;
        if last_index > index {
            let last = self.elements[last_index as usize].clone();
            self.elements[index as usize] = last.clone();
            last.set_index_in_list(last_index, index);
        }
        self.elements.remove(last_index as usize);
        element.set_index_in_list(index, -1);
    }
}

impl<T: Clone + IIndexedVectorListElement + IdentityKey> Default for IndexedVectorList<T> {
    fn default() -> IndexedVectorList<T> {
        IndexedVectorList::new(0)
    }
}
