pub struct MinHashElement<T> {
    pub next: Option<usize>,
    pub value: f32,
    pub sort_index: i32,
    pub element: Option<T>,
}
