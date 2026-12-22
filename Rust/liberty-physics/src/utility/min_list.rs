use super::MinListElement;

pub struct MinList<T> {
    pub capacity: u16,
    pub first_free: u16,
    pub elements: Vec<MinListElement<T>>,

    pub min_value: f32,
    pub first_skip: u16,
    pub first_element: u16,
    pub element_count: u16,
}

impl MinList<()> {
    pub const MAX_VALUE: f32 = 1e10;
    pub const UNUSED: i32 = (1 << 16) - 1;
    pub const NO_SKIP: i32 = (1 << 16) - 2;
}

const UNUSED: u16 = MinList::UNUSED as u16;
const NO_SKIP: u16 = MinList::NO_SKIP as u16;

impl<T: Clone> MinList<T> {
    pub fn find_min_element(&self) -> T {
        self.elements[self.first_element as usize]
            .element
            .clone()
            .expect("Object reference not set to an instance of an object.")
    }

    pub fn has_elements(&self) -> bool {
        self.element_count > 0
    }

    pub fn find_min_value(&self) -> f32 {
        self.min_value
    }

    pub fn new(initial_size: i32) -> MinList<T> {
        let capacity = initial_size as u16;
        let mut elements: Vec<MinListElement<T>> =
            (0..capacity).map(|_| MinListElement::default()).collect();
        let mut index: u32 = 0;
        let first_free = index as u16;
        while index < capacity as u32 {
            elements[index as usize].next = (index + 1) as u16;
            index += 1;
        }

        elements[capacity as usize - 1].next = UNUSED;

        MinList {
            capacity,
            first_free,
            elements,
            min_value: MinList::MAX_VALUE,
            first_skip: UNUSED,
            first_element: UNUSED,
            element_count: 0,
        }
    }

    pub fn add(&mut self, element: T, value: f32) -> u32 {
        let new_index: u32;
        self.element_count = self.element_count.wrapping_add(1);
        let slot: usize;

        if self.first_free != UNUSED {
            new_index = self.first_free as u32;
            slot = self.first_free as usize;
            self.first_free = self.elements[slot].next;
        } else {
            let mut index: u32;
            let mut new_elements: Vec<MinListElement<T>> = (0..2 * (self.capacity as usize + 1))
                .map(|_| MinListElement::default())
                .collect();

            index = 0;
            while index < self.capacity as u32 {
                new_elements[index as usize] = self.elements[index as usize].clone();
                index += 1;
            }

            self.capacity = (self.capacity as i32 * 2 + 1) as u16;

            self.elements = new_elements;
            new_index = index;
            slot = index as usize;
            index += 1;
            self.first_free = index as u16;

            while index < self.capacity as u32 {
                self.elements[index as usize].next = (index + 1) as u16;
                index += 1;
            }

            self.elements[self.capacity as usize - 1].next = UNUSED;
        }

        self.elements[slot].element = Some(element);
        self.elements[slot].value = value;

        self.elements[slot].skip_next = NO_SKIP;

        if value <= self.min_value {
            self.min_value = value;
            self.elements[slot].next = self.first_element;
            if self.first_element != UNUSED {
                self.elements[self.first_element as usize].previous = new_index as u16;
            }
            self.first_element = new_index as u16;

            self.elements[slot].previous = UNUSED;

            return new_index;
        }

        let mut insert_after = self.first_element as i32;

        let mut skip_index = self.first_skip as i32;
        let mut max_comparisons = 3;
        while skip_index != MinList::UNUSED {
            let skip_element = &self.elements[skip_index as usize];
            if skip_element.value >= value {
                break;
            }
            max_comparisons += 1;
            insert_after = skip_index;
            skip_index = skip_element.skip_next as i32;
        }

        let skip_start = insert_after;
        let mut comparison_count = 0;

        let mut current = insert_after;
        let mut next = self.elements[current as usize].next as i32;
        let mut inserted = false;
        while next != MinList::UNUSED {
            current = next;

            comparison_count += 1;
            if value > self.elements[current as usize].value {
                insert_after = next;
                next = self.elements[current as usize].next as i32;
                continue;
            }
            let previous = insert_after;
            self.elements[slot].next = self.elements[previous as usize].next;
            self.elements[next as usize].previous = new_index as u16;
            self.elements[slot].previous = insert_after as u16;
            self.elements[previous as usize].next = new_index as u16;
            inserted = true;
            break;
        }
        if !inserted {
            self.elements[slot].next = next as u16;
            self.elements[slot].previous = insert_after as u16;
            self.elements[current as usize].next = new_index as u16;
        }

        if comparison_count > max_comparisons {
            let mut new_skip_index = skip_start;

            for _step in 2..max_comparisons {
                new_skip_index = self.elements[new_skip_index as usize].next as i32;
            }

            let skip_next_of_start = self.elements[skip_start as usize].skip_next as i32;

            if skip_next_of_start != MinList::NO_SKIP {
                self.elements[new_skip_index as usize].skip_next = skip_next_of_start as u16;
                self.elements[new_skip_index as usize].skip_previous = skip_start as u16;
                if skip_next_of_start != MinList::UNUSED {
                    self.elements[skip_next_of_start as usize].skip_previous =
                        new_skip_index as u16;
                }
                self.elements[skip_start as usize].skip_next = new_skip_index as u16;
            } else {
                self.elements[new_skip_index as usize].skip_next = self.first_skip;
                self.elements[new_skip_index as usize].skip_previous = UNUSED;
                if self.first_skip != UNUSED {
                    self.elements[self.first_skip as usize].skip_previous = new_skip_index as u16;
                }
                self.first_skip = new_skip_index as u16;
            }
        }

        new_index
    }

    pub fn remove_element(&mut self, index: u32) {
        let index_usize = index as usize;
        let previous = self.elements[index_usize].previous as u32;
        let next = self.elements[index_usize].next as u32;
        if previous != MinList::UNUSED as u32 {
            self.elements[previous as usize].next = next as u16;
            if next != MinList::UNUSED as u32 {
                self.elements[next as usize].previous = previous as u16;
            }
        } else {
            self.first_element = next as u16;
            if next != MinList::UNUSED as u32 {
                self.elements[next as usize].previous = previous as u16;
                self.min_value = self.elements[next as usize].value;
            } else {
                self.min_value = MinList::MAX_VALUE;
            }
        }

        let skip_next = self.elements[index_usize].skip_next as u32;
        if skip_next != MinList::NO_SKIP as u32 {
            let skip_previous = self.elements[index_usize].skip_previous as u32;
            if skip_next != MinList::UNUSED as u32 {
                self.elements[skip_next as usize].skip_previous = skip_previous as u16;
            }

            if skip_previous == MinList::UNUSED as u32 {
                self.first_skip = skip_next as u16;
            } else {
                self.elements[skip_previous as usize].skip_next = skip_next as u16;
            }
        }

        self.element_count = self.element_count.wrapping_sub(1);
        self.elements[index_usize].next = self.first_free;
        self.elements[index_usize].element = None;
        self.first_free = index as u16;
    }
}
