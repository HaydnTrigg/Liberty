use super::{MinList, MinListElement};

#[derive(Clone, Copy, Debug)]
pub struct MinListEnumerator {
    next_index: u32,
}

impl MinListEnumerator {
    pub fn new<T>(min_list: &MinList<T>) -> MinListEnumerator {
        MinListEnumerator {
            next_index: min_list.first_element as u32,
        }
    }

    pub fn get_next_element<T: Clone>(&mut self, min_list: &MinList<T>) -> Option<T> {
        let element;
        if self.next_index != MinList::UNUSED as u32 {
            let entry = &min_list.elements[self.next_index as usize];
            element = entry.element.clone();
            self.next_index = entry.next as u32;
        } else {
            element = None;
        }
        element
    }

    pub fn has_next_element(&self) -> bool {
        self.next_index != MinList::UNUSED as u32
    }

    pub fn get_next_element_header<'a, T>(
        &mut self,
        min_list: &'a mut MinList<T>,
    ) -> &'a mut MinListElement<T> {
        let entry = &mut min_list.elements[self.next_index as usize];
        self.next_index = entry.next as u32;
        entry
    }
}
