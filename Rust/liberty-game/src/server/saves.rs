#[derive(Clone, Copy, PartialEq, Eq, Debug, Default)]
pub enum Saves {
    #[default]
    Accounts,
    Slots,
}
