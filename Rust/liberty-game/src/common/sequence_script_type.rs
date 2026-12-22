#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum SequenceScriptType {
    #[default]
    Next = 0,
    Offer = 1,
    Accepted = 2,
    Declined = 3,
    Information = 4,
    Stay = 5,
    Group = 6,
}
