use glam::{Affine3, Mat3, Quat, Vec3};

pub fn quat_from_wxyz(floats: &[f32]) -> Quat {
    Quat::from_xyzw(floats[1], floats[2], floats[3], floats[0])
}

pub fn quat_to_wxyz(rotation: Quat, floats: &mut [f32]) {
    floats[..4].copy_from_slice(&[rotation.w, rotation.x, rotation.y, rotation.z]);
}

pub fn mat3_from_quat(rotation: Quat) -> Mat3 {
    Mat3::from_quat(rotation.normalize())
}

pub fn mat3_from_rows(floats: &[f32]) -> Mat3 {
    Mat3::from_cols_slice(floats).transpose()
}

pub fn affine_from_floats(floats: &[f32]) -> Affine3 {
    Affine3::from_mat3_translation(mat3_from_rows(floats), Vec3::from_slice(&floats[9..]))
}

pub fn affine_to_floats(transform: &Affine3, floats: &mut [f32]) {
    transform.matrix3.transpose().write_cols_to_slice(floats);
    transform.translation.write_to_slice(&mut floats[9..]);
}
