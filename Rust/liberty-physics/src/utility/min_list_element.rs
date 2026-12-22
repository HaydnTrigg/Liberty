#[derive(Clone, Debug)]
pub struct MinListElement<T> {
    pub skip_next: u16,
    pub skip_previous: u16,
    pub next: u16,
    pub previous: u16,
    pub value: f32,
    pub element: Option<T>,
}

impl<T> Default for MinListElement<T> {
    fn default() -> MinListElement<T> {
        MinListElement {
            skip_next: 0,
            skip_previous: 0,
            next: 0,
            previous: 0,
            value: 0.0,
            element: None,
        }
    }
}
