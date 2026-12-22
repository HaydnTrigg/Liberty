#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum BehaviorOfferKind {
    #[default]
    Blowoff = 0,
    Bribe = 1,
    Rumor = 2,
    Mission = 3,
    Information = 4,
    Story = 5,
}
