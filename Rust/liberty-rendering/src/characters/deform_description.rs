use super::DeformPartDescription;

#[derive(Clone, Debug, Default)]
pub struct DeformDescription {
    pub part_count: i32,

    pub parts: Vec<DeformPartDescription>,
}
