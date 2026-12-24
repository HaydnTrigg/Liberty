use glam::{Quat, Vec3};

pub fn squad(
    start: Quat,
    start_control: Quat,
    end_control: Quat,
    end: Quat,
    fraction: f32,
) -> Quat {
    start.slerp(end, fraction).slerp(
        start_control.slerp(end_control, fraction),
        2.0 * fraction * (1.0 - fraction),
    )
}

pub fn spline_squad(previous: Quat, start: Quat, end: Quat, next: Quat, fraction: f32) -> Quat {
    let start_inverse = start.inverse();
    let end_inverse = end.inverse();
    let start_control =
        start * exp((log(start_inverse * end) + log(start_inverse * previous)) * -0.25);
    let end_control = end * exp((log(end_inverse * next) + log(end_inverse * start)) * -0.25);
    squad(start, start_control, end_control, end, fraction)
}

fn log(rotation: Quat) -> Vec3 {
    let vector = rotation.xyz();
    let sine = vector.length();
    if sine < 1e-6 {
        return vector;
    }
    vector * (sine.atan2(rotation.w) / sine)
}

fn exp(vector: Vec3) -> Quat {
    let angle = vector.length();
    if angle < 1e-6 {
        return Quat::from_xyzw(vector.x, vector.y, vector.z, 1.0).normalize();
    }
    let (sine, cosine) = angle.sin_cos();
    let scaled = vector * (sine / angle);
    Quat::from_xyzw(scaled.x, scaled.y, scaled.z, cosine)
}
