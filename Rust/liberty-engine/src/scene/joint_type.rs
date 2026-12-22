#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, PartialOrd, Ord, Hash)]
#[repr(i32)]
pub enum JointType {
    None = -1,

    #[default]
    Fixed = 0,

    Prismatic = 1,

    Revolute = 2,

    Cylindrical = 3,

    Spherical = 4,

    Translational = 5,

    Loose = 6,
}
