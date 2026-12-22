#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Hash)]
pub enum ThnKind {
    #[default]
    Nil,
    Number,
    String,
    Table,
}
