#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, PartialOrd, Ord, Hash)]
pub enum TargetType {
    #[default]
    Joint,

    Object,

    Event,
}
