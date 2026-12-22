#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct AppearanceValue {
    pub bits: usize,
    pub name: Option<String>,
}

impl AppearanceValue {
    pub fn new(bits: usize, name: Option<String>) -> AppearanceValue {
        AppearanceValue { bits, name }
    }
}
