#[derive(Clone, Copy, PartialEq, Eq, Debug, Default)]
pub enum InterfaceLayout {
    #[default]
    Anchored,
    Boxed,
}

impl InterfaceLayout {
    pub const ALL: [InterfaceLayout; 2] = [InterfaceLayout::Anchored, InterfaceLayout::Boxed];

    pub fn name(self) -> &'static str {
        match self {
            InterfaceLayout::Anchored => "anchored",
            InterfaceLayout::Boxed => "boxed",
        }
    }

    pub fn from_name(name: &str) -> Option<InterfaceLayout> {
        Self::ALL
            .into_iter()
            .find(|layout| layout.name().eq_ignore_ascii_case(name.trim()))
    }
}
