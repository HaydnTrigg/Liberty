pub trait IDiffHashComparer<TBase, TSearch> {
    fn calculate_hash_index(search: &TSearch) -> i32;

    fn calculate_hash_index_element(element: &TBase, reference: &TSearch) -> i32;

    fn are_equal(element: &TBase, search: &TSearch) -> bool;
}
