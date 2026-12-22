#[derive(Clone, Debug)]
pub struct ValueHashElement<T> {
    pub hash_index: u32,
    pub element: Option<T>,
}

impl<T> Default for ValueHashElement<T> {
    fn default() -> ValueHashElement<T> {
        ValueHashElement {
            hash_index: 0,
            element: None,
        }
    }
}
