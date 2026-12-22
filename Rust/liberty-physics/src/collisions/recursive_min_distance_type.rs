#[repr(i32)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub enum RecursiveMinDistanceType {
    Normal = -1,
    #[default]
    FirstSynapseRecursive = 0,
    SecondSynapseRecursive = 1,
}
