use crate::materials::UVBone;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct DfmUVBone {
    pub bone: i32,

    pub projection: UVBone,
}
