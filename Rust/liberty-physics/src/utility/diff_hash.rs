use std::marker::PhantomData;

use super::{IDiffHashComparer, IIndexedVectorListElement, IdentityKey, IndexedVectorList};

type Marker<TComparer, TBase, TSearch> = PhantomData<fn() -> (TComparer, TBase, TSearch)>;

pub struct DiffHash<TComparer, TBase, TSearch> {
    pub hash_to_vector_index: Vec<i16>,
    pub hash_mask: i32,
    pub found_count: i32,
    marker: Marker<TComparer, TBase, TSearch>,
}

impl<TComparer, TBase, TSearch> DiffHash<TComparer, TBase, TSearch>
where
    TComparer: IDiffHashComparer<TBase, TSearch>,
    TBase: Clone + IIndexedVectorListElement + IdentityKey,
{
    pub fn new(
        base_vector: &IndexedVectorList<TBase>,
        buffer_size: i32,
        reference: &TSearch,
    ) -> DiffHash<TComparer, TBase, TSearch> {
        let (hash_mask, hash_to_vector_index) = if buffer_size <= base_vector.count() {
            let mut allocated_size = buffer_size;
            while allocated_size <= (base_vector.count() << 1) {
                allocated_size <<= 1;
            }
            (allocated_size - 1, vec![0i16; allocated_size as usize])
        } else {
            (buffer_size - 1, vec![0i16; buffer_size as usize])
        };
        let mut diff_hash = DiffHash {
            hash_to_vector_index,
            hash_mask,
            found_count: 0,
            marker: PhantomData,
        };
        let mut pair_index = diff_hash.hash_mask >> 1;
        while pair_index >= 0 {
            diff_hash.hash_to_vector_index[(2 * pair_index) as usize] = -1;
            diff_hash.hash_to_vector_index[(2 * pair_index + 1) as usize] = -1;
            pair_index -= 1;
        }

        let mut vector_index = base_vector.count() - 1;
        while vector_index >= 0 {
            let element = base_vector.get(vector_index);
            let mut slot = TComparer::calculate_hash_index_element(&element, reference);
            loop {
                slot &= diff_hash.hash_mask;
                if diff_hash.hash_to_vector_index[slot as usize] == -1 {
                    diff_hash.hash_to_vector_index[slot as usize] = vector_index as i16;
                    break;
                }
                slot = slot.wrapping_add(1);
            }
            vector_index -= 1;
        }
        diff_hash
    }

    pub fn find_and_move_to_front(
        &mut self,
        base_vector: &mut IndexedVectorList<TBase>,
        search: &TSearch,
        reference: &TSearch,
    ) -> Option<TBase> {
        let mut slot = TComparer::calculate_hash_index(search);
        loop {
            slot &= self.hash_mask;
            let vector_index = self.hash_to_vector_index[slot as usize] as i32;
            if vector_index == -1 {
                return None;
            }
            let base_element = base_vector.get(vector_index);
            if !TComparer::are_equal(&base_element, search) {
                slot = slot.wrapping_add(1);
                continue;
            }
            if vector_index > self.found_count {
                let first_unfound = base_vector.get(self.found_count);
                let mut unfound_slot =
                    TComparer::calculate_hash_index_element(&first_unfound, reference);
                loop {
                    unfound_slot &= self.hash_mask;
                    if self.hash_to_vector_index[unfound_slot as usize] as i32 != self.found_count {
                        unfound_slot = unfound_slot.wrapping_add(1);
                        continue;
                    }
                    self.hash_to_vector_index[unfound_slot as usize] = vector_index as i16;
                    self.hash_to_vector_index[slot as usize] = self.found_count as i16;
                    base_vector.swap_elements(self.found_count, vector_index);
                    break;
                }
            }
            self.found_count += 1;
            return Some(base_element);
        }
    }
}
