use crate::materials::{MaterialAnimationDelta, MaterialAnimationKey};

#[derive(Clone, Debug, Default, PartialEq)]
pub struct MaterialAnimationData {
    pub crc: u32,
    pub flags: u32,
    pub deltas: Vec<MaterialAnimationDelta>,
    pub keys: Vec<MaterialAnimationKey>,
}
