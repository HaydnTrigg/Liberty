#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct FxNodeReference {
    pub plain_node: u32,
    pub name_hash: u32,
    pub parent_id: u32,
    pub id: u32,
}
