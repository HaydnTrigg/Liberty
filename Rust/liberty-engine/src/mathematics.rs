mod euler_angles;
mod layout;
mod pose;
mod quaternion_spline;

pub use euler_angles::EulerAngles;
pub use layout::{
    affine_from_floats, affine_to_floats, mat3_from_rows, quat_from_wxyz, quat_to_wxyz,
};
pub use pose::Pose;
pub use quaternion_spline::{spline_squad, squad};
